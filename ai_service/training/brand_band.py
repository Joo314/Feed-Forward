"""Make the "is it our box?" answer steadier and give doubtful boxes to a person.

1. Score = mean over several cuts of the same box (two margins, plain and mirrored), so a box near
   the limit does not flip between runs.
2. Limits chosen on the brand VALIDATION set (same build and seed as train_brand.py):
     accept_min : strictest value that still lets >= 99.5 % of our validation boxes through
     sure_min   : strictest value with at most --review-share of our validation boxes below it;
                  ours >= sure_min -> accept, accept_min <= score < sure_min -> review by a person.

    python training/brand_band.py <datasets folder> [--review-share 0.03]   -> runs/brand_v2/band.json
"""
import argparse
import json
import random
import sys
from pathlib import Path

import numpy as np
import torch

from train_brand import Brand, build, crop, tensor

MARGINS = (1.0, 1.25)   # crop() already adds 10 %; this widens the box first


def cuts(img, box):
    x0, y0, x1, y1 = box
    cx, cy, w, h = (x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0
    out = []
    for m in MARGINS:
        c = crop(img, (cx - w * m / 2, cy - h * m / 2, cx + w * m / 2, cy + h * m / 2))
        out += [c, c[:, ::-1].copy()]
    return out


def steady(model, img, box) -> float:
    with torch.no_grad():
        return float(model(tensor(cuts(img, box))).mean())


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("root")
    ap.add_argument("--review-share", type=float, default=0.03)
    ap.add_argument("--plain", action="store_true", help="one cut per box (no averaging) -> band_plain.json")
    a = ap.parse_args()
    root = Path(a.root)
    run = root / "runs" / "brand_v2"
    model = Brand(root / "runs" / "detector_v1" / "weights" / "best.pt")
    model.load_state_dict(torch.load(run / "brand.pt", weights_only=True))
    model.eval()
    rng = random.Random(2027)
    crops, y = build(root, rng)["val"]
    y = np.array(y)
    # Validation crops are already cut; the steady score here averages the crop and its mirror.
    with torch.no_grad():
        if a.plain:
            p = np.concatenate([model(tensor(crops[i:i + 128])).numpy() for i in range(0, len(crops), 128)])
        else:
            p = np.concatenate([((model(tensor(crops[i:i + 128])) +
                                  model(tensor([c[:, ::-1].copy() for c in crops[i:i + 128]]))) / 2).numpy()
                                for i in range(0, len(crops), 128)])
    ours, others = p[y == 1], p[y == 0]
    accept_min = float(np.floor(np.quantile(ours, 0.005) * 100) / 100)
    sure_min = float(np.floor(np.quantile(ours, a.review_share) * 1000) / 1000)
    out = {"accept_min": accept_min, "sure_min": max(sure_min, accept_min), "chosen_on": "brand val",
           "val": {"ours": len(ours), "others": len(others),
                   "ours_sure": float((ours >= sure_min).mean()),
                   "ours_review": float(((ours >= accept_min) & (ours < sure_min)).mean()),
                   "others_sure": float((others >= sure_min).mean()),
                   "others_review": float(((others >= accept_min) & (others < sure_min)).mean())}}
    out["score"] = "one cut" if a.plain else "mean of cut and mirror"
    (run / ("band_plain.json" if a.plain else "band.json")).write_text(json.dumps(out, indent=2), encoding="utf-8")
    print(json.dumps(out, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())
