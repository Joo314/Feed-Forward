"""Round 2 training photos from Open Images, aimed at the hand errors seen on validation/test:

  holding : a human hand box touching an everyday object (cup, phone, food, bottle, box ...),
            hand at least --min-hand of the photo's area: hands holding things near the camera
  hard    : photos where a person CHECKED that no hand is there, but there is skin or something
            hand-like (ear, arm, leg, foot, face, doll, toy, sculpture, glove): the false alarms

Photos already in our dataset are skipped. Everything goes to the TRAIN list only
(images/round2, labels/round2); validation and test stay exactly as they were, so v1 and v2 are
compared on the same photos. Classes not checked by a person in a photo are listed in
unverified_round2.csv for pseudo_label_round2.py.

    python training/openimages_round2.py <open_images folder> [--holding 3000] [--hard 2500] [--dry-run]
"""
import argparse
import csv
import random
import sys
from collections import defaultdict
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

from openimages_subset import CLASSES, FACE, HAND, PACKAGE, SPLITS, URL, fetch  # noqa: F401

HELD = {"/m/014j1m", "/m/09qck", "/m/0bt_c3", "/m/04dr76w", "/m/04kkgm", "/m/025dyy", "/m/0dv5r",
        "/m/02p5f1q", "/m/020lf", "/m/021mn", "/m/0jy4k", "/m/0271t", "/m/0frqm", "/m/01_bhs",
        "/m/02wbm", "/m/0dt3t", "/m/0cdn1", "/m/080hkjn", "/m/0cxn2", "/m/04ctx", "/m/06c7f7",
        "/m/050k8", "/m/01tcjp", "/m/02jvh9", "/m/02w3r3", "/m/0hnyx", "/m/0k1tl", "/m/05gqfk",
        "/m/050gv4", "/m/0qjjc", "/m/0l515", "/m/01ww8y", "/m/0cmx8", "/m/0bh9flk", "/m/02jnhm",
        "/m/012xff", "/m/09tvcd"}
LOOKALIKE = {"/m/0dzf4", "/m/02p0tk3", "/m/039xj_", "/m/031n1", "/m/03q69", "/m/04hgtk", "/m/035r7c",
             "/m/0283dt1", "/m/0k0pj", "/m/0dzct", "/m/0167gd", "/m/0138tl", "/m/06msq", "/m/0174n1",
             "/m/0kmg4"}
HAND_MID = "/m/0k65p"


def touch(a, b, pad=0.01):
    return a[0] <= b[1] + pad and b[0] <= a[1] + pad and a[2] <= b[3] + pad and b[2] <= a[3] + pad


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("root")
    ap.add_argument("--holding", type=int, default=3000)
    ap.add_argument("--hard", type=int, default=2500)
    ap.add_argument("--min-hand", type=float, default=0.01)
    ap.add_argument("--workers", type=int, default=16)
    ap.add_argument("--splits", default="validation,test,train")
    ap.add_argument("--dry-run", action="store_true")
    a = ap.parse_args(argv)
    root, meta = Path(a.root), Path(a.root) / "meta"
    have = {p.stem for p in (root / "images").rglob("*.jpg")}

    ours, group, hands, held, look = defaultdict(list), set(), defaultdict(list), defaultdict(list), set()
    splits, wanted = a.splits.split(","), set(CLASSES) | HELD | LOOKALIKE
    for split in splits:
        with (meta / f"{split}-annotations-bbox.csv").open(encoding="utf-8") as f:
            head = next(csv.reader(f))
            col = {n: head.index(n) for n in ("ImageID", "LabelName", "XMin", "XMax", "YMin", "YMax", "IsGroupOf")}
            for row in csv.reader(f):
                mid = row[col["LabelName"]]
                if mid not in wanted or row[col["ImageID"]] in have:
                    continue
                key = (split, row[col["ImageID"]])
                x0, x1, y0, y1 = (float(row[col[k]]) for k in ("XMin", "XMax", "YMin", "YMax"))
                if mid in CLASSES:
                    if row[col["IsGroupOf"]] == "1":
                        group.add(key)
                        continue
                    ours[key].append((CLASSES[mid], (x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0))
                    if mid == HAND_MID:
                        hands[key].append((x0, x1, y0, y1))
                if mid in HELD:
                    held[key].append((x0, x1, y0, y1))
                if mid in LOOKALIKE:
                    look.add(key)
    verified, no_hand = defaultdict(set), set()
    for split in splits:
        with (meta / f"{split}-annotations-human-imagelabels-boxable.csv").open(encoding="utf-8") as f:
            for image, _, mid, conf in csv.reader(f):
                if mid in CLASSES:
                    key = (split, image)
                    verified[key].add(CLASSES[mid])
                    if mid == HAND_MID and conf == "0":
                        no_hand.add(key)

    holding = sorted(k for k, hs in hands.items() if k not in group and HAND in verified[k] and any(
        (h[1] - h[0]) * (h[3] - h[2]) >= a.min_hand and any(touch(h, o) for o in held[k]) for h in hs))
    hard = sorted(k for k in look if k in no_hand and k not in group and k not in hands)
    rng = random.Random(2028)
    rng.shuffle(holding)
    rng.shuffle(hard)
    chosen = [("holding", k) for k in holding[:a.holding]] + [("hard", k) for k in hard[:a.hard]]
    print(f"candidates: holding {len(holding)}, hard {len(hard)}; chosen {len(chosen)}")
    if a.dry_run:
        return 0

    out = root / "round2"
    with ThreadPoolExecutor(a.workers) as pool:
        ok = list(pool.map(lambda c: fetch(c[1], out), chosen))
    missing, kinds = [], []
    for (kind, key), good in zip(chosen, ok):
        if not good:
            continue
        split, image = key
        lab = out / "labels" / split / f"{image}.txt"
        lab.parent.mkdir(parents=True, exist_ok=True)
        lab.write_text("".join(f"{c} {x:.6f} {y:.6f} {w:.6f} {h:.6f}\n" for c, x, y, w, h in ours[key]),
                       encoding="utf-8")
        kinds.append((split, image, kind))
        gaps = sorted({HAND, PACKAGE, FACE} - verified[key] - {c for c, *_ in ours[key]})
        if gaps:
            missing.append((split, image, " ".join(map(str, gaps))))
    with (root / "unverified_round2.csv").open("w", encoding="utf-8", newline="") as f:
        w = csv.writer(f)
        w.writerow(["split", "image", "classes_to_pseudo_label"])
        w.writerows(missing)
    with (root / "round2_kinds.csv").open("w", encoding="utf-8", newline="") as f:
        w = csv.writer(f)
        w.writerow(["split", "image", "kind"])
        w.writerows(kinds)
    print(f"downloaded {sum(ok)} of {len(chosen)}; {len(missing)} photos need pseudo labels")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
