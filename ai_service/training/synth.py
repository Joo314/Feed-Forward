"""Make labelled handover photos without a camera: paste our box into real photos.

For each output photo:
1. take a real photo (training split only) and one of its hand boxes;
2. cut the exact hand shape with SAM 2 (box prompt);
3. paste a box view next to/over the hand, matched to the scene's light, blur and noise,
   with a soft shadow; in most photos the hand is drawn back on top, so the fingers hold
   the box in front, as in a real handover;
4. recompute every label: the new package box comes from the visible pixels, labels that
   the box now hides are dropped;
5. add phone-camera effects (noise, JPEG, motion blur, exposure).
Some photos get the box with no hand at all (the "no hand" case must be learned too).

Only training-split photos are used as bases, so no real test photo is ever touched.

    python training/synth.py <datasets folder> <count> [--seed 2027]
"""
import argparse
import random
import sys
from pathlib import Path

import cv2
import numpy as np

HAND, PACKAGE, FACE = 0, 1, 2
LONG_SIDE = 1280
SAM_WEIGHTS = "sam2.1_s.pt"


def read(path: Path, flags=cv2.IMREAD_COLOR):
    return cv2.imdecode(np.fromfile(str(path), np.uint8), flags)


def write(path: Path, img, quality: int):
    path.parent.mkdir(parents=True, exist_ok=True)
    cv2.imencode(".jpg", img, [cv2.IMWRITE_JPEG_QUALITY, quality])[1].tofile(str(path))


def labels(path: Path):
    if not path.exists():
        return []
    rows = []
    for line in path.read_text(encoding="utf-8").splitlines():
        p = line.split()
        if len(p) == 5:
            rows.append((int(p[0]), *map(float, p[1:])))
    return rows


def to_pixels(row, w, h):
    c, x, y, bw, bh = row
    return c, (x - bw / 2) * w, (y - bh / 2) * h, (x + bw / 2) * w, (y + bh / 2) * h


def bases(root: Path):
    """Training-split photos and their label files."""
    out = []
    oi = root / "open_images"
    for img in (oi / "images" / "validation").glob("*.jpg"):
        out.append((img, oi / "labels" / "validation" / f"{img.stem}.txt"))
    wider = root / "wider_face" / "WIDER_train"
    for img in (wider / "images").rglob("*.jpg"):
        out.append((img, wider / "labels" / img.relative_to(wider / "images").with_suffix(".txt")))
    return out


def warp_box(rgba, width, rng):
    """Scale to width, small rotation and perspective, no mirroring (the logo has text)."""
    s = width / rgba.shape[1]
    rgba = cv2.resize(rgba, None, fx=s, fy=s, interpolation=cv2.INTER_AREA if s < 1 else cv2.INTER_LINEAR)
    h, w = rgba.shape[:2]
    j = 0.08
    src = np.float32([[0, 0], [w, 0], [w, h], [0, h]])
    dst = src + np.float32([[rng.uniform(-j, j) * w, rng.uniform(-j, j) * h] for _ in range(4)])
    ang = np.deg2rad(rng.uniform(-22, 22))
    rot = np.array([[np.cos(ang), -np.sin(ang)], [np.sin(ang), np.cos(ang)]], np.float32)
    dst = (dst - dst.mean(0)) @ rot.T
    dst -= dst.min(0)
    size = tuple(int(v) + 2 for v in dst.max(0))
    m = cv2.getPerspectiveTransform(src, dst.astype(np.float32))
    return cv2.warpPerspective(rgba, m, size, flags=cv2.INTER_LINEAR, borderValue=(0, 0, 0, 0))


def match_scene(box_rgb, region, rng):
    """Bring the studio box to the scene: brightness, colour cast and sharpness."""
    box = box_rgb.astype(np.float32)
    scene_mean = region.reshape(-1, 3).mean(0) + 1
    gain = np.clip(scene_mean.mean() / (box.reshape(-1, 3).mean() + 1), 0.45, 1.25)
    cast = np.clip(scene_mean / scene_mean.mean(), 0.85, 1.15)
    box = box * gain * (0.7 + 0.3 * cast)
    sharp_scene = cv2.Laplacian(cv2.cvtColor(region, cv2.COLOR_BGR2GRAY), cv2.CV_64F).var()
    if sharp_scene < 150:
        k = rng.choice([3, 5, 7])
        box = cv2.GaussianBlur(box, (k, k), 0)
    return np.clip(box, 0, 255)


