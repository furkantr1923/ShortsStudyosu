"""Donanım tespiti: CUDA/VRAM, RAM, video kodlayıcı seçimi. GTX 1650 (4 GB) için güvenli varsayılanlar."""
import os, subprocess, functools, gc
from pathlib import Path
from .util import APP_DIR, IS_WIN, log, run_ffmpeg, data_dir

_cuda_dll_added = False


def setup_cuda_paths():
    """İsteğe bağlı GPU paketi (cuBLAS/cuDNN DLL'leri) kuruluysa DLL arama yoluna ekler."""
    global _cuda_dll_added
    if _cuda_dll_added:
        return
    _cuda_dll_added = True
    for d in [data_dir() / "cuda", APP_DIR / "runtime" / "cuda"]:
        if d.exists():
            os.environ["PATH"] = str(d) + os.pathsep + os.environ.get("PATH", "")
            if IS_WIN and hasattr(os, "add_dll_directory"):
                try:
                    os.add_dll_directory(str(d))
                except OSError:
                    pass


def nvidia_smi():
    """(gpu_util%, vram_used_mb, vram_total_mb, name) ya da None."""
    try:
        flags = subprocess.CREATE_NO_WINDOW if IS_WIN else 0
        out = subprocess.run(["nvidia-smi", "--query-gpu=utilization.gpu,memory.used,memory.total,name",
                              "--format=csv,noheader,nounits"], capture_output=True, text=True, timeout=5,
                             creationflags=flags).stdout.strip().splitlines()
        if not out:
            return None
        u, used, total, name = [x.strip() for x in out[0].split(",", 3)]
        return int(u), int(used), int(total), name
    except Exception:
        return None


def cuda_available() -> bool:
    setup_cuda_paths()
    try:
        import ctranslate2
        return ctranslate2.get_cuda_device_count() > 0 and cuda_libs_present()
    except Exception:
        return False


def cuda_libs_present() -> bool:
    if not IS_WIN:
        return True
    import sys
    for d in [Path(sys.executable).parent, data_dir() / "cuda", APP_DIR / "runtime" / "cuda"]:
        if (d / "cublas64_12.dll").exists():
            return True
    return False


def free_vram_mb():
    s = nvidia_smi()
    if not s:
        return 0
    return s[2] - s[1]


def ram_info():
    try:
        import psutil
        vm = psutil.virtual_memory()
        return vm.available / 1024 ** 2, vm.total / 1024 ** 2
    except Exception:
        return 4096, 8192


def pick_device(pref="auto", need_vram_mb=1500):
    """ASR/LLM için cihaz + compute_type seçer. GPU'da bellek yetmezse CPU'ya düşer."""
    if pref == "cpu":
        return "cpu", "int8"
    if cuda_available():
        fv = free_vram_mb()
        if fv == 0 or fv >= need_vram_mb:
            # GTX 1650 (Turing, cc 7.5) int8_float16 destekler; bellek dostu
            return "cuda", "int8_float16"
        log().warning("VRAM yetersiz (%s MB boş), CPU kullanılacak", fv)
    return "cpu", "int8"


def cpu_threads():
    n = os.cpu_count() or 4
    # Sistemi kilitlememek için çekirdeklerin bir kısmını boş bırak
    return max(2, min(8, n - 2))


@functools.lru_cache(maxsize=1)
def best_h264_encoder():
    """NVENC çalışıyorsa onu, değilse libx264 kullan (gerçek deneme kodlamasıyla doğrulanır)."""
    if os.environ.get("SS_NO_NVENC"):
        return "libx264"
    try:
        r = run_ffmpeg(["-f", "lavfi", "-i", "color=c=black:s=256x256:d=0.2", "-c:v", "h264_nvenc",
                        "-f", "null", "-"], check=False)
        if r.returncode == 0:
            log().info("Kodlayıcı: h264_nvenc")
            return "h264_nvenc"
    except Exception:
        pass
    log().info("Kodlayıcı: libx264")
    return "libx264"


def release_memory():
    gc.collect()
    try:
        import ctranslate2  # noqa: F401  (CT2 modelleri del ile serbest kalır)
    except Exception:
        pass
