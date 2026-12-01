"""Model kayıt defteri ve kaldığı yerden devam edebilen indirici (Hugging Face + PyPI)."""
import os, json, zipfile, time
from pathlib import Path
from .util import models_dir, data_dir, emit, log, UserError, Cancelled

HF = "https://huggingface.co"

REGISTRY = {
    "whisper-small": {"repo": "Systran/faster-whisper-small", "kind": "asr", "size_mb": 465,
                      "title": "Whisper Small", "desc": "Hızlı, CPU dostu konuşma tanıma. Varsayılan.", "required": True},
    "whisper-medium": {"repo": "Systran/faster-whisper-medium", "kind": "asr", "size_mb": 1460,
                       "title": "Whisper Medium", "desc": "Türkçede daha doğru; CPU'da yavaş, GPU paketiyle iyi."},
    "whisper-turbo": {"repo": "mobiuslabsgmbh/faster-whisper-large-v3-turbo", "kind": "asr", "size_mb": 1550,
                      "title": "Whisper Large-v3 Turbo", "desc": "En yüksek doğruluk. GPU paketi ile önerilir."},
    "llm-1.5b": {"repo": "jncraton/Qwen2.5-1.5B-Instruct-ct2-int8", "kind": "llm", "size_mb": 1560,
                 "title": "Qwen2.5 1.5B (metin zekâsı)", "desc": "Başlık önerileri ve hafif klip değerlendirme. 8 GB RAM için."},
    "llm-3b": {"repo": "jncraton/Qwen2.5-3B-Instruct-ct2-int8", "kind": "llm", "size_mb": 3100,
               "title": "Qwen2.5 3B (gelişmiş metin zekâsı)", "desc": "Önerilen (16 GB RAM): daha iyi Türkçe başlık ve daha güvenilir klip değerlendirme."},
    "gpu-pack": {"kind": "gpu", "size_mb": 1250, "title": "NVIDIA GPU hızlandırma paketi",
                 "desc": "cuBLAS + cuDNN (CUDA 12). Konuşma tanımayı GTX 1650'de çok hızlandırır.",
                 "pypi": ["nvidia-cublas-cu12", "nvidia-cudnn-cu12"]},
}
SKIP_EXT = (".md", ".gitattributes", ".png", ".jpg", ".gif", ".txt.bak")


def _gpu_dirs():
    import sys
    from pathlib import Path as _P
    py = _P(sys.executable).parent  # python.exe'nin yanı: Windows DLL aramasında her zaman taranır
    return [py, data_dir() / "cuda"]


def model_dir(mid):
    if REGISTRY[mid]["kind"] == "gpu":
        for d in _gpu_dirs():
            try:
                d.mkdir(parents=True, exist_ok=True)
                t = d / ".yazma_testi"
                t.write_text("1"); t.unlink()
                return d
            except OSError:
                continue
        return data_dir() / "cuda"
    return models_dir() / mid


def is_installed(mid):
    if REGISTRY[mid]["kind"] == "gpu":
        return any((d / "cublas64_12.dll").exists() and (d / "cudnn_ops64_9.dll").exists() for d in _gpu_dirs())
    return (model_dir(mid) / ".complete").exists()


def model_path(mid):
    # geliştirme ortamı: SS_DEV_MODELS içinde repo adıyla klasör olabilir
    if is_installed(mid):
        return model_dir(mid)
    dev = os.environ.get("SS_DEV_MODELS")
    if dev and "repo" in REGISTRY[mid]:
        p = Path(dev) / REGISTRY[mid]["repo"].split("/")[1]
        if (p / "model.bin").exists():
            return p
    return None


def list_models():
    out = []
    for mid, m in REGISTRY.items():
        out.append({"id": mid, "title": m["title"], "desc": m["desc"], "size_mb": m["size_mb"], "kind": m["kind"],
                    "installed": is_installed(mid) or model_path(mid) is not None, "required": m.get("required", False)})
    return out


def _http():
    import requests
    s = requests.Session()
    s.headers["User-Agent"] = "ShortsStudyosu/1.0"
    return s


