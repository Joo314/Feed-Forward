"""Trains the decision model on the CALIBRATION photos only and prints its weights."""
import json
import math
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
from app.photo import Candidate  # noqa: E402


def noses():
    kp = json.loads((HERE / "coco/annotations/person_keypoints_val2017.json").read_text())
    size = {i["id"]: max(i["width"], i["height"]) for i in kp["images"]}
    out = {}
    for a in kp["annotations"]:
        k = a["keypoints"]
        if k[2] == 2 and (k[5] == 2 or k[8] == 2):
            n = size[a["image_id"]]
            out.setdefault(a["image_id"], []).append((k[0] / n, k[1] / n))
    return out


def dataset(rows, split):
    nose, xs, ys, ws = noses(), [], [], []
    for r in rows:
        if r["split"] != split:
            continue
        for c in r["candidates"]:
            cand = Candidate(**c)
            if r["label"] == "face":
                # a place on a labelled face is positive; other places may be unlabelled faces, so skip them
                if not any(math.hypot(cand.x - x, cand.y - y) < 0.6 * cand.size for x, y in nose[r["id"]]):
                    continue
                y = 1
            else:
                y = 0
            xs.append(cand.features)
            ys.append(y)
    return np.array(xs), np.array(ys, float)


def fit(x, y, l2=1.0):
    """Logistic regression with an L2 penalty, by Newton's method on scaled features."""
    mean, std = x.mean(0), x.std(0) + 1e-9
    a = np.hstack([np.ones((len(x), 1)), (x - mean) / std])
    w = np.zeros(a.shape[1])
    weight = np.where(y == 1, len(y) / (2 * y.sum()), len(y) / (2 * (len(y) - y.sum())))
    penalty = np.diag([0] + [l2] * x.shape[1])
    for _ in range(50):
        p = 1 / (1 + np.exp(-a @ w))
        g = a.T @ (weight * (p - y)) + penalty @ w
        h = (a * (weight * p * (1 - p))[:, None]).T @ a + penalty
        step = np.linalg.solve(h, g)
        w -= step
        if abs(step).max() < 1e-9:
            break
    coef = w[1:] / std
    return np.concatenate([[w[0] - (coef * mean).sum()], coef])


if __name__ == "__main__":
    rows = json.loads((HERE / "coco/evidence_original.json").read_text())
    x, y = dataset(rows, "calibration")
    w = fit(x, y)
    print("candidates:", len(y), "faces:", int(y.sum()))
    print("WEIGHTS =", tuple(round(float(v), 4) for v in w))
