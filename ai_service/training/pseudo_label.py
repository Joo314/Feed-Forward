"""Fill classes a public dataset does not annotate, with teacher models (pseudo labels).

- WIDER FACE has faces only: hands are added with MediaPipe Hand Landmarker.
- Open Images photos list in unverified.csv the classes that were never checked there:
  faces are added with YuNet, hands with MediaPipe. Packages are never guessed here; the
  round-2 teacher (our own trained YOLO) fills them later.

Only confident detections are written (YuNet >= FACE_MIN, MediaPipe >= HAND_MIN): a missed
object costs less than a wrong box. Every added line is also logged in pseudo_log.csv so the
numbers in the report can say exactly how many labels came from teachers.

    python training/pseudo_label.py <datasets folder>
"""
import csv
import sys
from pathlib import Path

import cv2
import mediapipe as mp
import numpy as np
from mediapipe.tasks import python as mp_tasks
from mediapipe.tasks.python import vision

HAND, PACKAGE, FACE = 0, 1, 2
FACE_MIN = 0.80
HAND_MIN = 0.60
MODELS = Path(__file__).resolve().parents[1] / "app" / "models"


class Teacher:
    def __init__(self):
        onnx = np.frombuffer((MODELS / "face_detection_yunet_2023mar.onnx").read_bytes(), np.uint8)
        self.yunet = cv2.FaceDetectorYN.create("onnx", onnx, np.empty(0, np.uint8), (320, 320), FACE_MIN, 0.3, 500)
        opts = vision.HandLandmarkerOptions(
            base_options=mp_tasks.BaseOptions(model_asset_buffer=(MODELS / "hand_landmarker.task").read_bytes()),
            num_hands=6, min_hand_detection_confidence=HAND_MIN, min_hand_presence_confidence=HAND_MIN)
        self.hands = vision.HandLandmarker.create_from_options(opts)

    def faces(self, img):
        h, w = img.shape[:2]
        self.yunet.setInputSize((w, h))
        found = self.yunet.detect(img)[1]
        out = []
        for f in [] if found is None else found:
            x, y, bw, bh = (float(v) for v in f[:4])
            x0, y0, x1, y1 = max(0, x), max(0, y), min(w, x + bw), min(h, y + bh)
            if min(x1 - x0, y1 - y0) >= 8:
                out.append((FACE, (x0 + x1) / 2 / w, (y0 + y1) / 2 / h, (x1 - x0) / w, (y1 - y0) / h))
        return out

    def hand_boxes(self, img):
        h, w = img.shape[:2]
        rgb = mp.Image(image_format=mp.ImageFormat.SRGB, data=np.ascontiguousarray(cv2.cvtColor(img, cv2.COLOR_BGR2RGB)))
        out = []
        for marks in self.hands.detect(rgb).hand_landmarks:
            xs = [p.x for p in marks]
            ys = [p.y for p in marks]
            x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys)
            pad_x, pad_y = 0.12 * (x1 - x0), 0.12 * (y1 - y0)       # landmarks sit inside the skin edge
            x0, x1 = max(0.0, x0 - pad_x), min(1.0, x1 + pad_x)
            y0, y1 = max(0.0, y0 - pad_y), min(1.0, y1 + pad_y)
            if (x1 - x0) * w >= 12 and (y1 - y0) * h >= 12:
                out.append((HAND, (x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0))
        return out


def add(label: Path, rows, log, source):
    if not rows:
        return
    with label.open("a", encoding="utf-8") as f:
        for c, x, y, w, h in rows:
            f.write(f"{c} {x:.6f} {y:.6f} {w:.6f} {h:.6f}\n")
            log.writerow([source, label.name, c])


def read(path: Path):
    return cv2.imdecode(np.fromfile(str(path), np.uint8), cv2.IMREAD_COLOR)


def main(root: str) -> int:
    root = Path(root)
    if (root / "pseudo_log.csv").exists():
        print("pseudo labels were already added; re-run wider_to_yolo.py and openimages_subset.py first,"
              " then delete pseudo_log.csv")
        return 1
    t = Teacher()
    with (root / "pseudo_log.csv").open("w", encoding="utf-8", newline="") as lf:
        log = csv.writer(lf)
        log.writerow(["source", "label_file", "class"])
        n = 0
        for folder in ("WIDER_train", "WIDER_val"):
            for img_path in sorted((root / "wider_face" / folder / "images").rglob("*.jpg")):
                img = read(img_path)
                lab = root / "wider_face" / folder / "labels" / img_path.relative_to(
                    root / "wider_face" / folder / "images").with_suffix(".txt")
                add(lab, t.hand_boxes(img), log, "wider")
                n += 1
                if n % 1000 == 0:
                    print(n, flush=True)
        oi = root / "open_images"
        with (oi / "unverified.csv").open(encoding="utf-8") as f:
            for r in csv.DictReader(f):
                need = {int(c) for c in r["classes_to_pseudo_label"].split()}
                img = read(oi / "images" / r["split"] / f"{r['image']}.jpg")
                if img is None:
                    continue
                rows = (t.faces(img) if FACE in need else []) + (t.hand_boxes(img) if HAND in need else [])
                add(oi / "labels" / r["split"] / f"{r['image']}.txt", rows, log, "open_images")
                n += 1
                if n % 1000 == 0:
                    print(n, flush=True)
    print(f"done: {n} photos checked")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv[1]))
