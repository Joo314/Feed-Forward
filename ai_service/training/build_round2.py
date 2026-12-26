"""Build the round-2 TRAIN set without touching the original files.

  datasets/round2_set/<source>/images/...  hard links to the original photos (no extra disk)
  datasets/round2_set/<source>/labels/...  original labels + teacher boxes for classes that were
                                           never checked by a person in that photo
Teacher = detector_v1, only above the score where >= 97 % of its boxes were right on validation
(Open Images photos, IoU >= 0.3): hand 0.60 (97.5 %), package 0.80 (96.6 %), face 0.80 (98.9 %).
A teacher box is not added where a box of that class already overlaps it (IoU >= 0.3). WIDER has
every face drawn by people, so there only hands and packages are added.

Sources: Open Images train part (open_images/images/validation), WIDER train, synthetic, and the
round-2 downloads (open_images/round2). Validation and test lists are copied unchanged.

    python training/build_round2.py <datasets folder>   -> yolo_r2/{train,val,test}.txt, data.yaml, teacher_log.csv
"""
import csv
import os
import shutil
import sys
from pathlib import Path

from train_brand import read

HAND, PACKAGE, FACE = 0, 1, 2
TEACH = {HAND: 0.60, PACKAGE: 0.80, FACE: 0.80}


def iou(a, b):
    w, h = min(a[2], b[2]) - max(a[0], b[0]), min(a[3], b[3]) - max(a[1], b[1])
    if w <= 0 or h <= 0:
        return 0.0
    return w * h / ((a[2] - a[0]) * (a[3] - a[1]) + (b[2] - b[0]) * (b[3] - b[1]) - w * h)


def xyxy(r):
    return r[1] - r[3] / 2, r[2] - r[4] / 2, r[1] + r[3] / 2, r[2] + r[4] / 2


def main() -> int:
    from ultralytics import YOLO
    root = Path(sys.argv[1])
    out = root / "round2_set"
    model = YOLO(str(root / "runs" / "detector_v1" / "weights" / "best.pt"))
    oi = root / "open_images"
    gaps = {}
    for name, sub in (("unverified.csv", "validation"), ("unverified_round2.csv", None)):
        with (oi / name).open(encoding="utf-8") as f:
            for r in csv.DictReader(f):
                if sub is None or r["split"] == sub:
                    base = oi / ("round2" if sub is None else "") / "images" / r["split"] / f"{r['image']}.jpg"
                    gaps[str(Path(os.path.normpath(base)))] = {int(c) for c in r["classes_to_pseudo_label"].split()}

    sources = []   # (photo, label, classes the teacher may add)
    for p in sorted((oi / "images" / "validation").glob("*.jpg")):
        sources.append((p, oi / "labels" / "validation" / f"{p.stem}.txt", gaps.get(str(p), set()) & set(TEACH)))
    for split in ("validation", "test", "train"):
        for p in sorted((oi / "round2" / "images" / split).glob("*.jpg")):
            sources.append((p, oi / "round2" / "labels" / split / f"{p.stem}.txt",
                            gaps.get(str(p), set()) & set(TEACH)))
    wt = root / "wider_face" / "WIDER_train"
    for p in sorted((wt / "images").rglob("*.jpg")):
        sources.append((p, wt / "labels" / p.relative_to(wt / "images").with_suffix(".txt"), {HAND, PACKAGE}))
    for p in sorted((root / "synthetic" / "images").glob("*.jpg")):
        sources.append((p, root / "synthetic" / "labels" / f"{p.stem}.txt", set()))

    log_f = (root / "round2_teacher_log.csv").open("w", encoding="utf-8", newline="")
    log = csv.writer(log_f)
    log.writerow(["photo", "class", "score"])
    train, added = [], {HAND: 0, PACKAGE: 0, FACE: 0}
    for i, (p, lab, teach) in enumerate(sources):
        rel = p.relative_to(root)
        img_dst = out / rel
        lab_dst = out / Path(*["labels" if x == "images" else x for x in rel.parts]).with_suffix(".txt")
        img_dst.parent.mkdir(parents=True, exist_ok=True)
        lab_dst.parent.mkdir(parents=True, exist_ok=True)
        if not img_dst.exists():
            os.link(p, img_dst)
        rows = [list(map(float, l.split())) for l in lab.read_text().splitlines() if l.strip()] if lab.exists() else []
        if teach:
            res = model.predict(read(p), imgsz=960, conf=min(TEACH.values()), verbose=False)[0]
            h, w = res.orig_shape
            for c, s, (x0, y0, x1, y1) in zip(res.boxes.cls.tolist(), res.boxes.conf.tolist(), res.boxes.xyxy.tolist()):
                c = int(c)
                if c in teach and s >= TEACH[c]:
                    box = (x0 / w, y0 / h, x1 / w, y1 / h)
                    if not any(int(r[0]) == c and iou(xyxy(r), box) >= 0.3 for r in rows):
                        rows.append([c, (box[0] + box[2]) / 2, (box[1] + box[3]) / 2, box[2] - box[0], box[3] - box[1]])
                        added[c] += 1
                        log.writerow([str(rel), c, round(s, 3)])
        lab_dst.write_text("".join(f"{int(r[0])} {r[1]:.6f} {r[2]:.6f} {r[3]:.6f} {r[4]:.6f}\n" for r in rows),
                           encoding="utf-8")
        train.append(str(img_dst))
        if i % 2000 == 0:
            print(i, len(sources), added, flush=True)
    log_f.close()
    y = root / "yolo_r2"
    y.mkdir(exist_ok=True)
    (y / "train.txt").write_text("\n".join(train) + "\n", encoding="utf-8")
    for s in ("val", "test"):
        shutil.copyfile(root / "yolo" / f"{s}.txt", y / f"{s}.txt")
    (y / "data.yaml").write_text((root / "yolo" / "data.yaml").read_text(encoding="utf-8").replace(
        "path: " + (root / "yolo").as_posix(), "path: " + y.as_posix()), encoding="utf-8")
    print("train photos", len(train), "teacher boxes added", added)
    return 0


if __name__ == "__main__":
    sys.exit(main())
