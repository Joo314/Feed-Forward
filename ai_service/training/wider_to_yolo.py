"""Turn WIDER FACE train/val annotations into YOLO label files (class 2 = face).

Faces smaller than MIN_SIDE pixels are dropped: they cannot identify anyone and only add
noise. Boxes marked invalid by WIDER are dropped too.
Hand and package are not annotated in WIDER; pseudo_label.py fills them later.

    python training/wider_to_yolo.py <wider_face folder>
"""
import sys
from pathlib import Path

import cv2
import numpy as np

FACE = 2
MIN_SIDE = 8


def parse(gt: Path):
    lines = gt.read_text(encoding="utf-8").split("\n")
    i = 0
    while i < len(lines) and lines[i].strip():
        name = lines[i].strip()
        n = int(lines[i + 1])
        rows = lines[i + 2:i + 2 + max(n, 1)]
        boxes = []
        for r in rows[:n]:
            v = [int(x) for x in r.split()[:8]]
            x, y, w, h, invalid = v[0], v[1], v[2], v[3], v[7]
            if not invalid and min(w, h) >= MIN_SIDE:
                boxes.append((x, y, w, h))
        yield name, boxes
        i += 2 + max(n, 1)


def main(root: str) -> int:
    root = Path(root)
    total = kept = 0
    for split, folder in (("train", "WIDER_train"), ("val", "WIDER_val")):
        gt = root / "wider_face_split" / f"wider_face_{split}_bbx_gt.txt"
        for name, boxes in parse(gt):
            img_path = root / folder / "images" / name
            img = cv2.imdecode(np.fromfile(str(img_path), np.uint8), cv2.IMREAD_COLOR)
            if img is None:
                raise FileNotFoundError(img_path)
            H, W = img.shape[:2]
            out = root / folder / "labels" / Path(name).with_suffix(".txt")
            out.parent.mkdir(parents=True, exist_ok=True)
            out.write_text("".join(
                f"{FACE} {(x + w / 2) / W:.6f} {(y + h / 2) / H:.6f} {w / W:.6f} {h / H:.6f}\n"
                for x, y, w, h in boxes), encoding="utf-8")
            total += 1
            kept += len(boxes)
    print(f"{total} photos, {kept} face boxes")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv[1]))
