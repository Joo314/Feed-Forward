"""Train the small "is this OUR box?" check that runs on the package the detector found.

The detector only knows "a package". This classifier looks at that crop and answers Feed Forward
or not. It reuses the first layers of the trained detector (no extra download) plus one linear layer.

Training data (training split only):
  ours     : our box in the synthetic photos (always the last label of the file)
  not ours : real packages from Open Images, random scene crops, and look-alikes made from our own
             cut-outs: recoloured, or with the right colours but the logo and seal painted over
             and another orange/green logo, stripe or name put in their place
The last 600 synthetic photos and the validation photos' packages choose the threshold.
The generated photos in box_test and the test split's packages are never used here.

    python training/train_brand.py <datasets folder> [--epochs 6]
"""
import argparse
import json
import random
import sys
from pathlib import Path

import cv2
import numpy as np
import torch
from torch import nn

from evaluate_test import label_path

SIDE = 224
PACKAGE = 1


def read(path, flags=cv2.IMREAD_COLOR):
    return cv2.imdecode(np.fromfile(str(path), np.uint8), flags)


def crop(img, box, jitter=0.0, rng=random):
    """Square, padded crop around a pixel box, resized to SIDE (the same cut is used in the app)."""
    x0, y0, x1, y1 = box
    side = max(x1 - x0, y1 - y0) * 1.1
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    if jitter:
        cx += rng.uniform(-jitter, jitter) * side
        cy += rng.uniform(-jitter, jitter) * side
        side *= rng.uniform(1 - jitter, 1 + 2 * jitter)
    side = max(8, int(round(side)))
    left, top = int(round(cx - side / 2)), int(round(cy - side / 2))
    h, w = img.shape[:2]
    out = np.full((side, side, 3), 114, np.uint8)
    xa, ya, xb, yb = max(0, left), max(0, top), min(w, left + side), min(h, top + side)
    if xb > xa and yb > ya:
        out[ya - top:yb - top, xa - left:xb - left] = img[ya:yb, xa:xb]
    return cv2.resize(out, (SIDE, SIDE), interpolation=cv2.INTER_AREA if side > SIDE else cv2.INTER_LINEAR)


def packages(img_path):
    lp = label_path(Path(img_path))
    rows = [list(map(float, l.split())) for l in lp.read_text().splitlines() if l.strip()] if lp.exists() else []
    return [r for r in rows if int(r[0]) == PACKAGE]


def pixels(r, img):
    h, w = img.shape[:2]
    return (r[1] - r[3] / 2) * w, (r[2] - r[4] / 2) * h, (r[1] + r[3] / 2) * w, (r[2] + r[4] / 2) * h


