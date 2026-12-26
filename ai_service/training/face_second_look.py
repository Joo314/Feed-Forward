"""Face decision with a second look, chosen on validation and reported once on test.

A strong detector score means a face. A weak one is only a suspicion: that place is cut out and
enlarged, and YuNet (already part of the service) must confirm it.

    face = any box with  score >= high   or   (score >= low and YuNet close-up >= confirm)

low, high and confirm: fewest validation false alarms while still finding a face in at least
--target of the validation photos that have one. Only human-checked photos are counted.
box_test (generated delivery photos) is scored with the chosen rule as an extra check.

    python training/face_second_look.py <datasets folder> [--target 0.98] [--reuse]
"""
import argparse
import csv
import json
import os
import sys
from pathlib import Path

import cv2
import numpy as np

from box_test_eval import group
from evaluate_test import label_path, rate

LOOK, FLOOR, FACE = 320, 0.03, 2
SURE = 0.70            # above this no second look is needed for any rule searched below
YUNET = Path(__file__).resolve().parents[1] / "app" / "models" / "face_detection_yunet_2023mar.onnx"


class SecondLook:
    def __init__(self):
        onnx = np.frombuffer(YUNET.read_bytes(), np.uint8)     # from memory: the path may be Arabic
        self.net = cv2.FaceDetectorYN.create("onnx", onnx, np.empty(0, np.uint8), (LOOK, LOOK), 0.05, 0.3, 500)

    def __call__(self, img, box) -> float:
        x, y = (box[0] + box[2]) / 2, (box[1] + box[3]) / 2
        size, best, (h, w) = max(box[2] - box[0], box[3] - box[1]), 0.0, img.shape[:2]
        for zoom in (1.6, 2.4):
            s = max(16, int(size * zoom))
            x0, y0 = int(x - s / 2), int(y - s / 2)
            cut = np.zeros((s, s, 3), np.uint8)
            xa, ya, xb, yb = max(0, x0), max(0, y0), min(w, x0 + s), min(h, y0 + s)
            cut[ya - y0:yb - y0, xa - x0:xb - x0] = img[ya:yb, xa:xb]
            cut = cv2.resize(cut, (LOOK, LOOK), interpolation=cv2.INTER_AREA if s > LOOK else cv2.INTER_LINEAR)
            for r in (None, cv2.ROTATE_90_CLOCKWISE, cv2.ROTATE_90_COUNTERCLOCKWISE, cv2.ROTATE_180):
                faces = self.net.detect(cut if r is None else cv2.rotate(cut, r))[1]
                for f in () if faces is None else faces:
                    if max(abs(f[0] + f[2] / 2 - LOOK / 2), abs(f[1] + f[3] / 2 - LOOK / 2)) < LOOK / 4:
                        best = max(best, float(f[14]))
        return best


def is_face(pairs, low, high, confirm) -> bool:
    return any(s >= high or (s >= low and q >= confirm) for s, q in pairs)


def counts(rows, rule):
    tp = pos = fp = neg = 0
    for r in rows:
        hit = is_face(r["c"], *rule)
        if r["face"]:
            pos, tp = pos + 1, tp + hit
        else:
            neg, fp = neg + 1, fp + hit
    return tp, pos, fp, neg


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("root")
    ap.add_argument("--target", type=float, default=0.98)
    ap.add_argument("--reuse", action="store_true", help="reuse the scores saved by an earlier run")
    a = ap.parse_args(argv)
    from ultralytics import YOLO

    root = Path(a.root)
    run = root / "runs" / os.environ.get("DETECTOR", "detector_v1")
    model, look = YOLO(str(run / "weights" / "best.pt")), SecondLook()

    def pairs(res):
        top = sorted(zip(res.boxes.conf.tolist(), res.boxes.xyxy.tolist()), reverse=True)[:4]
        return [[s, 1.0 if s >= SURE else look(res.orig_img, b)] for s, b in top]

    cache = run / "face_second_look_scores.json"
    if a.reuse and cache.exists():
        data = json.loads(cache.read_text(encoding="utf-8"))
    else:
        unverified = {}
        with open(root / "open_images" / "unverified.csv", encoding="utf-8") as f:
            for row in csv.DictReader(f):
                unverified[row["image"]] = {int(x) for x in row["classes_to_pseudo_label"].split()}
        data = {}
        for split in ("val", "test"):
            photos = [Path(p) for p in (root / "yolo" / f"{split}.txt").read_text(encoding="utf-8").splitlines()
                      if p.strip()]
            photos = [p for p in photos if "wider_face" in p.parts or FACE not in unverified.get(p.stem, set())]
            data[split] = []
            for i in range(0, len(photos), 16):
                part = photos[i:i + 16]
                for p, res in zip(part, model.predict([str(p) for p in part], imgsz=960, conf=FLOOR,
                                                      classes=[FACE], verbose=False, batch=4)):
                    lp = label_path(p)
                    face = lp.exists() and any(l.split()[0] == str(FACE)
                                               for l in lp.read_text().splitlines() if l.strip())
                    data[split].append({"img": str(p), "face": face, "c": pairs(res)})
        cache.write_text(json.dumps(data), encoding="utf-8")

    best = None
    for low in (0.03, 0.05, 0.08, 0.10, 0.14):
        for high in (x / 100 for x in range(14, 71, 2)):
            for confirm in (x / 100 for x in range(5, 96, 5)):
                tp, pos, fp, neg = counts(data["val"], (low, high, confirm))
                if high >= low and tp / pos >= a.target and (best is None or (fp, -tp) < best[0]):
                    best = ((fp, -tp), (low, high, confirm))
    if best is None:
        print("No rule reaches the target on validation")
        return 1
    rule = best[1]
    out = {"rule": dict(zip(("low", "high", "confirm"), rule)), "target": a.target, "chosen_on": "val"}
    for split in ("val", "test"):
        tp, pos, fp, neg = counts(data[split], rule)
        out[split] = {"found_when_present": rate(tp, pos), "false_alarm_when_absent": rate(fp, neg)}
    n = {"face": [0, 0], "no_face": [0, 0]}
    flagged = []
    for p in sorted((root / "box_test" / "images").glob("*.png")):
        g = "face" if group(p.stem) == "face" else "no_face"
        hit = is_face(pairs(model.predict(str(p), imgsz=960, conf=FLOOR, classes=[FACE], verbose=False)[0]), *rule)
        n[g][0] += hit
        n[g][1] += 1
        if hit and g == "no_face":
            flagged.append(p.name)
    out["box_test"] = {"faces_found": rate(*n["face"]), "false_alarms": rate(*n["no_face"]), "flagged": flagged}
    (run / "face_rule.json").write_text(json.dumps(out, indent=2), encoding="utf-8")
    print(json.dumps(out, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())
