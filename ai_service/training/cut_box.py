"""Cut the delivery box out of the studio pictures (plain grey background).

Output: one RGBA PNG per view, tightly cropped, used by synth.py to paste the box into
real photos with exact labels.

    python training/cut_box.py "<folder with box pictures>" <out folder>
"""
import sys
from pathlib import Path

import cv2
import numpy as np


def read(path: Path) -> np.ndarray:
    data = np.fromfile(str(path), np.uint8)          # works with Arabic paths
    img = cv2.imdecode(data, cv2.IMREAD_COLOR)
    if img is None:
        raise ValueError(f"cannot read {path}")
    return img


def split_grid(img: np.ndarray) -> list[np.ndarray]:
    """Split a contact sheet on its white gutters; a single picture comes back alone."""
    white = img.min(axis=2) > 240

    def runs(mask_1d):
        out, start = [], None
        for i, v in enumerate(mask_1d):
            if not v and start is None:
                start = i
            elif v and start is not None:
                out.append((start, i)); start = None
        if start is not None:
            out.append((start, len(mask_1d)))
        return [r for r in out if r[1] - r[0] > 100]

    rows = runs(white.mean(axis=1) > 0.97)
    cols = runs(white.mean(axis=0) > 0.97)
    if len(rows) <= 1 and len(cols) <= 1:
        return [img]
    return [img[r0:r1, c0:c1] for r0, r1 in rows for c0, c1 in cols]


def cut(img: np.ndarray) -> np.ndarray | None:
    h, w = img.shape[:2]
    m = int(0.03 * min(h, w))
    mask = np.zeros((h, w), np.uint8)
    rect = (m, m, w - 2 * m, h - 2 * m)
    bgd, fgd = np.zeros((1, 65), np.float64), np.zeros((1, 65), np.float64)
    cv2.grabCut(img, mask, rect, bgd, fgd, 6, cv2.GC_INIT_WITH_RECT)
    fg = np.where((mask == cv2.GC_FGD) | (mask == cv2.GC_PR_FGD), 255, 0).astype(np.uint8)
    # drop the soft floor shadow: background-coloured, low-saturation, darker grey pixels
    border = np.concatenate([img[:m].reshape(-1, 3), img[-m:].reshape(-1, 3)])
    bg = np.median(border, axis=0)
    hsv = cv2.cvtColor(img, cv2.COLOR_BGR2HSV)
    greyish = (hsv[..., 1] < 25) & (np.abs(img.astype(int) - bg).max(axis=2) < 60) & (hsv[..., 2] < bg.mean() + 5)
    fg[greyish] = 0
    fg = cv2.morphologyEx(fg, cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    n, lab, stats, _ = cv2.connectedComponentsWithStats(fg)
    if n < 2:
        return None
    biggest = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    fg = np.where(lab == biggest, 255, 0).astype(np.uint8)
    fg = cv2.morphologyEx(fg, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
    cnts, _ = cv2.findContours(fg, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    fg = np.zeros_like(fg)
    cv2.drawContours(fg, cnts, -1, 255, cv2.FILLED)              # fill holes
    alpha = cv2.GaussianBlur(fg, (3, 3), 0)
    x, y, bw, bh = cv2.boundingRect(fg)
    if bw * bh < 0.05 * h * w:
        return None
    rgba = np.dstack([img, alpha])
    return rgba[y:y + bh, x:x + bw]


def main(src: str, out: str) -> int:
    out_dir = Path(out)
    out_dir.mkdir(parents=True, exist_ok=True)
    n = 0
    for p in sorted(Path(src).glob("*.png")):
        for tile in split_grid(read(p)):
            piece = cut(tile)
            if piece is None:
                print(f"skip a view of {p.name}")
                continue
            n += 1
            ok, buf = cv2.imencode(".png", piece)
            buf.tofile(str(out_dir / f"box_{n:02d}.png"))
    print(f"{n} box cut-outs written to {out_dir}")
    return 0 if n else 1


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(*sys.argv[1:3]))
