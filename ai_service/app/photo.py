"""Handover photo check: no face may be visible, and a hand must hold a Feed Forward box.

Trained models (proof_models.py): one detector finds hands, packages and faces; weak finds get a
second look on a close-up; a brand model says whether the package is ours; the hand must touch it.
Face check of version 1 (kept as extra evidence): two face detectors search the whole photo in
several sizes and rotations, every place they mark is examined again on a close-up, and a small
trained model joins the evidence into one face probability.
"""
import math
import os
import threading
from dataclasses import dataclass
from pathlib import Path

os.environ.setdefault("GLOG_minloglevel", "2")

import cv2  # noqa: E402
import mediapipe as mp  # noqa: E402
import numpy as np  # noqa: E402
from mediapipe.tasks import python as mp_tasks  # noqa: E402
from mediapipe.tasks.python import vision  # noqa: E402

from .proof_models import HAND_LEVELS, ProofModels  # noqa: E402

PHOTO_MODEL_VERSION = "proof-2.0.0"  # detector_v1 + brand_v2 + YuNet 2023mar + BlazeFace + MediaPipe Hands + pHash
MODELS = Path(__file__).resolve().parent / "models"
ROTATIONS = (None, cv2.ROTATE_90_CLOCKWISE, cv2.ROTATE_180, cv2.ROTATE_90_COUNTERCLOCKWISE)
JPEG, PNG = bytes([0xFF, 0xD8, 0xFF]), bytes([0x89]) + b"PNG" + bytes([13, 10, 26, 10])
MAX_PIXELS = 60_000_000
LOOK, SMALL, LARGE = 320, 640, 1280
FLOOR = 0.10           # lowest score the detectors report
MAX_CANDIDATES = 8
# Largest Hamming distance between two hashes that counts as the same photo.
# None until it is chosen on validation data (plan, phase 5); until then nothing is flagged.
DUPLICATE_MAX_DISTANCE: int | None = None
HASH_PATTERN = r"^[0-9a-f]{16}$"
# Logistic regression over Candidate.features, trained by evaluation/photo_train.py.
WEIGHTS = (-2.9087, 1.4288, 1.394, 1.5372, 0.3353, 0.6119, 3.7666, 3.0512)


class PhotoError(ValueError):
    pass


@dataclass(frozen=True)
class Limits:
    reject: float = 0.875  # a face for sure: ask for a new photo
    review: float = 0.70   # maybe a face: an administrator looks first
    min_side: int = 240
    min_sharpness: float = 15.0
    min_brightness: float = 18.0


@dataclass(frozen=True)
class Candidate:
    """One place that looks like a face (x, y, size are shares of the longest side)."""
    first: float        # best detector score on the whole photo
    yunet: float        # YuNet on the close-up
    blaze: float        # BlazeFace on the close-up
    x: float
    y: float
    size: float
    rotated: bool

    @property
    def features(self) -> tuple[float, ...]:
        return (self.first, self.yunet, self.blaze, math.log(max(self.size, 0.004)),
                float(self.rotated), self.yunet * self.blaze, self.first * self.yunet)

    @property
    def probability(self) -> float:
        z = WEIGHTS[0] + sum(w * f for w, f in zip(WEIGHTS[1:], self.features))
        return 1 / (1 + math.exp(-max(-30.0, min(30.0, z))))


@dataclass(frozen=True)
class Evidence:
    candidates: tuple[Candidate, ...]
    hands: int
    sharpness: float
    brightness: float
    hand_score: float = 0.0

    @property
    def face_score(self) -> float:
        return max((c.probability for c in self.candidates), default=0.0)


def dimensions(data: bytes) -> tuple[int, int]:
    """Width and height from the file header, before any pixel is decoded."""
    if data[:8] == PNG:
        return int.from_bytes(data[16:20], "big"), int.from_bytes(data[20:24], "big")
    i = 2
    while i + 9 < len(data):
        if data[i] != 0xFF:
            break
        marker = data[i + 1]
        if marker == 0xFF:
            i += 1
        elif marker == 0x01 or 0xD0 <= marker <= 0xD8:
            i += 2
        elif 0xC0 <= marker <= 0xCF and marker not in (0xC4, 0xC8, 0xCC):
            return int.from_bytes(data[i + 7:i + 9], "big"), int.from_bytes(data[i + 5:i + 7], "big")
        else:
            i += 2 + max(2, int.from_bytes(data[i + 2:i + 4], "big"))
    return 0, 0


def decode(data: bytes):
    """JPEG or PNG bytes to an upright BGR image (EXIF rotation is applied)."""
    if not (data[:3] == JPEG or data[:8] == PNG):
        raise PhotoError("The photo must be a JPEG or PNG image")
    width, height = dimensions(data)
    if not 0 < width * height <= MAX_PIXELS:
        raise PhotoError("The photo cannot be read or has too many pixels")
    try:
        img = cv2.imdecode(np.frombuffer(data, np.uint8), cv2.IMREAD_COLOR)
    except cv2.error as err:
        raise PhotoError("The photo cannot be read") from err
    if img is None or img.size == 0:
        raise PhotoError("The photo cannot be read")
    return img