def camera(img, rng):
    if rng.random() < 0.25:                                   # hand shake
        k = rng.choice([5, 7, 9])
        kernel = np.zeros((k, k), np.float32)
        kernel[k // 2] = 1 / k
        rot = cv2.getRotationMatrix2D((k / 2 - 0.5, k / 2 - 0.5), rng.uniform(0, 180), 1)
        img = cv2.filter2D(img, -1, cv2.warpAffine(kernel, rot, (k, k)))
    gamma = rng.uniform(0.7, 1.4)                             # exposure
    img = (255 * (img / 255.0) ** gamma).astype(np.float32)
    img += np.random.default_rng(rng.randrange(2**31)).normal(0, rng.uniform(1, 6), img.shape)  # sensor noise
    return np.clip(img, 0, 255).astype(np.uint8)


class Synth:
    def __init__(self, root: Path, seed: int):
        from ultralytics import SAM
        weights = root / "weights"
        weights.mkdir(exist_ok=True)
        self.sam = SAM(str(weights / SAM_WEIGHTS))
        self.rng = random.Random(seed)
        self.boxes = [read(p, cv2.IMREAD_UNCHANGED) for p in sorted((root / "box_cutouts").glob("*.png"))]
        self.bases = bases(root)
        self.with_hand = [b for b in self.bases if any(r[0] == HAND and r[3] * r[4] > 0.004 for r in labels(b[1]))]

    def hand_mask(self, img, box):
        r = self.sam(img, bboxes=[list(map(float, box))], verbose=False)[0]
        if r.masks is None or len(r.masks.data) == 0:
            return None
        m = r.masks.data[0].cpu().numpy().astype(np.uint8)
        m = cv2.resize(m, (img.shape[1], img.shape[0]), interpolation=cv2.INTER_NEAREST)
        x0, y0, x1, y1 = map(int, box)
        inside = m[y0:y1, x0:x1].sum() / max(1, (x1 - x0) * (y1 - y0))
        return m if 0.2 < inside < 0.92 and m.sum() <= 1.3 * (x1 - x0) * (y1 - y0) else None

    def make(self):
        rng = self.rng
        no_hand = rng.random() < 0.15
        img_path, lab_path = rng.choice(self.bases if no_hand else self.with_hand)
        img = read(img_path)
        s = LONG_SIDE / max(img.shape[:2])
        if s < 1:
            img = cv2.resize(img, None, fx=s, fy=s, interpolation=cv2.INTER_AREA)
        H, W = img.shape[:2]
        rows = [to_pixels(r, W, H) for r in labels(lab_path)]
        hand_mask, hand_box = None, None
        if not no_hand:
            hands = [r for r in rows if r[0] == HAND and (r[3] - r[1]) * (r[4] - r[2]) > 0.004 * W * H]
            hand_box = rng.choice(hands)[1:]
            hand_mask = self.hand_mask(img, hand_box)
            if hand_mask is None:
                return None
        ref = (hand_box[2] - hand_box[0]) if hand_box else rng.uniform(0.15, 0.45) * W
        box = warp_box(rng.choice(self.boxes), max(40, ref * rng.uniform(1.3, 2.8)), rng)
        bh, bw = box.shape[:2]
        if bw >= W or bh >= H:
            return None
        for _ in range(25):                                     # place: overlap the hand 15-60 %
            if hand_box:
                cx = rng.uniform(hand_box[0], hand_box[2])
                cy = rng.uniform(hand_box[1] - 0.3 * bh, hand_box[3])
            else:
                cx, cy = rng.uniform(bw / 2, W - bw / 2), rng.uniform(bh / 2, H - bh / 2)
            x0, y0 = int(np.clip(cx - bw / 2, 0, W - bw)), int(np.clip(cy - bh / 2, 0, H - bh))
            alpha = box[..., 3].astype(np.float32) / 255
            if hand_mask is None:
                break
            hm = hand_mask[y0:y0 + bh, x0:x0 + bw]
            overlap = (hm * (alpha > 0.5)).sum() / max(1, hand_mask.sum())
            if 0.15 <= overlap <= 0.6:
                break
        else:
            return None
        region = img[y0:y0 + bh, x0:x0 + bw]
        rgb = match_scene(box[..., :3], region, rng)
        # soft shadow under the box
        sh = cv2.GaussianBlur(alpha, (0, 0), max(2, bw / 25)) * rng.uniform(0.2, 0.45)
        dy = int(bh * 0.06)
        shadow = np.zeros((H, W), np.float32)
        shadow[min(H, y0 + dy):min(H, y0 + dy + bh), x0:x0 + bw] = sh[:max(0, min(bh, H - y0 - dy))]
        out = img.astype(np.float32) * (1 - shadow[..., None])
        a = alpha[..., None]
        out[y0:y0 + bh, x0:x0 + bw] = rgb * a + out[y0:y0 + bh, x0:x0 + bw] * (1 - a)
        visible = np.zeros((H, W), np.float32)
        visible[y0:y0 + bh, x0:x0 + bw] = alpha
        hand_front = hand_mask is not None and rng.random() < 0.85
        if hand_front:                                           # fingers in front of the box
            m = cv2.GaussianBlur(hand_mask.astype(np.float32), (3, 3), 0)[..., None]
            out = img.astype(np.float32) * m + out * (1 - m)
            visible *= 1 - hand_mask
        elif hand_mask is not None:                              # box in front: is the hand still seen?
            seen = (hand_mask * (visible < 0.5)).sum() / max(1, hand_mask.sum())
            if seen < 0.4:
                rows = [r for r in rows if not (r[0] == HAND and tuple(r[1:]) == tuple(hand_box))]
        ys, xs = np.nonzero(visible > 0.5)
        if len(xs) < 0.3 * (alpha > 0.5).sum():                # box mostly hidden: useless sample
            return None
        new = []
        for c, a0, b0, a1, b1 in rows:                           # drop labels the box hides
            ix0, iy0, ix1, iy1 = int(max(0, a0)), int(max(0, b0)), int(min(W, a1)), int(min(H, b1))
            area = max(1, (ix1 - ix0) * (iy1 - iy0))
            hidden = (visible[iy0:iy1, ix0:ix1] > 0.5).sum() / area
            if hidden < (0.5 if c == FACE else 0.7):
                new.append((c, a0, b0, a1, b1))
        new.append((PACKAGE, xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
        out = camera(np.clip(out, 0, 255).astype(np.uint8), rng)
        text = "".join(f"{c} {(a0 + a1) / 2 / W:.6f} {(b0 + b1) / 2 / H:.6f} {(a1 - a0) / W:.6f} {(b1 - b0) / H:.6f}\n"
                       for c, a0, b0, a1, b1 in new)
        return out, text, rng.randint(60, 95)


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("root")
    ap.add_argument("count", type=int)
    ap.add_argument("--seed", type=int, default=2027)
    a = ap.parse_args(argv)
    root = Path(a.root)
    s = Synth(root, a.seed)
    print(f"{len(s.bases)} base photos, {len(s.with_hand)} with a usable hand", flush=True)
    out = root / "synthetic"
    done = tries = 0
    while done < a.count and tries < a.count * 6:
        tries += 1
        made = s.make()
        if made is None:
            continue
        img, text, q = made
        name = f"syn_{done:05d}"
        write(out / "images" / f"{name}.jpg", img, q)
        (out / "labels").mkdir(parents=True, exist_ok=True)
        (out / "labels" / f"{name}.txt").write_text(text, encoding="utf-8")
        done += 1
        if done % 500 == 0:
            print(done, flush=True)
    print(f"{done} synthetic photos from {tries} tries")
    return 0 if done else 1


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
