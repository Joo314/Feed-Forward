"""MediaPipe Hands on the whole photo (as the current service does), for hand-checked val/test photos
and box_test. Saves, per photo, every hand found: [score, x0, y0, x1, y1] in pixels of the photo.

    python training/hand_full_photo.py <datasets folder>   -> runs/detector_v1/hand_full_photo.json
"""
import json
import os
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import cv2
import numpy as np
from app.photo import LARGE, MODELS, SMALL, mp, mp_tasks, square, vision


def main() -> int:
    run = Path(sys.argv[1]) / "runs" / os.environ.get("DETECTOR", "detector_v1")
    data = json.loads((run / "boxes.json").read_text(encoding="utf-8"))
    net = vision.HandLandmarker.create_from_options(vision.HandLandmarkerOptions(
        base_options=mp_tasks.BaseOptions(model_asset_buffer=(MODELS / "hand_landmarker.task").read_bytes()),
        num_hands=4, min_hand_detection_confidence=0.1, min_hand_presence_confidence=0.1))
    out = {}
    for split in ("box_test", "val", "test"):
        for r in data[split]:
            if split != "box_test" and 0 not in r["checked"]:
                continue
            img = cv2.imdecode(np.fromfile(r["img"], np.uint8), cv2.IMREAD_COLOR)
            longest, found = max(img.shape[:2]), []
            for n in (SMALL, LARGE):
                res = net.detect(mp.Image(image_format=mp.ImageFormat.SRGB, data=np.ascontiguousarray(
                    cv2.cvtColor(square(img, n), cv2.COLOR_BGR2RGB))))
                for marks, side in zip(res.hand_landmarks, res.handedness):
                    xs, ys = [p.x * longest for p in marks], [p.y * longest for p in marks]
                    found.append([round(side[0].score, 4), *(round(v, 1) for v in (min(xs), min(ys), max(xs), max(ys)))])
            out[r["img"]] = found
    (run / "hand_full_photo.json").write_text(json.dumps(out), encoding="utf-8")
    print("done", len(out))
    return 0


if __name__ == "__main__":
    sys.exit(main())
