"""Video bilgisi okuma (PyAV) ve ses çıkarma (FFmpeg)."""
import os, wave
from pathlib import Path
import numpy as np
from .util import run_ffmpeg, UserError, log

VIDEO_EXT = {".mp4", ".mkv", ".mov", ".avi", ".webm", ".m4v", ".flv", ".wmv", ".ts", ".mts", ".m2ts", ".mpg", ".mpeg", ".3gp"}


def probe(path):
    import av
    path = str(path)
    if not os.path.exists(path):
        raise UserError(f"Video dosyası bulunamadı: {path}")
    try:
        c = av.open(path)
    except Exception as e:
        raise UserError("Video açılamadı. Dosya bozuk ya da desteklenmeyen bir biçimde olabilir.") from e
    try:
        info = {"path": path, "size_mb": round(os.path.getsize(path) / 1024 ** 2, 1)}
        dur = float(c.duration / 1e6) if c.duration else 0.0
        vs = next((s for s in c.streams if s.type == "video"), None)
        a = next((s for s in c.streams if s.type == "audio"), None)
        if vs is None:
            raise UserError("Dosyada görüntü akışı yok.")
        w, h = vs.codec_context.width, vs.codec_context.height
        rot = 0
        try:
            # Telefon videolarında döndürme bilgisi (FFmpeg çözerken otomatik döndürür)
            rot = int(vs.metadata.get("rotate", 0) or 0)
            if not rot:
                for fr in c.decode(video=0):
                    rot = int(getattr(fr, "rotation", 0) or 0)
                    break
                c.seek(0)
        except Exception:
            rot = 0
        if abs(rot) in (90, 270):
            w, h = h, w
        fps = float(vs.average_rate) if vs.average_rate else (float(vs.guessed_rate) if vs.guessed_rate else 30.0)
        if not dur and vs.duration and vs.time_base:
            dur = float(vs.duration * vs.time_base)
        g = __import__("math").gcd(w, h) or 1
        info.update(duration=round(dur, 3), width=w, height=h, fps=round(fps, 3), vcodec=vs.codec_context.name,
                    aspect=f"{w // g}:{h // g}", has_audio=a is not None,
                    acodec=a.codec_context.name if a else None,
                    channels=a.codec_context.channels if a else 0,
                    sample_rate=a.codec_context.sample_rate if a else 0)
        return info
    finally:
        c.close()


def extract_audio(src, dst_wav, sr=16000):
    run_ffmpeg(["-y", "-i", str(src), "-vn", "-ac", "1", "-ar", str(sr), "-c:a", "pcm_s16le", str(dst_wav)])


def load_wav(path):
    with wave.open(str(path), "rb") as w:
        sr = w.getframerate()
        data = np.frombuffer(w.readframes(w.getnframes()), np.int16).astype(np.float32) / 32768.0
    return data, sr
