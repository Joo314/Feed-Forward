"""Trained handover-photo models (detector_v1 + brand_v2) and the rules chosen for them on validation.

Detector: one network finds hands, packages and faces. Every limit lives in models/proof_config.json,
written by training/export_onnx.py from the validation results, so code and report cannot drift apart.

  face    : a box with score >= high, or >= low and YuNet confirms it on an enlarged close-up
  hand    : a box with score >= high, or >= low and MediaPipe Hands confirms it on a close-up
  package : a box with score >= package.min_score
  ours    : the package crop scored by the brand model; >= sure_min accept, accept_min..sure_min review
  held    : a confirmed hand box touches one of our boxes (gap <= contact_max_gap x the box's long side)
"""
import json
import os
from dataclasses import dataclass, field
from pathlib import Path

import cv2
import numpy as np
import onnxruntime as ort

HAND, PACKAGE, FACE = 0, 1, 2
FACE_SURE = 0.70      # a face box this strong needs no second look (as in training/face_second_look.py)
FACE_TOP = 4          # strongest face boxes that get a second look
LOOK = 320
FACE_ZOOMS = (1.6, 2.4)
HAND_LEVELS = (0.7, 0.5, 0.3)   # MediaPipe confidence levels of training/hand_close_up.py
HAND_ZOOMS = (1.5, 2.5)


def letterbox(img, side: int):
    """Same resize and grey padding as Ultralytics' LetterBox (centred, value 114)."""
    h, w = img.shape[:2]
    r = min(side / h, side / w)
    nw, nh = int(round(w * r)), int(round(h * r))
    dw, dh = (side - nw) / 2, (side - nh) / 2
    if (nw, nh) != (w, h):
        img = cv2.resize(img, (nw, nh), interpolation=cv2.INTER_LINEAR)
    top, bottom = int(round(dh - 0.1)), int(round(dh + 0.1))
    left, right = int(round(dw - 0.1)), int(round(dw + 0.1))
    img = cv2.copyMakeBorder(img, top, bottom, left, right, cv2.BORDER_CONSTANT, value=(114, 114, 114))
    return img, r, left, top


def brand_crop(img, box, side: int, margin: float, pad: int):
    """Square crop around a pixel box, padded grey, resized (identical to training/train_brand.crop)."""
    x0, y0, x1, y1 = box
    s = max(8, int(round(max(x1 - x0, y1 - y0) * margin)))
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    left, top = int(round(cx - s / 2)), int(round(cy - s / 2))
    h, w = img.shape[:2]
    out = np.full((s, s, 3), pad, np.uint8)
    xa, ya, xb, yb = max(0, left), max(0, top), min(w, left + s), min(h, top + s)
    if xb > xa and yb > ya:
        out[ya - top:yb - top, xa - left:xb - left] = img[ya:yb, xa:xb]
    return cv2.resize(out, (side, side), interpolation=cv2.INTER_AREA if s > side else cv2.INTER_LINEAR)


def gap(a, b) -> float:
    """Empty space between two boxes, as a share of the longer side of b (0 when they touch)."""
    return max(0.0, max(a[0], b[0]) - min(a[2], b[2]), max(a[1], b[1]) - min(a[3], b[3])) / max(
        b[2] - b[0], b[3] - b[1], 1.0)


@dataclass
class ProofResult:
    face: bool = False
    hands: list = field(default_factory=list)       # confirmed hand boxes (pixels)
    hand_score: float = 0.0
    package: bool = False
    package_score: float = 0.0                       # strongest package box, 0 when none
    brand: float | None = None                       # best "ours" probability over the package boxes
    ours: str = "no"                                 # "yes", "doubt" or "no"
    held: bool | None = None                         # None when there is no hand or no box of ours


def face_cut(img, x, y, s):
    """Black-padded square around a point, as in training/face_second_look.py."""
    x0, y0 = int(x - s / 2), int(y - s / 2)
    h, w = img.shape[:2]
    cut = np.zeros((s, s, 3), np.uint8)
    xa, ya, xb, yb = max(0, x0), max(0, y0), min(w, x0 + s), min(h, y0 + s)
    if xb > xa and yb > ya:
        cut[ya - y0:yb - y0, xa - x0:xb - x0] = img[ya:yb, xa:xb]
    return cv2.resize(cut, (LOOK, LOOK), interpolation=cv2.INTER_AREA if s > LOOK else cv2.INTER_LINEAR)


