"""Test the detector on AI-generated delivery photos of OUR box (never used in training).

The photos were made from text prompts plus two reference views of the box, with a different
generator than the training composites. Each file name starts with its group, and the truth of
every photo was checked by eye before scoring:

  a  accept      : hand holds our box, no face               -> app should ACCEPT
  p00_accept     : same as a
  f / p01_face   : hand + our box + a visible face           -> app should ask for a RETAKE
  n / p02_floor  : our box with no hand                      -> RETAKE (no hand)
  o / p03        : hand holds other packaging (bag, pizza..) -> detector cannot tell brands apart:
                   reported only, to show what "package" means
  e              : empty hand, nothing held                  -> RETAKE (no package)

The app decision uses the thresholds chosen on validation (thresholds.json):
accept = hand found AND package found AND no face found.

    python training/box_test_eval.py <datasets folder> [--name detector_v1] [--exclude a14,...]
"""
import argparse
import json
import sys
from pathlib import Path

GROUPS = {"a": "accept", "p00": "accept", "f": "face", "p01": "face", "n": "no_hand",
          "p02": "no_hand", "o": "other_pack", "p03": "other_pack", "e": "empty_hand"}
EXPECT = {"accept": True, "face": False, "no_hand": False, "other_pack": None, "empty_hand": False}


def group(stem: str) -> str:
    key = stem.split("_")[0]
    return GROUPS.get(key, GROUPS.get(key[0]))


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("root")
    ap.add_argument("--name", default="detector_v1")
    ap.add_argument("--imgsz", type=int, default=960)
    ap.add_argument("--exclude", default="")
    a = ap.parse_args(argv)
    from ultralytics import YOLO

    root = Path(a.root)
    run = root / "runs" / a.name
    th = json.loads((run / "thresholds.json").read_text(encoding="utf-8"))["classes"]
    t = {0: th["hand"]["threshold"], 1: th["package"]["threshold"], 2: th["face"]["threshold"]}
    skip = {s for s in a.exclude.split(",") if s}
    photos = sorted(p for p in (root / "box_test" / "images").glob("*.png") if p.stem not in skip)
    model = YOLO(str(run / "weights" / "best.pt"))

    rows, summary = [], {}
    for p in photos:
        res = model.predict(str(p), imgsz=a.imgsz, conf=0.01, verbose=False)[0]
        best = {0: 0.0, 1: 0.0, 2: 0.0}
        for c, s in zip(res.boxes.cls.tolist(), res.boxes.conf.tolist()):
            best[int(c)] = max(best[int(c)], float(s))
        found = {c: best[c] >= t[c] for c in best}
        accept = found[0] and found[1] and not found[2]
        g = group(p.stem)
        rows.append({"photo": p.name, "group": g, "hand": round(best[0], 3), "package": round(best[1], 3),
                     "face": round(best[2], 3), "accept": accept,
                     "correct": None if EXPECT[g] is None else accept == EXPECT[g]})
        s = summary.setdefault(g, {"photos": 0, "hand_found": 0, "package_found": 0, "face_found": 0,
                                   "accepted": 0})
        s["photos"] += 1
        s["hand_found"] += found[0]
        s["package_found"] += found[1]
        s["face_found"] += found[2]
        s["accepted"] += accept

    out = {"thresholds": {"hand": t[0], "package": t[1], "face": t[2]}, "excluded": sorted(skip),
           "summary": summary, "photos": rows}
    (run / "box_test_eval.json").write_text(json.dumps(out, indent=2), encoding="utf-8")
    print(json.dumps(summary, indent=2))
    for r in rows:
        if r["correct"] is False:
            print("WRONG", r)
    return 0


if __name__ == "__main__":
    sys.exit(main())
