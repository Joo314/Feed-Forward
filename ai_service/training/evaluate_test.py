"""Final, honest evaluation of the detector on the held-out test photos (never used for tuning).

Two kinds of numbers:
1. Box metrics (Ultralytics val on the test list): mAP50, mAP50-95, precision, recall per class.
   These use every label, including teacher (pseudo) labels.
2. Per-photo decisions, the way the app uses the model ("is there a face / hand / box at all?"),
   counted ONLY where the class was checked by a human:
   - face  : WIDER FACE photos, and Open Images photos whose face class was verified
   - hand  : Open Images photos whose hand class was verified
   - box   : Open Images photos whose package class was verified
   For each class: recall = photos with the class where the model found it,
                   false alarm = photos verified to have none where the model still fired.
   Wilson 95% intervals are given so small counts are not over-sold.

    python training/evaluate_test.py <datasets folder> [--name detector_v1] [--conf 0.25]
"""
import argparse
import csv
import json
import math
import sys
from pathlib import Path

NAMES = {0: "hand", 1: "package", 2: "face"}


def wilson(k: int, n: int, z: float = 1.96):
    if n == 0:
        return None, None
    p = k / n
    d = 1 + z * z / n
    c = (p + z * z / (2 * n)) / d
    h = z * math.sqrt(p * (1 - p) / n + z * z / (4 * n * n)) / d
    return round(c - h, 4), round(c + h, 4)


def rate(k: int, n: int) -> dict:
    lo, hi = wilson(k, n)
    return {"hits": k, "photos": n, "rate": round(k / n, 4) if n else None, "ci95": [lo, hi]}


def label_path(img: Path) -> Path:
    parts = list(img.parts)
    i = len(parts) - 1 - parts[::-1].index("images")
    parts[i] = "labels"
    return Path(*parts).with_suffix(".txt")


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("root")
    ap.add_argument("--name", default="detector_v1")
    ap.add_argument("--conf", type=float, default=0.25)
    ap.add_argument("--imgsz", type=int, default=960)
    a = ap.parse_args(argv)
    from ultralytics import YOLO

    root = Path(a.root)
    run = root / "runs" / a.name
    model = YOLO(str(run / "weights" / "best.pt"))

    # 1. Box metrics on the full test list
    m = model.val(data=str(root / "yolo" / "data.yaml"), split="test", imgsz=a.imgsz, batch=4,
                  workers=2, project=str(run), name="test_eval", exist_ok=True, plots=True)
    box = {"all": {"precision": round(float(m.box.mp), 4), "recall": round(float(m.box.mr), 4),
                   "mAP50": round(float(m.box.map50), 4), "mAP50-95": round(float(m.box.map), 4)}}
    for i, c in enumerate(m.box.ap_class_index):
        p, r, ap50, ap = m.box.class_result(i)
        box[NAMES[int(c)]] = {"precision": round(float(p), 4), "recall": round(float(r), 4),
                              "mAP50": round(float(ap50), 4), "mAP50-95": round(float(ap), 4)}

    # 2. Per-photo decisions on human-verified classes only
    unverified = {}
    with open(root / "open_images" / "unverified.csv", encoding="utf-8") as f:
        for row in csv.DictReader(f):
            unverified[row["image"]] = {int(x) for x in row["classes_to_pseudo_label"].split()}

    photos = [Path(p) for p in (root / "yolo" / "test.txt").read_text(encoding="utf-8").splitlines() if p.strip()]
    counts = {c: {"tp": 0, "pos": 0, "fp": 0, "neg": 0} for c in NAMES}
    for start in range(0, len(photos), 16):
        chunk = photos[start:start + 16]
        results = model.predict([str(p) for p in chunk], imgsz=a.imgsz, conf=a.conf,
                                 verbose=False, batch=4)
        for img, res in zip(chunk, results):
            found = {int(c) for c in res.boxes.cls.tolist()}
            lp = label_path(img)
            truth = set()
            if lp.exists():
                truth = {int(l.split()[0]) for l in lp.read_text().splitlines() if l.strip()}
            wider = "wider_face" in img.parts
            for c in NAMES:
                if wider:
                    checked = c == 2                      # WIDER annotates faces only
                else:
                    checked = c not in unverified.get(img.stem, set())
                if not checked:
                    continue
                if c in truth:
                    counts[c]["pos"] += 1
                    counts[c]["tp"] += c in found
                else:
                    counts[c]["neg"] += 1
                    counts[c]["fp"] += c in found
        print(f"\r{min(start + 16, len(photos))}/{len(photos)} photos", end="", flush=True)
    print()

    per_photo = {NAMES[c]: {"found_when_present": rate(v["tp"], v["pos"]),
                            "false_alarm_when_absent": rate(v["fp"], v["neg"])}
                 for c, v in counts.items()}
    out = {"model": str(run / "weights" / "best.pt"), "test_photos": len(photos), "conf": a.conf,
           "imgsz": a.imgsz, "box_metrics_all_labels": box, "per_photo_human_verified": per_photo}
    (run / "test_eval.json").write_text(json.dumps(out, indent=2), encoding="utf-8")
    print(json.dumps(out, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