class ProofModels:
    def __init__(self, models: Path, yunet, hand_nets, hand_cut, to_mp):
        """yunet: YuNet set to LOOK x LOOK; hand_nets: {level: MediaPipe HandLandmarker};
        hand_cut(img, x, y, side) and to_mp(img) are photo.py's close-up and image helpers."""
        self.cfg = json.loads((models / "proof_config.json").read_text(encoding="utf-8"))
        self.yunet, self.hand_nets, self.hand_cut, self.to_mp = yunet, hand_nets, hand_cut, to_mp
        opts = ort.SessionOptions()
        opts.log_severity_level = 3
        # Idle threads must not spin: they would take the cores OpenCV and MediaPipe need next.
        opts.add_session_config_entry("session.intra_op.allow_spinning", "0")
        opts.intra_op_num_threads = min(8, os.cpu_count() or 1)
        cpu = ["CPUExecutionProvider"]
        # Read as bytes: onnxruntime, like OpenCV, may fail on paths with Arabic letters on Windows.
        self.det = ort.InferenceSession((models / self.cfg["detector"]["file"]).read_bytes(), opts, providers=cpu)
        self.brand = ort.InferenceSession((models / self.cfg["brand"]["file"]).read_bytes(), opts, providers=cpu)

    def yunet_look(self, img, box) -> float:
        """Best YuNet score near the middle of enlarged, turned close-ups of the box."""
        x, y = (box[0] + box[2]) / 2, (box[1] + box[3]) / 2
        size, best = max(box[2] - box[0], box[3] - box[1]), 0.0
        for zoom in FACE_ZOOMS:
            cut = face_cut(img, x, y, max(16, int(size * zoom)))
            for r in (None, cv2.ROTATE_90_CLOCKWISE, cv2.ROTATE_90_COUNTERCLOCKWISE, cv2.ROTATE_180):
                faces = self.yunet.detect(cut if r is None else cv2.rotate(cut, r))[1]
                for f in () if faces is None else faces:
                    if max(abs(f[0] + f[2] / 2 - LOOK / 2), abs(f[1] + f[3] / 2 - LOOK / 2)) < LOOK / 4:
                        best = max(best, float(f[14]))
        return best

    def hand_look(self, img, box) -> float:
        """Strictest MediaPipe level that finds a hand in the middle of a close-up of the box."""
        x, y = (box[0] + box[2]) / 2, (box[1] + box[3]) / 2
        size, best = max(box[2] - box[0], box[3] - box[1]), 0.0
        for zoom in HAND_ZOOMS:
            view = self.to_mp(self.hand_cut(img, x, y, size * zoom))
            for lv in HAND_LEVELS:
                if lv <= best:
                    break
                marks = self.hand_nets[lv].detect(view).hand_landmarks
                if any(max(abs(np.mean([p.x for p in m]) - .5), abs(np.mean([p.y for p in m]) - .5)) < .25
                       for m in marks):
                    best = lv
                    break
        return best

    def detect(self, img):
        """[(class, score, x0, y0, x1, y1)] in pixels of img, strongest first."""
        side = self.cfg["detector"]["imgsz"]
        view, r, left, top = letterbox(img, side)
        x = np.ascontiguousarray(view[..., ::-1].transpose(2, 0, 1))[None].astype(np.float32) / 255
        out = self.det.run(None, {self.det.get_inputs()[0].name: x})[0][0]
        h, w = img.shape[:2]
        found = []
        for x0, y0, x1, y1, s, c in out:
            if s <= 0:
                continue
            x0, x1 = np.clip([(x0 - left) / r, (x1 - left) / r], 0, w)
            y0, y1 = np.clip([(y0 - top) / r, (y1 - top) / r], 0, h)
            found.append((int(c), float(s), float(x0), float(y0), float(x1), float(y1)))
        return sorted(found, key=lambda f: -f[1])

    def ours_score(self, img, box) -> float:
        b = self.cfg["brand"]
        c = brand_crop(img, box, b["side"], b["margin"], b["pad"])
        x = np.ascontiguousarray(c[..., ::-1].transpose(2, 0, 1))[None].astype(np.float32) / 255
        return float(self.brand.run(None, {"image": x})[0][0])

    def analyse(self, img) -> ProofResult:
        cfg, res = self.cfg, ProofResult()
        boxes = self.detect(img)
        by = {c: [b[1:] for b in boxes if b[0] == c] for c in (HAND, PACKAGE, FACE)}

        f = cfg["face"]
        for s, *box in by[FACE][:FACE_TOP]:
            if s >= f["high"] or (s >= f["low"] and (s >= FACE_SURE or self.yunet_look(img, box) >= f["confirm"])):
                res.face = True
                break

        hd = cfg["hand"]
        for s, *box in by[HAND][:hd["top_boxes"]]:
            if s >= hd["high"] or (s >= hd["low"] and self.hand_look(img, box) >= hd["confirm"]):
                res.hands.append(box)
                res.hand_score = max(res.hand_score, s)

        res.package_score = max((s for s, *_ in by[PACKAGE]), default=0.0)
        packs = [box for s, *box in by[PACKAGE] if s >= cfg["package"]["min_score"]]
        res.package = bool(packs)
        if packs:
            scored = [(self.ours_score(img, b), b) for b in packs]
            res.brand = max(s for s, _ in scored)
            ours = [b for s, b in scored if s >= cfg["brand"]["accept_min"]]
            res.ours = "no" if not ours else "yes" if res.brand >= cfg["brand"]["sure_min"] else "doubt"
            if ours and res.hands:
                res.held = min(gap(h, p) for h in res.hands for p in ours) <= cfg["contact_max_gap"]
        return res