def _download(sess, url, dest: Path, job, done_before, total_all, expected=None):
    """Range başlığıyla .part dosyasından devam eder."""
    part = dest.with_suffix(dest.suffix + ".part")
    have = part.stat().st_size if part.exists() else 0
    if dest.exists() and (expected is None or dest.stat().st_size == expected):
        return dest.stat().st_size
    headers = {"Range": f"bytes={have}-"} if have else {}
    for attempt in range(4):
        try:
            with sess.get(url, headers=headers, stream=True, timeout=30, allow_redirects=True) as r:
                if r.status_code == 416:  # zaten tamam
                    break
                if r.status_code not in (200, 206):
                    raise RuntimeError(f"HTTP {r.status_code}")
                if r.status_code == 200:
                    have = 0
                mode = "ab" if have else "wb"
                t0, last = time.time(), 0
                with open(part, mode) as f:
                    for chunk in r.iter_content(1024 * 512):
                        if job:
                            job.check()
                        f.write(chunk)
                        have += len(chunk)
                        if job and time.time() - last > 0.5:
                            last = time.time()
                            job.progress((done_before + have) / max(total_all, 1),
                                         downloaded_mb=round((done_before + have) / 1024 ** 2, 1),
                                         total_mb=round(total_all / 1024 ** 2, 1))
            break
        except Cancelled:
            raise
        except Exception as e:
            log().warning("indirme hatası (%s), deneme %d: %s", url, attempt + 1, e)
            if attempt == 3:
                raise UserError("İndirme başarısız oldu. İnternet bağlantınızı kontrol edip tekrar deneyin; "
                                "indirme kaldığı yerden devam edecek.")
            time.sleep(2 + attempt * 3)
            have = part.stat().st_size if part.exists() else 0
            headers = {"Range": f"bytes={have}-"} if have else {}
    os.replace(part, dest)
    return dest.stat().st_size


def download(mid, job):
    m = REGISTRY.get(mid)
    if not m:
        raise UserError("Bilinmeyen model.")
    sess = _http()
    d = model_dir(mid)
    d.mkdir(parents=True, exist_ok=True)
    if m["kind"] == "gpu":
        return _download_gpu(m, d, sess, job)
    info = sess.get(f"{HF}/api/models/{m['repo']}/tree/main", timeout=30).json()
    files = [(x["path"], x.get("lfs", {}).get("size") or x.get("size", 0)) for x in info
             if x.get("type") == "file" and not x["path"].endswith(SKIP_EXT)]
    total = sum(s for _, s in files)
    done = 0
    for name, size in files:
        dest = d / name
        dest.parent.mkdir(parents=True, exist_ok=True)
        _download(sess, f"{HF}/{m['repo']}/resolve/main/{name}", dest, job, done, total, size)
        done += size
    (d / ".complete").write_text("ok")
    return str(d)


def _download_gpu(m, d, sess, job):
    tmp = data_dir() / "downloads"
    tmp.mkdir(exist_ok=True)
    wheels = []
    for pkg in m["pypi"]:
        meta = sess.get(f"https://pypi.org/pypi/{pkg}/json", timeout=30).json()
        # En yeni sürümden geriye doğru: Windows paketi olan ilk sürüm (cuDNN için 9.x şart)
        def vkey(v):
            return [int(x) if x.isdigit() else 0 for x in v.split(".")]
        chosen = None
        for v in sorted(meta["releases"], key=vkey, reverse=True):
            if pkg == "nvidia-cudnn-cu12" and not v.startswith("9."):
                continue
            files = [u for u in meta["releases"][v] if u["filename"].endswith("win_amd64.whl") and not u.get("yanked")]
            if files:
                chosen = files[0]
                break
        if not chosen:
            raise UserError(f"{pkg} için Windows paketi bulunamadı.")
        wheels.append(chosen)
    total = sum(w["size"] for w in wheels)
    done = 0
    for w in wheels:
        dest = tmp / w["filename"]
        _download(sess, w["url"], dest, job, done, total, w["size"])
        done += w["size"]
    for w in wheels:
        with zipfile.ZipFile(tmp / w["filename"]) as z:
            for n in z.namelist():
                if n.lower().endswith(".dll"):
                    with z.open(n) as src, open(d / Path(n).name, "wb") as dst:
                        dst.write(src.read())
        (tmp / w["filename"]).unlink(missing_ok=True)
    return str(d)


def delete(mid):
    import shutil
    if REGISTRY[mid]["kind"] == "gpu":
        for d in _gpu_dirs():
            for f in list(d.glob("cublas*64_12.dll")) + list(d.glob("cudnn*64_9.dll")):
                if f.parent.name != "ctranslate2":
                    f.unlink(missing_ok=True)
        return
    d = model_dir(mid)
    if d.exists():
        shutil.rmtree(d, ignore_errors=True)
