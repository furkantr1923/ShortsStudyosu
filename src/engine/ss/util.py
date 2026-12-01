"""Ortak yardımcılar: olay (event) yayını, duraklat/iptal kontrolü, yol çözümleme, loglama."""
import json, os, sys, time, logging, shutil, subprocess, traceback
from pathlib import Path

ENGINE_DIR = Path(__file__).resolve().parent.parent          # .../engine
APP_DIR = ENGINE_DIR.parent                                  # kurulum kökü
IS_WIN = os.name == "nt"


def data_dir() -> Path:
    base = os.environ.get("SS_DATA")
    if base:
        p = Path(base)
    elif IS_WIN:
        p = Path(os.environ.get("LOCALAPPDATA", str(Path.home()))) / "ShortsStudyosu"
    else:
        p = Path.home() / ".shorts_studyosu"
    p.mkdir(parents=True, exist_ok=True)
    return p


def models_dir() -> Path:
    p = Path(os.environ.get("SS_MODELS", str(data_dir() / "models")))
    p.mkdir(parents=True, exist_ok=True)
    return p


def logs_dir() -> Path:
    p = data_dir() / "logs"
    p.mkdir(parents=True, exist_ok=True)
    return p


_log = None


def log() -> logging.Logger:
    global _log
    if _log is None:
        _log = logging.getLogger("ss")
        _log.setLevel(logging.DEBUG)
        fh = logging.FileHandler(logs_dir() / time.strftime("engine_%Y%m%d.log"), encoding="utf-8")
        fh.setFormatter(logging.Formatter("%(asctime)s %(levelname)s %(message)s"))
        _log.addHandler(fh)
    return _log


def ffmpeg_exe() -> str:
    env = os.environ.get("SS_FFMPEG")
    if env and Path(env).exists():
        return env
    for cand in [APP_DIR / "runtime" / "ffmpeg" / "ffmpeg.exe", APP_DIR / "runtime" / "ffmpeg" / "ffmpeg"]:
        if cand.exists():
            return str(cand)
    w = shutil.which("ffmpeg")
    if w:
        return w
    raise UserError("FFmpeg bulunamadı. Kurulum dosyalarınız eksik olabilir; uygulamayı yeniden kurmayı deneyin.")


def run_ffmpeg(args, check=True, capture=True):
    cmd = [ffmpeg_exe(), "-hide_banner", "-nostdin"] + args
    log().debug("ffmpeg: %s", " ".join(map(str, cmd)))
    flags = subprocess.CREATE_NO_WINDOW if IS_WIN else 0
    r = subprocess.run(cmd, stdout=subprocess.PIPE if capture else None, stderr=subprocess.PIPE,
                       creationflags=flags)
    if check and r.returncode != 0:
        err = r.stderr.decode("utf-8", "ignore")[-1500:]
        log().error("ffmpeg hata: %s", err)
        raise RuntimeError("FFmpeg hatası: " + err)
    return r


def popen_ffmpeg(args, stdin=None, stdout=None):
    # -v error -nostats: stderr borusu dolup süreci kilitlemesin
    cmd = [ffmpeg_exe(), "-hide_banner", "-v", "error", "-nostats", "-y"] + (["-nostdin"] if stdin is None else []) + args
    log().debug("ffmpeg popen: %s", " ".join(map(str, cmd)))
    flags = subprocess.CREATE_NO_WINDOW if IS_WIN else 0
    return subprocess.Popen(cmd, stdin=stdin, stdout=stdout, stderr=subprocess.PIPE, creationflags=flags,
                            bufsize=10 ** 7)


class UserError(Exception):
    """Kullanıcıya doğrudan gösterilecek Türkçe hata."""


class Cancelled(Exception):
    pass


def emit(ev: str, **kw):
    kw["ev"] = ev
    sys.stdout.write(json.dumps(kw, ensure_ascii=False, default=_jdefault) + "\n")
    sys.stdout.flush()


class Job:
    """Bir işlemin kontrol klasörü: pause.flag / cancel.flag dosyaları ile UI'dan kontrol edilir.
    İlerleme, aşama ağırlıklarına göre genel yüzdeye çevrilir ve kalan süre tahmini yapılır."""

    def __init__(self, ctrl_dir: Path, stages):
        self.ctrl = Path(ctrl_dir)
        self.ctrl.mkdir(parents=True, exist_ok=True)
        for f in ("pause.flag", "cancel.flag"):
            try:
                (self.ctrl / f).unlink()
            except FileNotFoundError:
                pass
        self.stages = stages  # [(key, title, weight)]
        self.total_w = sum(w for _, _, w in stages)
        self.idx = -1
        self.t0 = time.time()
        self.paused_time = 0.0
        self.last_emit = 0
        self.extra = {}

    def check(self):
        if (self.ctrl / "cancel.flag").exists():
            raise Cancelled()
        if (self.ctrl / "pause.flag").exists():
            emit("paused")
            ps = time.time()
            while (self.ctrl / "pause.flag").exists():
                if (self.ctrl / "cancel.flag").exists():
                    raise Cancelled()
                time.sleep(0.3)
            self.paused_time += time.time() - ps
            emit("resumed")

    def stage(self, key):
        for i, (k, title, _) in enumerate(self.stages):
            if k == key:
                self.idx = i
                emit("stage", key=k, title=title, index=i + 1, total=len(self.stages))
                log().info("AŞAMA: %s", title)
                self.progress(0.0, force=True)
                return
        raise KeyError(key)

    def progress(self, frac, force=False, **extra):
        self.extra.update(extra)
        now = time.time()
        if not force and now - self.last_emit < 0.4:
            return
        self.last_emit = now
        frac = max(0.0, min(1.0, frac))
        done_w = sum(w for _, _, w in self.stages[:self.idx]) + self.stages[self.idx][2] * frac
        overall = done_w / self.total_w
        elapsed = now - self.t0 - self.paused_time
        eta = (elapsed / overall - elapsed) if overall > 0.03 else None
        emit("progress", stage_pct=round(frac * 100, 1), pct=round(overall * 100, 1),
             eta=None if eta is None else int(eta), elapsed=int(elapsed), **self.extra)


def write_json(path, obj):
    path = Path(path)
    tmp = path.with_suffix(path.suffix + ".tmp")
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(obj, f, ensure_ascii=False, separators=(",", ":"), default=_jdefault)
    os.replace(tmp, path)   # atomik yazma: iptal/çökme dosyayı bozmasın


def read_json(path, default=None):
    try:
        with open(path, "r", encoding="utf-8") as f:
            return json.load(f)
    except (FileNotFoundError, json.JSONDecodeError):
        return default


def free_disk_gb(path) -> float:
    try:
        return shutil.disk_usage(str(path)).free / 1024 ** 3
    except Exception:
        return 999.0


def fmt_exc():
    return traceback.format_exc()


def _jdefault(o):
    if hasattr(o, "item"):
        return o.item()
    if hasattr(o, "tolist"):
        return o.tolist()
    return str(o)
