"""Runs the photo check on every selected image and saves the raw evidence."""
import json
import sys
import time
from dataclasses import asdict
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
import cv2  # noqa: E402
from app.photo import PhotoChecker, decode  # noqa: E402


def dark(img):
    return cv2.convertScaleAbs(img, alpha=0.3)


def main(variant):
    rows = json.loads((HERE / "coco/selection.json").read_text())
    faces = [r for r in rows if r["label"] == "face"]
    others = [r for r in rows if r["label"] == "hands"] + [r for r in rows if r["label"] == "scene"][:500]
    if variant == "original":
        rows = faces + others
    else:  # harder copies of unseen test photos only
        rows = [r for r in faces if r["split"] == "test"][:400] + [r for r in others if r["split"] == "test"]
    checker, out, t0 = PhotoChecker(), [], time.time()
    for k, r in enumerate(rows):
        img = decode((HERE / "coco/images" / r["file"]).read_bytes())
        if variant == "dark":
            img = dark(img)
        elif variant == "rotated":
            img = cv2.rotate(img, [0, 1, 2][r["id"] % 3])
        t = time.perf_counter()
        ev = checker.evidence(img)
        out.append(dict(r, side=min(img.shape[:2]), ms=round((time.perf_counter() - t) * 1000), **asdict(ev)))
        if k % 100 == 0:
            print(variant, k, len(rows), round(time.time() - t0), flush=True)
    (HERE / f"coco/evidence_{variant}.json").write_text(json.dumps(out))
    print("done", variant, len(out), round(time.time() - t0), "s")


if __name__ == "__main__":
    for v in sys.argv[1:]:
        main(v)
