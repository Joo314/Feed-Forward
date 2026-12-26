"""Chooses the limits on the calibration part and reports accuracy on the unseen test part.

Also measures a conventional rule (skin color + oval shape, no learning) on the same photos.
"""
import json
import math
import sys
from pathlib import Path

import cv2
import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
from app.photo import Candidate, Limits  # noqa: E402
SIZES = (("large (10% of the photo or more)", 0.10, 9), ("medium (5 to 10%)", 0.05, 0.10),
         ("small (2 to 5%)", 0.02, 0.05), ("tiny (under 2%)", 0, 0.02))


def load(v):
    p = HERE / f"coco/evidence_{v}.json"
    return json.loads(p.read_text()) if p.exists() else None


def score(r):
    return max((Candidate(**c).probability for c in r["candidates"]), default=0.0)


def wilson(k, n, z=1.96):
    if n == 0:
        return 0.0, 1.0
    p, d = k / n, 1 + z * z / n
    m = (p + z * z / (2 * n)) / d
    h = z * math.sqrt(p * (1 - p) / n + z * z / (4 * n * n)) / d
    return max(0.0, m - h), min(1.0, m + h)


def show(name, k, n):
    lo, hi = wilson(k, n)
    print(f"  {name:48s} {k:4d}/{n:4d} = {k / n if n else 0:7.2%}   95% CI {lo:.1%} to {hi:.1%}")
    return {"k": k, "n": n, "rate": k / n if n else None, "lo": lo, "hi": hi}


def part(rows, split, label, lo=None, hi=None):
    return [r for r in rows if r["split"] == split and r["label"] == label
            and (lo is None or lo <= r["face_size"] < hi)]


def skin_rule(img):
    """Chai and Ngan style skin range in YCrCb, then the most face-like oval blob."""
    s = 400 / max(img.shape[:2])
    img = cv2.resize(img, None, fx=s, fy=s, interpolation=cv2.INTER_AREA)
    ycc = cv2.cvtColor(img, cv2.COLOR_BGR2YCrCb)
    mask = cv2.inRange(ycc, (0, 133, 77), (255, 173, 127))
    mask = cv2.morphologyEx(mask, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    best = 0.0
    for c in cv2.findContours(mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)[0]:
        area = cv2.contourArea(c)
        if area < 0.001 * mask.size or len(c) < 5:
            continue
        (_, (a, b), _) = cv2.fitEllipse(c)
        if min(a, b) <= 0 or not 1.0 <= max(a, b) / min(a, b) <= 2.0:
            continue
        best = max(best, min(1.0, area / (math.pi * a * b / 4)))
    return best


def main():
    out = {}
    base = load("original")
    cal_face = part(base, "calibration", "face", 0.05, 9)
    cal_clean = part(base, "calibration", "hands") + part(base, "calibration", "scene")
    print("calibration: faces >= 5%:", len(cal_face), " clean:", len(cal_clean))
    print("limit   missed faces   false alarms (hands+scene)")
    for t in (0.15, 0.2, 0.25, 0.3, 0.35, 0.4, 0.5, 0.6, 0.7, 0.8, 0.9):
        print(f"{t:.2f}    {sum(score(r) < t for r in cal_face) / len(cal_face):7.2%}      "
              f"{sum(score(r) >= t for r in cal_clean) / len(cal_clean):7.2%}")
    lim = Limits()
    for v in ("original", "dark", "rotated"):
        rows = load(v)
        if rows is None:
            continue
        print(f"\nTEST PART, {v}: never shown automatically = score >= {lim.review}")
        o = out[v] = {}
        for name, lo, hi in SIZES:
            g = part(rows, "test", "face", lo, hi)
            o[name] = show("faces blocked, " + name, sum(score(r) >= lim.review for r in g), len(g))
        g = part(rows, "test", "face", 0.05, 9)
        o["faces5"] = show("faces blocked, all of 5% or more", sum(score(r) >= lim.review for r in g), len(g))
        # what reaches the donor without a person looking: no face found AND a hand found AND good quality
        def accepted(r):
            return (score(r) < lim.review and r["hands"] > 0 and r["side"] >= lim.min_side
                    and r["sharpness"] >= lim.min_sharpness and r["brightness"] >= lim.min_brightness)
        o["leak5"] = show("faces >= 5% that would reach the donor", sum(map(accepted, g)), len(g))
        ga = part(rows, "test", "face")
        o["leak_all"] = show("any labelled face that would reach the donor", sum(map(accepted, ga)), len(ga))
        for label in ("hands", "scene"):
            g = part(rows, "test", label)
            o["alarm_" + label] = show(f"false alarm on {label} (reject or review)",
                                       sum(score(r) >= lim.review for r in g), len(g))
            o["reject_" + label] = show(f"false rejection on {label}", sum(score(r) >= lim.reject for r in g), len(g))
        g = part(rows, "test", "hands")
        o["hand_found"] = show("hand found on hands photos", sum(r["hands"] > 0 for r in g), len(g))
        o["hands_accepted"] = show("hands photos accepted at once", sum(map(accepted, g)), len(g))
        ms = sorted(r["ms"] for r in rows)
        print(f"  time per photo: median {ms[len(ms) // 2]} ms, 95% {ms[int(len(ms) * .95)]} ms")
    sk = [dict(r, skin=skin_rule(cv2.imdecode(np.fromfile(HERE / "coco/images" / r["file"], np.uint8), 1))) for r in base]
    f, h, sc = part(sk, "calibration", "face", 0.05, 9), part(sk, "test", "hands"), part(sk, "test", "scene")
    tf = part(sk, "test", "face", 0.05, 9)
    print("\nCONVENTIONAL RULE (skin color + oval shape), same test part")
    target = out["original"]["faces5"]["rate"]
    ts = sorted(r["skin"] for r in f)
    t = ts[int((1 - target) * len(ts))]
    out["rule_same_recall"] = {"limit": t, "faces": show(f"faces blocked at limit {t:.3f}", sum(r["skin"] >= t for r in tf), len(tf)),
                               "hands": show("false alarm on hands", sum(r["skin"] >= t for r in h), len(h)),
                               "scene": show("false alarm on scene", sum(r["skin"] >= t for r in sc), len(sc))}
    cal_h = part(sk, "calibration", "hands") + part(sk, "calibration", "scene")
    best = max((sum(r["skin"] >= x for r in f) / len(f) - sum(r["skin"] >= x for r in cal_h) / len(cal_h), x)
               for x in np.linspace(0.05, 0.99, 95))[1]
    out["rule_best"] = {"limit": float(best), "faces": show(f"faces blocked at its best limit {best:.2f}", sum(r["skin"] >= best for r in tf), len(tf)),
                        "hands": show("false alarm on hands", sum(r["skin"] >= best for r in h), len(h)),
                        "scene": show("false alarm on scene", sum(r["skin"] >= best for r in sc), len(sc))}
    (HERE / "photo_results.json").write_text(json.dumps(out, indent=2, default=float))


if __name__ == "__main__":
    main()
