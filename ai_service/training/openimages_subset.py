"""Pick the Open Images V7 validation/test photos we need and fetch them as YOLO data.

Classes (same ids as data_protocol/labeling_guide.md): 0 hand, 1 package, 2 face.
Only validation and test are used: there, every class verified in a photo has all of its
boxes drawn. A class that was NOT verified in a photo may be missing; those photos are listed
in `unverified.csv` so pseudo_label.py can fill them with a teacher model.

    python training/openimages_subset.py <open_images folder> [--max-per-class 6000] [--workers 16]
"""
import argparse
import csv
import random
import sys
import urllib.request
from collections import defaultdict
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import cv2
import numpy as np

HAND, PACKAGE, FACE = 0, 1, 2
CLASSES = {
    "/m/0k65p": HAND,        # Human hand
    "/m/0dzct": FACE,        # Human face
    "/m/025dyy": PACKAGE,    # Box
    "/m/05gqfk": PACKAGE,    # Plastic bag
    "/m/02p5f1q": PACKAGE,   # Coffee cup
}
SPLITS = ("validation", "test")
LONG_SIDE = 1280             # same size the app will upload
URL = "https://open-images-dataset.s3.amazonaws.com/{split}/{image}.jpg"


def read_boxes(meta: Path):
    boxes, group = defaultdict(list), set()
    for split in SPLITS:
        with (meta / f"{split}-annotations-bbox.csv").open(encoding="utf-8") as f:
            for r in csv.DictReader(f):
                cls = CLASSES.get(r["LabelName"])
                if cls is None:
                    continue
                key = (split, r["ImageID"])
                if r["IsGroupOf"] == "1":          # one box around many objects: unusable for YOLO
                    group.add(key)
                    continue
                x0, x1, y0, y1 = (float(r[k]) for k in ("XMin", "XMax", "YMin", "YMax"))
                boxes[key].append((cls, (x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0))
    return boxes, group


def read_verified(meta: Path):
    verified = defaultdict(set)
    for split in SPLITS:
        with (meta / f"{split}-annotations-human-imagelabels-boxable.csv").open(encoding="utf-8") as f:
            for r in csv.DictReader(f):
                cls = CLASSES.get(r["LabelName"])
                if cls is not None:
                    verified[(split, r["ImageID"])].add(cls)
    return verified


def choose(boxes, group, max_per_class, seed=2027):
    by_class = defaultdict(list)
    for key, items in boxes.items():
        if key in group:
            continue
        for cls in {c for c, *_ in items}:
            by_class[cls].append(key)
    rng, chosen = random.Random(seed), set()
    for cls in (PACKAGE, HAND, FACE):                 # rarest first
        keys = sorted(by_class[cls])
        rng.shuffle(keys)
        chosen.update(keys[:max_per_class])
    return sorted(chosen)


def fetch(key, out: Path):
    split, image = key
    dst = out / "images" / split / f"{image}.jpg"
    if dst.exists():
        return True
    try:
        with urllib.request.urlopen(URL.format(split=split, image=image), timeout=30) as r:
            data = np.frombuffer(r.read(), np.uint8)
        img = cv2.imdecode(data, cv2.IMREAD_COLOR)
        if img is None:
            return False
        s = LONG_SIDE / max(img.shape[:2])
        if s < 1:
            img = cv2.resize(img, None, fx=s, fy=s, interpolation=cv2.INTER_AREA)
        ok, buf = cv2.imencode(".jpg", img, [cv2.IMWRITE_JPEG_QUALITY, 90])
        dst.parent.mkdir(parents=True, exist_ok=True)
        buf.tofile(str(dst))
        return ok
    except Exception:
        return False


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("root")
    ap.add_argument("--max-per-class", type=int, default=6000)
    ap.add_argument("--workers", type=int, default=16)
    ap.add_argument("--dry-run", action="store_true")
    a = ap.parse_args(argv)
    root = Path(a.root)
    boxes, group = read_boxes(root / "meta")
    verified = read_verified(root / "meta")
    chosen = choose(boxes, group, a.max_per_class)
    counts = defaultdict(int)
    for key in chosen:
        for cls in {c for c, *_ in boxes[key]}:
            counts[cls] += 1
    print(f"{len(chosen)} photos; photos per class: hand {counts[HAND]}, package {counts[PACKAGE]}, face {counts[FACE]}")
    if a.dry_run:
        return 0
    with ThreadPoolExecutor(a.workers) as pool:
        ok = list(pool.map(lambda k: fetch(k, root), chosen))
    missing = []
    for key, good in zip(chosen, ok):
        if not good:
            continue
        split, image = key
        lab = root / "labels" / split / f"{image}.txt"
        lab.parent.mkdir(parents=True, exist_ok=True)
        lab.write_text("".join(f"{c} {x:.6f} {y:.6f} {w:.6f} {h:.6f}\n" for c, x, y, w, h in boxes[key]),
                       encoding="utf-8")
        gaps = sorted({HAND, PACKAGE, FACE} - verified[key] - {c for c, *_ in boxes[key]})
        if gaps:
            missing.append((split, image, " ".join(map(str, gaps))))
    with (root / "unverified.csv").open("w", encoding="utf-8", newline="") as f:
        w = csv.writer(f)
        w.writerow(["split", "image", "classes_to_pseudo_label"])
        w.writerows(missing)
    print(f"downloaded {sum(ok)} of {len(chosen)}; {len(missing)} photos need pseudo labels")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