def look_alike(rgba, rng):
    """Our box turned into somebody else's: other colours, or our colours without our print."""
    bgr, a = rgba[..., :3].copy(), rgba[..., 3:]
    hsv = cv2.cvtColor(bgr, cv2.COLOR_BGR2HSV)
    if rng.random() < 0.5:
        hsv[..., 0] = (hsv[..., 0].astype(int) + rng.randint(25, 155)) % 180
        bgr = cv2.cvtColor(hsv, cv2.COLOR_HSV2BGR)
    else:
        h, s = hsv[..., 0], hsv[..., 1]
        small = min(1.0, 420 / bgr.shape[1])
        bgr = cv2.resize(bgr, None, fx=small, fy=small, interpolation=cv2.INTER_AREA)
        mask = (((h < 22) & (s > 150)) | ((h > 30) & (h < 60) & (s > 120))).astype(np.uint8)
        # dark green letters on the pale lid
        pale = cv2.morphologyEx(((s < 70) & (hsv[..., 2] > 150)).astype(np.uint8), cv2.MORPH_CLOSE,
                                np.ones((61, 61), np.uint8))
        mask |= pale & (s > 90).astype(np.uint8)
        mask = cv2.resize(mask, bgr.shape[1::-1], interpolation=cv2.INTER_NEAREST)
        bgr = cv2.inpaint(bgr, cv2.dilate(mask, np.ones((7, 7), np.uint8)), 5, cv2.INPAINT_TELEA)
        a = cv2.resize(a, bgr.shape[1::-1], interpolation=cv2.INTER_AREA)[..., None]
        h, w = bgr.shape[:2]
        brandish = [(rng.randint(0, 60), rng.randint(90, 170), rng.randint(215, 255)),     # orange
                    (rng.randint(20, 80), rng.randint(60, 190), rng.randint(0, 90))]       # green
        pick = lambda: rng.choice(brandish) if rng.random() < 0.6 else tuple(rng.randint(0, 255) for _ in range(3))  # noqa: E731
        if rng.random() < 0.5:                                    # somebody else's round or fruit-like logo
            x, y, r = rng.randint(w // 5, 4 * w // 5), rng.randint(h // 8, 3 * h // 4), rng.randint(w // 22, w // 8)
            c = pick()
            cv2.ellipse(bgr, (x, y), (r, int(r * rng.uniform(0.7, 1.1))), rng.randint(0, 180), 0, 360, c, -1, cv2.LINE_AA)
            if rng.random() < 0.6:                                # a leaf on top
                cv2.ellipse(bgr, (x + r // 3, y - r), (max(2, r // 2), max(1, r // 5)), -35, 0, 360, pick(), -1, cv2.LINE_AA)
            if rng.random() < 0.3:
                cv2.circle(bgr, (x, y), r // 2, pick(), -1, cv2.LINE_AA)
        if rng.random() < 0.25:                                   # a stripe around the box
            y = rng.randint(h // 3, 3 * h // 4)
            cv2.line(bgr, (0, y), (w, y + rng.randint(-20, 20)), pick(), rng.randint(5, 18), cv2.LINE_AA)
        for _ in range(rng.randint(0, 2)):                        # somebody else's name
            word = "".join(rng.choice("ABCDEGHKLMNOPRSTUVaeiounrst ") for _ in range(rng.randint(4, 10)))
            cv2.putText(bgr, word, (rng.randint(10, 160), rng.randint(40, max(41, h - 10))),
                        rng.choice([0, 1, 2, 3, 4]), rng.uniform(0.8, 2.0), pick(), rng.randint(2, 5), cv2.LINE_AA)
    return np.dstack([bgr, a.reshape(bgr.shape[:2])])


def paste(rgba, scene, rng):
    from synth import camera, match_scene, warp_box
    h, w = scene.shape[:2]
    box = warp_box(rgba, max(60, int(min(w, h * 1.2) * rng.uniform(0.35, 0.75))), rng)
    bh, bw = box.shape[:2]
    if bh >= h or bw >= w:
        return None
    x, y = rng.randint(0, w - bw), rng.randint(0, h - bh)
    a = box[..., 3:].astype(np.float32) / 255
    region = scene[y:y + bh, x:x + bw]
    out = scene.copy()
    out[y:y + bh, x:x + bw] = (match_scene(box[..., :3], region, rng) * a + region * (1 - a)).astype(np.uint8)
    return crop(camera(out, rng), (x, y, x + bw, y + bh), 0.08, rng)


class Brand(nn.Module):
    """RGB crop in 0..1 -> probability that it is our box."""

    def __init__(self, detector_pt, layers=7):
        super().__init__()
        from ultralytics import YOLO
        self.body = nn.Sequential(*list(YOLO(str(detector_pt)).model.float().model.children())[:layers])
        with torch.no_grad():
            n = self.body(torch.zeros(1, 3, SIDE, SIDE)).shape[1]
        self.head = nn.Sequential(nn.Dropout(0.2), nn.Linear(2 * n, 1))
        for p in self.parameters():
            p.requires_grad_(True)

    def logits(self, x):
        f = self.body(x)
        return self.head(torch.cat([f.mean((2, 3)), f.amax((2, 3))], 1))[:, 0]

    def forward(self, x):
        return self.logits(x).sigmoid()


def tensor(crops):
    x = np.stack(crops)[..., ::-1].transpose(0, 3, 1, 2)
    return torch.from_numpy(np.ascontiguousarray(x)).float() / 255


def build(root, rng):
    train = [p for p in (root / "yolo" / "train.txt").read_text(encoding="utf-8").splitlines() if p.strip()]
    val = [p for p in (root / "yolo" / "val.txt").read_text(encoding="utf-8").splitlines() if p.strip()]
    syn = sorted(p for p in train if "synthetic" in Path(p).parts)
    real = [p for p in train if "open_images" in Path(p).parts]
    cutouts = [read(p, cv2.IMREAD_UNCHANGED) for p in sorted((root / "box_cutouts").glob("*.png"))]
    data = {"train": ([], []), "val": ([], [])}

    def add(split, c, y):
        if c is not None:
            data[split][0].append(c)
            data[split][1].append(y)

    for i, p in enumerate(syn):
        img, rows = read(p), packages(p)
        if rows:
            add("val" if i >= len(syn) - 600 else "train", crop(img, pixels(rows[-1], img), 0.08, rng), 1)
    for split, paths in (("train", real), ("val", [p for p in val if "open_images" in Path(p).parts])):
        for p in paths:
            rows = packages(p)
            if not rows and split == "val":
                continue
            img = read(p)
            for r in rows[:6]:
                add(split, crop(img, pixels(r, img), 0.08, rng), 0)
            if split == "train" and rng.random() < 0.5:           # random piece of the scene
                h, w = img.shape[:2]
                s = rng.uniform(0.2, 0.6) * min(h, w)
                x, y = rng.uniform(0, w - s), rng.uniform(0, h - s)
                add(split, crop(img, (x, y, x + s, y + s)), 0)
    for split, n in (("train", 4500), ("val", 600)):
        scenes = real[:2000] if split == "train" else real[2000:]
        for _ in range(n):
            add(split, paste(look_alike(rng.choice(cutouts), rng), read(rng.choice(scenes)), rng), 0)
    return data


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("root")
    ap.add_argument("--name", default="detector_v1")
    ap.add_argument("--out", default="brand_v2")
    ap.add_argument("--epochs", type=int, default=6)
    ap.add_argument("--seed", type=int, default=2027)
    a = ap.parse_args(argv)
    rng = random.Random(a.seed)
    torch.manual_seed(a.seed)
    root = Path(a.root)
    out = root / "runs" / a.out
    out.mkdir(parents=True, exist_ok=True)
    data = build(root, rng)
    for s, (c, y) in data.items():
        print(s, "ours", sum(y), "not ours", len(y) - sum(y), flush=True)
    look = [c for c, y in zip(*data["train"]) if y == 0][-24:]
    ours = [c for c, y in zip(*data["train"]) if y == 1][:24]
    cv2.imencode(".jpg", np.vstack([np.hstack((ours + look)[i:i + 12]) for i in range(0, 48, 12)]))[1].tofile(
        str(out / "samples.jpg"))

    dev = "cuda" if torch.cuda.is_available() else "cpu"
    model = Brand(root / "runs" / a.name / "weights" / "best.pt").to(dev)
    crops, y = data["train"]
    y = torch.tensor(y, dtype=torch.float32)
    weight = ((len(y) - y.sum()) / y.sum()).to(dev)
    steps = a.epochs * (len(y) // 64)
    opt = torch.optim.AdamW([{"params": model.body.parameters(), "lr": 1e-4},
                             {"params": model.head.parameters(), "lr": 1e-3}], weight_decay=0.01)
    sched = torch.optim.lr_scheduler.OneCycleLR(opt, [1e-4, 1e-3], total_steps=steps)

    def predict(cs):
        model.eval()
        with torch.no_grad():
            return np.concatenate([model(tensor(cs[i:i + 128]).to(dev)).cpu().numpy()
                                   for i in range(0, len(cs), 128)])

    vy = np.array(data["val"][1])
    for e in range(a.epochs):
        model.train()
        order, total = torch.randperm(len(y)).tolist(), 0.0
        for i in range(len(y) // 64):
            idx = order[i * 64:(i + 1) * 64]
            x = tensor([crops[j] for j in idx]).to(dev)
            b = x.shape[0]
            x = (x * (0.6 + 0.8 * torch.rand(b, 1, 1, 1, device=dev))          # exposure
                 * (0.88 + 0.24 * torch.rand(b, 3, 1, 1, device=dev))).clamp(0, 1)  # white balance
            x = torch.rot90(x, random.choice([0, 0, 0, 1, 2, 3]), (2, 3))
            loss = nn.functional.binary_cross_entropy_with_logits(model.logits(x), y[idx].to(dev), pos_weight=weight)
            opt.zero_grad()
            loss.backward()
            nn.utils.clip_grad_norm_(model.parameters(), 5.0)
            opt.step()
            sched.step()
            total += loss.item()
        p = predict(data["val"][0])
        print(f"epoch {e + 1} loss {total / (len(y) // 64):.4f} val: ours accepted {(p[vy == 1] >= 0.5).mean():.4f}"
              f" others accepted {(p[vy == 0] >= 0.5).mean():.4f}", flush=True)

    # The strictest limit that still accepts at least 99.5 % of our own validation boxes.
    t = float(min(0.95, np.floor(np.quantile(p[vy == 1], 0.005) * 100) / 100))
    report = {"threshold": t, "val": {"ours": int((vy == 1).sum()), "others": int((vy == 0).sum()),
                                      "ours_accepted": float((p[vy == 1] >= t).mean()),
                                      "others_accepted": float((p[vy == 0] >= t).mean())}}
    torch.save(model.cpu().state_dict(), out / "brand.pt")
    (out / "brand.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(json.dumps(report, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
