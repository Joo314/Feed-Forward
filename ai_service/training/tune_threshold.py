"""Choose each class's confidence threshold on the VALIDATION photos, then report it once on TEST.

The app asks one question per photo and class: "is there a face / hand / box?". A photo counts as
"found" when the model's best box of that class has confidence >= the threshold. Only classes a
human checked in that photo are counted (same rule as evaluate_test.py).

Rule: face threshold = the highest value that still finds a face in >= --face-target of validation
photos that have one (privacy first: a missed face is worse than a retake). Hand and box use the
threshold that maximises Youden's J (found rate - false-alarm rate) on validation.
The test photos are never used to choose anything; they only report the chosen thresholds.

    python training/tune_threshold.py <datasets folder> [--name detector_v1] [--face-target 0.98]
"""
import argparse
import csv
import json
import sys
from pathlib import Path

from evaluate_test import NAMES, label_path, rate

GRID = [round(0.01 * i, 2) for i in range(1, 100)]


def score(model, root: Path, split: str, imgsz: int, unverified: dict) -> list:
    """One pass over a split: per photo, best confidence per class and the human-checked truth."""
    photos = [Path(p) for p in (root / "yolo" / f"{split}.txt").read_text(encoding="utf-8").splitlines()
              if p.strip()]
    rows = []
    for start in range(0, len(photos), 16):
        chunk = photos[start:start + 16]
        for img, res in zip(chunk, model.predict([str(p) for p in chunk], imgsz=imgsz, conf=0.01,
                                                 verbose=False, batch=4)):
            best = {c: 0.0 for c in NAMES}
            for c, s in zip(res.boxes.cls.tolist(), res.boxes.conf.tolist()):
                best[int(c)] = max(best[int(c)], float(s))
            lp = label_path(img)
            truth = {int(l.split()[0]) for l in lp.read_text().splitlines() if l.strip()} if lp.exists() else set()
            wider = "wider_face" in img.parts
            checked = {c for c in NAMES if (c == 2 if wider else c not in unverified.get(img.stem, set()))}
            rows.append({"best": best, "truth": truth, "checked": checked})
        print(f"\r{split}: {min(start + 16, len(photos))}/{len(photos)}", end="", flush=True)
    print()
    return rows


def counts(rows: list, c: int, t: float) -> tuple:
    tp = pos = fp = neg = 0
    for r in rows:
        if c not in r["checked"]:
            continue
        hit = r["best"][c] >= t
        if c in r["truth"]:
            pos += 1
            tp += hit
        else:
            neg += 1
            fp += hit
    return tp, pos, fp, neg


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("root")
    ap.add_argument("--name", default="detector_v1")
    ap.add_argument("--imgsz", type=int, default=960)
    ap.add_argument("--face-target", type=float, default=0.98)
    a = ap.parse_args(argv)
    from ultralytics import YOLO

    root = Path(a.root)
    run = root / "runs" / a.name
    model = YOLO(str(run / "weights" / "best.pt"))
    unverified = {}
    with open(root / "open_images" / "unverified.csv", encoding="utf-8") as f:
        for row in csv.DictReader(f):
            unverified[row["image"]] = {int(x) for x in row["classes_to_pseudo_label"].split()}

    val = score(model, root, "val", a.imgsz, unverified)
    test = score(model, root, "test", a.imgsz, unverified)

    chosen, curve = {}, {}
    for c, name in NAMES.items():
        curve[name] = []
        for t in GRID:
            tp, pos, fp, neg = counts(val, c, t)
            curve[name].append({"t": t, "found": tp / pos if pos else 0, "false_alarm": fp / neg if neg else 0})
        if name == "face":
            ok = [p for p in curve[name] if p["found"] >= a.face_target]
            chosen[name] = max(p["t"] for p in ok) if ok else GRID[0]
        else:
            chosen[name] = max(curve[name], key=lambda p: p["found"] - p["false_alarm"])["t"]

    report = {}
    for c, name in NAMES.items():
        t = chosen[name]
        report[name] = {"threshold": t}
        for split, rows in (("val", val), ("test", test)):
            tp, pos, fp, neg = counts(rows, c, t)
            report[name][split] = {"found_when_present": rate(tp, pos), "false_alarm_when_absent": rate(fp, neg)}
    out = {"model": str(run / "weights" / "best.pt"), "imgsz": a.imgsz, "face_target": a.face_target,
           "chosen_on": "val", "reported_on": "test", "classes": report, "val_curve": curve}
    (run / "thresholds.json").write_text(json.dumps(out, indent=2), encoding="utf-8")
    print(json.dumps({"classes": report}, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
