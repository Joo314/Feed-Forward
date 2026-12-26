"""Save every detector box (plain photo and mirrored photo) for val, test and box_test.

The decision rules (hand_rule.py, system_eval.py) are then studied from this one file without
running the network again. Nothing is chosen here.

    python training/collect_boxes.py <datasets folder>      -> runs/detector_v1/boxes.json
"""
import csv
import json
import os
import sys
from pathlib import Path

from evaluate_test import NAMES, label_path
from train_brand import read

FLOOR, BATCH = 0.01, 8


def boxes(res, mirror: bool) -> list:
    h, w = res.orig_shape
    out = []
    for c, s, (x0, y0, x1, y1) in zip(res.boxes.cls.tolist(), res.boxes.conf.tolist(), res.boxes.xyxy.tolist()):
        if mirror:
            x0, x1 = w - x1, w - x0
        out.append([int(c), round(s, 4), *(round(v, 1) for v in (x0, y0, x1, y1))])
    return out


def main() -> int:
    from ultralytics import YOLO
    root = Path(sys.argv[1])
    run = root / "runs" / os.environ.get("DETECTOR", "detector_v1")
    model = YOLO(str(run / "weights" / "best.pt"))
    unverified = {}
    with open(root / "open_images" / "unverified.csv", encoding="utf-8") as f:
        for row in csv.DictReader(f):
            unverified[row["image"]] = {int(x) for x in row["classes_to_pseudo_label"].split()}

    out = {}
    for split in ("val", "test", "box_test"):
        if split == "box_test":
            photos = sorted((root / "box_test" / "images").glob("*.png"))
        else:
            photos = [Path(p) for p in (root / "yolo" / f"{split}.txt").read_text(encoding="utf-8").splitlines()
                      if p.strip()]
        rows = []
        for i in range(0, len(photos), BATCH):
            part = photos[i:i + BATCH]
            imgs = [read(p) for p in part]
            views = [model.predict(v, imgsz=960, conf=FLOOR, verbose=False, batch=4)
                     for v in (imgs, [im[:, ::-1].copy() for im in imgs])]
            for p, a, b in zip(part, *views):
                row = {"img": str(p), "size": list(a.orig_shape), "plain": boxes(a, False), "mirror": boxes(b, True)}
                if split != "box_test":
                    lp = label_path(p)
                    lines = [l.split() for l in lp.read_text().splitlines() if l.strip()] if lp.exists() else []
                    row["truth"] = [[int(l[0]), *map(float, l[1:5])] for l in lines]
                    wider = "wider_face" in p.parts
                    row["checked"] = [c for c in NAMES
                                      if (c == 2 if wider else c not in unverified.get(p.stem, set()))]
                rows.append(row)
            if i % 400 == 0:
                print(split, i, len(photos), flush=True)
        out[split] = rows
    (run / "boxes.json").write_text(json.dumps(out), encoding="utf-8")
    print("done")
    return 0


if __name__ == "__main__":
    sys.exit(main())