def square(img, side: int):
    """Photo scaled and padded to side x side, so the models always see one shape."""
    scale = side / max(img.shape[:2])
    how = cv2.INTER_AREA if scale < 1 else cv2.INTER_LINEAR
    small = cv2.resize(img, (max(1, round(img.shape[1] * scale)), max(1, round(img.shape[0] * scale))),
                       interpolation=how)
    out = np.zeros((side, side, 3), np.uint8)
    out[:small.shape[0], :small.shape[1]] = small
    return out


def unrotate(x, y, n, r):
    """Point of a rotated n x n view, back in the view that was not rotated."""
    if r == cv2.ROTATE_90_CLOCKWISE:
        return y, n - x
    if r == cv2.ROTATE_180:
        return n - x, n - y
    if r == cv2.ROTATE_90_COUNTERCLOCKWISE:
        return n - y, x
    return x, y


def close_up(img, x, y, side, r):
    """Square cut around a point, padded with black, turned like the view it came from."""
    side = max(16, int(round(side)))
    x0, y0 = int(round(x - side / 2)), int(round(y - side / 2))
    h, w = img.shape[:2]
    out = np.zeros((side, side, 3), np.uint8)
    xa, ya, xb, yb = max(0, x0), max(0, y0), min(w, x0 + side), min(h, y0 + side)
    if xb > xa and yb > ya:
        out[ya - y0:yb - y0, xa - x0:xb - x0] = img[ya:yb, xa:xb]
    out = cv2.resize(out, (LOOK, LOOK), interpolation=cv2.INTER_AREA if side > LOOK else cv2.INTER_LINEAR)
    return out if r is None else cv2.rotate(out, r)


