"""Second look on hands: cut out every place the detector suspects and ask MediaPipe Hands.

Runs in the SERVICE environment (it has MediaPipe). MediaPipe gives no detection score, so the
strictest of LEVELS that still finds a hand in the middle of the close-up is used as the score.
Only saves evidence; hand_rule.py chooses the rule on validation.

    python training/hand_close_up.py <datasets folder>      -> runs/detector_v1/hand_close_up.json
"""
import json
import os
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import cv2
import numpy as np
from app.photo import LOOK, MODELS, close_up, mp, mp_tasks, vision

HAND, LEVELS, ZOOMS, TOP = 0, (0.7, 0.5, 0.3), (1.5, 2.5), 3


def iou(a, b):
    w, h = min(a[2], b[2]) - max(a[0], b[0]), min(a[3], b[3]) - max(a[1], b[1])
    if w <= 0 or h <= 0:
        return 0.0
    return w * h / ((a[2] - a[0]) * (a[3] - a[1]) + (b[2] - b[0]) * (b[3] - b[1]) - w * h)


def join(row, cls):
    """Boxes of one class seen in the plain and the mirrored photo: [plain score, mirror score, box]."""
    out = [[b[1], 0.0, b[2:]] for b in row["plain"] if b[0] == cls]
    for b in (b for b in row["mirror"] if b[0] == cls):
        near = max((o for o in out if o[1] == 0.0), key=lambda o: iou(o[2], b[2:]), default=None)
        if near is not None and iou(near[2], b[2:]) >= 0.5:
            near[1] = b[1]
        else:
            out.append([0.0, b[1], b[2:]])
    return sorted(out, key=lambda o: -(o[0] + o[1]))


class HandLook:
    def __init__(self):
        data = (MODELS / "hand_landmarker.task").read_bytes()
        self.nets = [(lv, vision.HandLandmarker.create_from_options(vision.HandLandmarkerOptions(
            base_options=mp_tasks.BaseOptions(model_asset_buffer=data), num_hands=2,
            min_hand_detection_confidence=lv, min_hand_presence_confidence=lv))) for lv in LEVELS]

    def __call__(self, img, box) -> float:
        x, y, size, best = (box[0] + box[2]) / 2, (box[1] + box[3]) / 2, max(box[2] - box[0], box[3] - box[1]), 0.0
        for zoom in ZOOMS:
            cut = cv2.cvtColor(close_up(img, x, y, size * zoom, None), cv2.COLOR_BGR2RGB)
            view = mp.Image(image_format=mp.ImageFormat.SRGB, data=np.ascontiguousarray(cut))
            for lv, net in self.nets:
                if lv <= best:
                    break
                marks = net.detect(view).hand_landmarks
                if any(max(abs(np.mean([p.x for p in m]) - .5), abs(np.mean([p.y for p in m]) - .5)) < .25
                       for m in marks):
                    best = lv
                    break
        return best


def main() -> int:
    run = Path(sys.argv[1]) / "runs" / os.environ.get("DETECTOR", "detector_v1")
    data, look, out = json.loads((run / "boxes.json").read_text(encoding="utf-8")), HandLook(), {}
    for split, rows in data.items():
        rows = [r for r in rows if split == "box_test" or HAND in r["checked"]]
        for i, r in enumerate(rows):
            hands = join(r, HAND)[:TOP]
            if hands:
                img = cv2.imdecode(np.fromfile(r["img"], np.uint8), cv2.IMREAD_COLOR)
                out[r["img"]] = [[p, m, look(img, b), b] for p, m, b in hands]
            else:
                out[r["img"]] = []
            if i % 500 == 0:
                print(split, i, len(rows), flush=True)
    (run / "hand_close_up.json").write_text(json.dumps(out), encoding="utf-8")
    print("done")
    return 0


if __name__ == "__main__":
    sys.exit(main())
