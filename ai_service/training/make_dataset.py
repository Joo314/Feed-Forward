"""Write the YOLO dataset file (data.yaml) and the train / val / test image lists.

train : Open Images "validation" split + WIDER train + our synthetic photos
val   : half of Open Images "test" + half of WIDER val   (real photos only)
test  : the other halves                                  (real photos only, never tuned on)
The halves are fixed by a hash of the file name, so the split never changes between runs.

    python training/make_dataset.py <datasets folder>
"""
import hashlib
import sys
from pathlib import Path

NAMES = ["hand", "package", "face"]


def half(path: Path) -> str:
    return "val" if int(hashlib.sha1(path.stem.encode()).hexdigest(), 16) % 2 == 0 else "test"


def main(root: str) -> int:
    root = Path(root)
    lists = {"train": [], "val": [], "test": []}
    lists["train"] += sorted((root / "open_images" / "images" / "validation").glob("*.jpg"))
    lists["train"] += sorted((root / "wider_face" / "WIDER_train" / "images").rglob("*.jpg"))
    lists["train"] += sorted((root / "synthetic" / "images").glob("*.jpg"))
    for p in sorted((root / "open_images" / "images" / "test").glob("*.jpg")) + \
            sorted((root / "wider_face" / "WIDER_val" / "images").rglob("*.jpg")):
        lists[half(p)].append(p)
    out = root / "yolo"
    out.mkdir(exist_ok=True)
    for name, files in lists.items():
        (out / f"{name}.txt").write_text("\n".join(str(f) for f in files) + "\n", encoding="utf-8")
        print(f"{name}: {len(files)} photos")
    (out / "data.yaml").write_text(
        f"path: {out.as_posix()}\ntrain: train.txt\nval: val.txt\ntest: test.txt\n"
        f"names:\n" + "".join(f"  {i}: {n}\n" for i, n in enumerate(NAMES)), encoding="utf-8")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv[1]))
