"""Face score of the CURRENT service check (app/photo.py: YuNet + BlazeFace + second look) on every
face-checked val/test photo and on box_test, so it can be joined with the new detector.

    python training/service_face_scores.py <datasets folder> [part] [parts]
        -> runs/detector_v1/service_face_<part>.json  (parts run side by side, each on its own share)
"""
import json
import os
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import cv2
import numpy as np
from app.photo import PhotoChecker

FACE = 2


def main() -> int:
    run = Path(sys.argv[1]) / "runs" / os.environ.get("DETECTOR", "detector_v1")
    part, parts = (int(sys.argv[2]), int(sys.argv[3])) if len(sys.argv) > 3 else (0, 1)
    out_path = run / f"service_face_{part}.json"
    data = json.loads((run / "boxes.json").read_text(encoding="utf-8"))
    out = json.loads(out_path.read_text(encoding="utf-8")) if out_path.exists() else {}
    checker = PhotoChecker()
    todo = [r["img"] for split in ("box_test", "val", "test") for r in data[split]
            if split == "box_test" or FACE in r["checked"]][part::parts]
    for i, img in enumerate(todo):
        if img in out:
            continue
        ev = checker.evidence(cv2.imdecode(np.fromfile(img, np.uint8), cv2.IMREAD_COLOR))
        out[img] = [round(c.probability, 4) for c in ev.candidates]
        if i % 250 == 0:
            out_path.write_text(json.dumps(out), encoding="utf-8")
            print(i, len(todo), flush=True)
    out_path.write_text(json.dumps(out), encoding="utf-8")
    print("done")
    return 0


if __name__ == "__main__":
    sys.exit(main())
