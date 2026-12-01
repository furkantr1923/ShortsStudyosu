"""Ses analizi: 10 Hz enerji eğrisi, vurgu/tepe tespiti, sessizlik oranı."""
import numpy as np

HOP = 0.1  # saniye


def energy_curve(pcm, sr):
    hop = int(sr * HOP)
    n = len(pcm) // hop
    if n == 0:
        return np.zeros(1, np.float32)
    x = pcm[: n * hop].reshape(n, hop)
    rms = np.sqrt((x ** 2).mean(axis=1) + 1e-10)
    db = 20 * np.log10(rms + 1e-9)
    return db.astype(np.float32)


def stats(curve):
    voiced = curve[curve > -50]
    if len(voiced) < 10:
        return {"mean": -60.0, "std": 1.0, "p90": -40.0}
    return {"mean": float(voiced.mean()), "std": float(voiced.std() + 1e-3), "p90": float(np.percentile(voiced, 90))}


def window(curve, s, e):
    a, b = int(s / HOP), max(int(s / HOP) + 1, int(e / HOP))
    return curve[a:b]


def window_features(curve, gstats, s, e):
    w = window(curve, s, e)
    if len(w) == 0:
        return {"loud_z": 0.0, "dyn": 0.0, "peaks": 0, "silence": 1.0}
    voiced = w[w > -50]
    loud = float(voiced.mean()) if len(voiced) else -60.0
    loud_z = (loud - gstats["mean"]) / gstats["std"]
    dyn = float(voiced.std() / gstats["std"]) if len(voiced) > 3 else 0.0
    peaks = int(((w[1:-1] > w[:-2]) & (w[1:-1] > w[2:]) & (w[1:-1] > gstats["p90"] + 2)).sum()) if len(w) > 3 else 0
    silence = float((w < gstats["mean"] - 2.5 * gstats["std"]).mean())
    return {"loud_z": round(loud_z, 3), "dyn": round(dyn, 3), "peaks": peaks, "silence": round(silence, 3)}