class PhotoChecker:
    def __init__(self, limits: Limits = Limits()):
        # Models are loaded from memory because OpenCV cannot open paths with Arabic letters on Windows.
        self.limits = limits
        self._lock = threading.Lock()  # the detectors keep state between calls
        onnx = np.frombuffer((MODELS / "face_detection_yunet_2023mar.onnx").read_bytes(), np.uint8)
        self._yunet = {side: cv2.FaceDetectorYN.create("onnx", onnx, np.empty(0, np.uint8),
                                                       (side, side), FLOOR, 0.3, 500)
                       for side in (LOOK, SMALL, LARGE)}
        base = lambda f: mp_tasks.BaseOptions(model_asset_buffer=(MODELS / f).read_bytes())  # noqa: E731
        self._blaze = vision.FaceDetector.create_from_options(vision.FaceDetectorOptions(
            base_options=base("blaze_face_short_range.tflite"), min_detection_confidence=FLOOR))
        self._hands = {lv: vision.HandLandmarker.create_from_options(vision.HandLandmarkerOptions(
            base_options=base("hand_landmarker.task"), num_hands=2,
            min_hand_detection_confidence=lv, min_hand_presence_confidence=lv)) for lv in HAND_LEVELS}
        self.proof = ProofModels(MODELS, self._yunet[LOOK], self._hands,
                                 lambda img, x, y, side: close_up(img, x, y, side, None), self._mp)

    def close(self):
        self._blaze.close()
        for net in self._hands.values():
            net.close()

    @staticmethod
    def _mp(img):
        return mp.Image(image_format=mp.ImageFormat.SRGB,
                        data=np.ascontiguousarray(cv2.cvtColor(img, cv2.COLOR_BGR2RGB)))

    def _yunet_boxes(self, img):
        """(score, center x, center y, size) of every face-like place."""
        faces = self._yunet[img.shape[0]].detect(img)[1]
        return [] if faces is None else [
            (float(f[14]), float(f[0] + f[2] / 2), float(f[1] + f[3] / 2), float(max(f[2], f[3])))
            for f in faces]

    def _blaze_boxes(self, img):
        out = []
        for d in self._blaze.detect(self._mp(img)).detections:
            b = d.bounding_box
            out.append((float(d.categories[0].score), b.origin_x + b.width / 2,
                        b.origin_y + b.height / 2, float(max(b.width, b.height))))
        return out

    def candidates(self, img) -> tuple[Candidate, ...]:
        longest, found, small = max(img.shape[:2]), [], square(img, SMALL)
        views = [(square(img, LARGE), None, self._yunet_boxes)]
        for r in ROTATIONS:
            view = small if r is None else cv2.rotate(small, r)
            views += [(view, r, self._yunet_boxes), (view, r, self._blaze_boxes)]
        for view, r, detect in views:
            n = view.shape[0]
            for score, x, y, size in detect(view):
                x, y = unrotate(x, y, n, r)
                found.append((score, x / n, y / n, size / n, r))
        found.sort(key=lambda f: -f[0])
        kept = []
        for f in found:
            if not any(g[4] == f[4] and max(abs(g[1] - f[1]), abs(g[2] - f[2])) < g[3] / 3 for g in kept):
                kept.append(f)
            if len(kept) == MAX_CANDIDATES:
                break
        out = []
        for score, x, y, size, r in kept:
            crop, best = close_up(img, x * longest, y * longest, 2.2 * size * longest, r), []
            for detect in (self._yunet_boxes, self._blaze_boxes):
                near = [b[0] for b in detect(crop)
                        if max(abs(b[1] - LOOK / 2), abs(b[2] - LOOK / 2)) < LOOK / 4]
                best.append(max(near, default=0.0))
            out.append(Candidate(score, best[0], best[1], x, y, size, r is not None))
        return tuple(out)

    def evidence(self, img):
        with self._lock:
            found = self.candidates(img)
            proof = self.proof.analyse(img)
        size = SMALL / max(img.shape[:2])
        medium = cv2.resize(img, None, fx=size, fy=size, interpolation=cv2.INTER_AREA) if size < 1 else img
        gray = cv2.cvtColor(medium, cv2.COLOR_BGR2GRAY)
        return Evidence(found, len(proof.hands), float(cv2.Laplacian(gray, cv2.CV_64F).var()),
                        float(gray.mean()), proof.hand_score), proof

    def quality_ok(self, sharpness: float, brightness: float, side: int) -> bool:
        lim = self.limits
        return side >= lim.min_side and sharpness >= lim.min_sharpness and brightness >= lim.min_brightness

    def decide(self, score: float, hands: int, quality_ok: bool,
               duplicate: bool | None = None, package: bool | None = None, sure_face: bool = False,
               ours: str | None = None, held: bool | None = None) -> tuple[str, list[str]]:
        """Decision of Section 5.14 and Table 4.4, with every problem found as a reason.

        score is the version-1 face probability; sure_face is the trained detector's face rule.
        ours is "yes", "doubt" (a person checks the box) or "no"; held is False when no hand touches it.
        A check that is None did not run and never blocks.
        Priority: a possible copy goes to a person; a sure face or a poor photo asks for a
        retake; a possible face in a good photo goes to a person; any other problem asks for a
        retake; otherwise the photo is accepted. The third doubtful attempt is sent to review
        by the API, which counts the attempts (Table 4.4, T3).
        """
        lim, reasons = self.limits, []
        if sure_face or score >= lim.reject:
            reasons.append("FACE")
        elif score >= lim.review:
            reasons.append("POSSIBLE_FACE")
        if not quality_ok:
            reasons.append("LOW_QUALITY")
        if duplicate:
            reasons.append("DUPLICATE")
        if hands == 0:
            reasons.append("NO_HAND")
        if package is False:
            reasons.append("NO_PACKAGE")
        elif package and ours == "no":
            reasons.append("NOT_OURS")
        if held is False:
            reasons.append("NOT_HELD")
        if ours == "doubt":
            reasons.append("DOUBTFUL_BRAND")
        if "DUPLICATE" in reasons:
            return "review", reasons
        if "FACE" in reasons or "LOW_QUALITY" in reasons:
            return "retake", reasons  # a clear new photo settles a doubtful one
        if "POSSIBLE_FACE" in reasons:
            return "review", reasons
        if set(reasons) - {"DOUBTFUL_BRAND"}:
            return "retake", reasons
        if reasons:
            return "review", reasons  # the photo looks right, but a person checks the box
        return "accept", reasons

    def check(self, data: bytes, prior_hashes: list[str] = ()) -> dict:
        img = decode(data)
        ev, proof = self.evidence(img)
        phash = perceptual_hash(img)
        nearest = min((hamming(phash, h) for h in prior_hashes), default=None)
        duplicate = None if DUPLICATE_MAX_DISTANCE is None or nearest is None else nearest <= DUPLICATE_MAX_DISTANCE
        quality = self.quality_ok(ev.sharpness, ev.brightness, min(img.shape[:2]))
        decision, reasons = self.decide(ev.face_score, ev.hands, quality, duplicate, proof.package,
                                        proof.face, proof.ours if proof.package else None, proof.held)
        return {"decision": decision, "reasons": reasons,
                "faceScore": round(ev.face_score, 4),
                "facePlaces": face_places(ev.candidates, self.limits.reject),
                "handsCount": ev.hands, "handScore": round(ev.hand_score, 4),
                "packageScore": round(proof.package_score, 4), "brandScore": None if proof.brand is None
                else round(proof.brand, 4),
                "perceptualHash": phash, "nearestHashDistance": nearest,
                "checks": {"quality": True, "face": True, "hand": True,
                           "package": True, "duplicate": duplicate is not None},
                "modelVersion": PHOTO_MODEL_VERSION}


def face_places(candidates, limit: float) -> int:
    """Number of distinct places with a sure face (one face seen in several views counts once)."""
    places = []
    for c in sorted((c for c in candidates if c.probability >= limit), key=lambda c: -c.probability):
        if not any(abs(c.x - p.x) < max(c.size, p.size) / 2 and abs(c.y - p.y) < max(c.size, p.size) / 2
                   for p in places):
            places.append(c)
    return len(places)


def perceptual_hash(img) -> str:
    """64-bit DCT perceptual hash (pHash) as 16 hex characters."""
    return cv2.img_hash.pHash(img).tobytes().hex()


def hamming(a: str, b: str) -> int:
    return (int(a, 16) ^ int(b, 16)).bit_count()
