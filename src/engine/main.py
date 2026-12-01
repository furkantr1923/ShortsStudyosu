"""SHORTS STÜDYOSU yerel yapay zekâ motoru — komut satırı girişi.
Arayüz (WPF) bu süreci başlatır ve stdout'taki JSON satırlarını (olaylar) okur."""
import sys, os, json, argparse, io, time

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", line_buffering=True)
    sys.stderr.reconfigure(encoding="utf-8")
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
os.environ.setdefault("OPENCV_LOG_LEVEL", "ERROR")
os.environ.setdefault("HF_HUB_DISABLE_TELEMETRY", "1")
os.environ.setdefault("KMP_DUPLICATE_LIB_OK", "TRUE")   # birden çok OpenMP çalışma zamanı çakışmasın
os.environ.setdefault("KMP_AFFINITY", "disabled")

from ss.util import emit, log, UserError, Cancelled, Job, fmt_exc, data_dir, write_json  # noqa: E402


def cmd_sysinfo(a):
    from ss import hw, models
    hw.setup_cuda_paths()
    smi = hw.nvidia_smi()
    avail, total = hw.ram_info()
    try:
        import ctranslate2
        ncuda = ctranslate2.get_cuda_device_count()
    except Exception:
        ncuda = 0
    emit("sysinfo", gpu=smi[3] if smi else None, vram_total=smi[2] if smi else 0, cuda_devices=ncuda,
         cuda_libs=hw.cuda_libs_present(), ram_total=int(total), ram_avail=int(avail), cpu_threads=os.cpu_count(),
         encoder=hw.best_h264_encoder(), models=models.list_models(), data_dir=str(data_dir()))


def cmd_models(a):
    from ss import models
    emit("models", models=models.list_models())


def cmd_download(a):
    from ss import models
    job = Job(a.ctrl or (data_dir() / "ctrl_dl"), [("dl", "Model indiriliyor", 1)])
    job.stage("dl")
    p = models.download(a.id, job)
    emit("done", path=p)


def cmd_delete(a):
    from ss import models
    models.delete(a.id)
    emit("done")


def cmd_analyze(a):
    from ss import pipeline
    pipeline.analyze(a.project)


def cmd_export(a):
    from ss import pipeline
    pipeline.export(a.project, a.clips.split(","), a.platforms.split(","), a.out)


def cmd_rerender(a):
    from ss import pipeline
    pipeline.rerender(a.project, a.clip, a.style)


def cmd_styles(a):
    from ss import captions
    emit("styles", styles=captions.style_list())


def cmd_probe(a):
    from ss import media
    emit("info", **media.probe(a.file))


def cmd_import_url(a):
    """Kullanıcıya ait veya indirme izni olan içerik için (platform kurallarına uyulmalıdır)."""
    import yt_dlp
    from ss import util
    job = Job(a.ctrl or (data_dir() / "ctrl_url"), [("dl", "Video indiriliyor", 1)])
    job.stage("dl")
    os.makedirs(a.out, exist_ok=True)

    def hook(d):
        job.check()
        if d.get("status") == "downloading":
            tot = d.get("total_bytes") or d.get("total_bytes_estimate") or 0
            if tot:
                job.progress(d.get("downloaded_bytes", 0) / tot)
    opts = {"outtmpl": os.path.join(a.out, "%(title).80s.%(ext)s"), "format": "bv*[height<=1080]+ba/b[height<=1080]/b",
            "merge_output_format": "mp4", "progress_hooks": [hook], "quiet": True, "noprogress": True,
            "ffmpeg_location": os.path.dirname(util.ffmpeg_exe()), "restrictfilenames": False, "noplaylist": True}
    try:
        with yt_dlp.YoutubeDL(opts) as y:
            info = y.extract_info(a.url, download=True)
            path = y.prepare_filename(info)
            base, _ = os.path.splitext(path)
            if not os.path.exists(path) and os.path.exists(base + ".mp4"):
                path = base + ".mp4"
    except Cancelled:
        raise
    except Exception as e:
        log().exception("yt-dlp")
        raise UserError("Bağlantıdan video indirilemedi. Bağlantı geçersiz, video özel/korumalı olabilir ya da "
                        "platform indirmeye izin vermiyor olabilir.") from e
    emit("done", path=path, title=info.get("title"))


def main():
    ap = argparse.ArgumentParser()
    sub = ap.add_subparsers(dest="cmd", required=True)
    sub.add_parser("sysinfo"); sub.add_parser("models"); sub.add_parser("styles")
    p = sub.add_parser("download"); p.add_argument("id"); p.add_argument("--ctrl")
    p = sub.add_parser("delete"); p.add_argument("id")
    p = sub.add_parser("analyze"); p.add_argument("project")
    p = sub.add_parser("export"); p.add_argument("project"); p.add_argument("--clips", required=True)
    p.add_argument("--platforms", default="youtube,tiktok,instagram"); p.add_argument("--out", required=True)
    p = sub.add_parser("rerender"); p.add_argument("project"); p.add_argument("--clip", required=True)
    p.add_argument("--style", required=True)
    p = sub.add_parser("probe"); p.add_argument("file")
    p = sub.add_parser("import-url"); p.add_argument("url"); p.add_argument("--out", required=True); p.add_argument("--ctrl")
    a = ap.parse_args()
    t0 = time.time()
    log().info("komut: %s", " ".join(sys.argv[1:]))
    try:
        globals()["cmd_" + a.cmd.replace("-", "_")](a)
        return 0
    except Cancelled:
        log().info("iptal edildi")
        _mark(a, "cancelled")
        emit("cancelled")
        return 2
    except UserError as e:
        log().error("kullanıcı hatası: %s", e)
        _mark(a, "error", str(e))
        emit("error", message=str(e))
        return 1
    except MemoryError:
        log().error(fmt_exc())
        _mark(a, "error", "bellek")
        emit("error", message="Bellek yetersiz kaldı. Daha küçük bir model seçin veya diğer programları kapatın.")
        return 1
    except Exception as e:
        log().error(fmt_exc())
        _mark(a, "error", str(e))
        emit("error", message="Beklenmeyen bir hata oluştu. Ayrıntılar kayıt dosyasına yazıldı.", detail=str(e)[:400])
        return 1
    finally:
        log().info("bitti (%.1f sn)", time.time() - t0)


def _mark(a, status, msg=None):
    proj = getattr(a, "project", None)
    if a.cmd == "analyze" and proj:
        from ss.util import read_json
        pj = os.path.join(proj, "project.json")
        d = read_json(pj)
        if d:
            d["status"] = status
            if msg:
                d["error"] = msg
            write_json(pj, d)


if __name__ == "__main__":
    sys.exit(main())
