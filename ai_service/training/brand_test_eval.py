"""Test the "is this our box?" check on photos it never saw, with the threshold chosen on validation.

  ours   : generated delivery photos of our box (box_test groups a, f, n)
  others : generated look-alikes and other packaging (group o), and every labelled package of the
           real Open Images test photos. o101-o108 were seen before brand_v2 was designed, so the
           fresh look-alikes (o2xx) are the ones that judge it.
The crop is the detector's own package box, as in the app; for packaging the detector does not
report, its best weak box is scored too, so the classifier is tested by itself (real packages use their label box,
so that packages the detector misses are tested too).

    python training/brand_test_eval.py <datasets folder>
"""
import json
import sys
from pathlib import Path

import torch
from ultralytics import YOLO

from box_test_eval import group
from evaluate_test import rate
from train_brand import Brand, crop, packages, pixels, read, tensor


def main() -> int:
    root = Path(sys.argv[1])
    det = root / "runs" / "detector_v1"
    run = root / "runs" / (sys.argv[2] if len(sys.argv) > 2 else "brand_v2")
    limit = json.loads((run / "brand.json").read_text(encoding="utf-8"))["threshold"]
    package_min = json.loads((det / "thresholds.json").read_text(encoding="utf-8"))["classes"]["package"]["threshold"]
    brand = Brand(det / "weights" / "best.pt")
    brand.load_state_dict(torch.load(run / "brand.pt", weights_only=True))
    brand.eval()
    yolo = YOLO(str(det / "weights" / "best.pt"))

    def score(c):
        with torch.no_grad():
            return float(brand(tensor([c]))[0])

    rows, ours, others = [], [0, 0], [0, 0]
    for p in sorted((root / "box_test" / "images").glob("*.png")):
        g = group(p.stem)
        if p.stem == "a14" or g == "empty_hand":                  # no box in the photo
            continue
        img = read(p)
        r = yolo.predict(img, imgsz=960, conf=0.001, classes=[1], verbose=False)[0]
        boxes = [b for b, c in zip(r.boxes.xyxy.tolist(), r.boxes.conf.tolist()) if c >= package_min]
        detected = bool(boxes)
        s = max((score(crop(img, b)) for b in boxes or r.boxes.xyxy.tolist()[:1]), default=None)
        hit = s is not None and s >= limit
        tally = others if g == "other_pack" else ours
        tally[0] += hit
        tally[1] += 1
        rows.append({"photo": p.name, "group": g, "detected": detected, "brand": None if s is None else round(s, 3), "ours": hit})
    real = [0, 0]
    for line in (root / "yolo" / "test.txt").read_text(encoding="utf-8").splitlines():
        if not line.strip() or "open_images" not in Path(line).parts:
            continue
        found = packages(line)
        if found:
            img = read(line)
            for r in found:
                s = score(crop(img, pixels(r, img)))
                real[0] += s >= limit
                real[1] += 1
                if s >= limit:
                    rows.append({"photo": Path(line).name, "group": "real_package", "brand": round(s, 3), "ours": True})
    out = {"threshold": limit, "ours_accepted": rate(*ours), "generated_others_accepted": rate(*others),
           "real_others_accepted": rate(*real), "photos": rows}
    (run / "brand_test_eval.json").write_text(json.dumps(out, indent=2), encoding="utf-8")
    for r in rows:
        print(r["photo"], r["group"], r.get("detected"), r["brand"], r["ours"])
    print(json.dumps({k: v for k, v in out.items() if k != "photos"}, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())
