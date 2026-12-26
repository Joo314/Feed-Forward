"""Checks the handover-photo dataset (data_protocol/) and prepares it for training.

Run from ai_service:
  python -m tools.dataset_check validate  DATA_DIR            # manifest, files, YOLO labels, targets
  python -m tools.dataset_check split     DATA_DIR            # writes DATA_DIR/splits.csv (by session)
  python -m tools.dataset_check agreement A.csv B.csv         # Cohen's kappa between two labelers
  python -m tools.dataset_check strip-gps IN_DIR OUT_DIR      # copies photos without GPS data

DATA_DIR holds manifest.csv, the photos, and labels/<photo name>.txt in YOLO format.
"""
import argparse
import csv
import random
import re
import sys
from collections import Counter, defaultdict
from dataclasses import dataclass, field
from pathlib import Path

COLUMNS = ["file", "session", "participants", "device", "photographer", "lighting", "place",
           "packaging", "gloves", "intended_face", "intended_set", "notes"]
ALLOWED = {
    "lighting": {"day", "night", "indoor"},
    "place": {"indoor", "outdoor"},
    "packaging": {"plastic_box", "foil", "paper_bag", "plastic_bag", "pizza_box", "cup", "plate", "none", "other"},
    "gloves": {"yes", "no"},
    "intended_face": {"none", "frontal", "profile", "partial", "background", "hard"},
    "intended_set": {"train", "test"},
}
PATTERNS = {
    "file": re.compile(r"^(S\d{3})_(P\d{2})_(\d{4})\.(jpg|jpeg|png)$", re.I),
    "session": re.compile(r"^S\d{3}$"),
    "device": re.compile(r"^D\d+$"),
    "photographer": re.compile(r"^T\d+$"),
    "participant": re.compile(r"^P\d{2}$"),
}
CLASSES = {0: "hand", 1: "package", 2: "face"}
# capture_plan.md
TEST_TARGETS = {"none": 150, "frontal": 40, "profile": 30, "partial": 30, "background": 25, "hard": 25}
TRAIN_TARGET, VAL_TARGET = 600, 100
YES_NO = {"yes", "no"}
AGREEMENT_FIELDS = ["face_present", "face_recognizable", "hand_present", "package_present"]


@dataclass
class Report:
    errors: list[str] = field(default_factory=list)
    warnings: list[str] = field(default_factory=list)
    info: list[str] = field(default_factory=list)

    @property
    def ok(self) -> bool:
        return not self.errors


def read_manifest(path: Path) -> list[dict]:
    with path.open(encoding="utf-8-sig", newline="") as f:
        reader = csv.DictReader(f)
        missing = [c for c in COLUMNS if c not in (reader.fieldnames or [])]
        if missing:
            raise ValueError(f"manifest is missing columns: {', '.join(missing)}")
        return [{k: (v or "").strip() for k, v in row.items()} for row in reader]


def check_rows(rows: list[dict], data_dir: Path | None = None) -> Report:
    rep, seen, sets = Report(), set(), defaultdict(set)
    for i, r in enumerate(rows, start=2):  # line 1 is the header
        where = f"line {i} ({r.get('file', '')})"
        m = PATTERNS["file"].match(r["file"])
        if not m:
            rep.errors.append(f"{where}: file name must look like S012_P03_0007.jpg")
        elif m.group(1) != r["session"]:
            rep.errors.append(f"{where}: file name session {m.group(1)} differs from column {r['session']}")
        if r["file"].lower() in seen:
            rep.errors.append(f"{where}: duplicate file name")
        seen.add(r["file"].lower())
        for col in ("session", "device", "photographer"):
            if not PATTERNS[col].match(r[col]):
                rep.errors.append(f"{where}: {col} '{r[col]}' has the wrong format")
        people = [p for p in r["participants"].split(";") if p]
        if not people or not all(PATTERNS["participant"].match(p) for p in people):
            rep.errors.append(f"{where}: participants must be codes like P03;P07, never names")
        elif m and m.group(2) not in people:
            rep.errors.append(f"{where}: participant {m.group(2)} of the file name is not in participants")
        for col, allowed in ALLOWED.items():
            if r[col] not in allowed:
                rep.errors.append(f"{where}: {col} '{r[col]}' is not one of {sorted(allowed)}")
        sets[r["session"]].add(r["intended_set"])
        if data_dir is not None and not (data_dir / r["file"]).is_file():
            rep.errors.append(f"{where}: photo file not found")
    for s, v in sorted(sets.items()):
        if len(v) > 1:
            rep.errors.append(f"session {s} has photos in both train and test; a session must stay in one set")
    return rep


def check_targets(rows: list[dict], rep: Report) -> None:
    test = [r for r in rows if r["intended_set"] == "test"]
    train = [r for r in rows if r["intended_set"] == "train"]
    have = Counter(r["intended_face"] for r in test)
    for kind, want in TEST_TARGETS.items():
        line = f"test {kind}: {have.get(kind, 0)} of {want}"
        (rep.info if have.get(kind, 0) >= want else rep.warnings).append(line)
    clean = Counter(r["lighting"] for r in test if r["intended_face"] == "none")
    for light in ("day", "night", "indoor"):
        if clean.get(light, 0) < 50:
            rep.warnings.append(f"test without face, {light}: {clean.get(light, 0)} of 50")
    (rep.info if len(train) >= TRAIN_TARGET else rep.warnings).append(f"train photos: {len(train)} of {TRAIN_TARGET}")
    for col, want in (("device", 3), ("participants", 10)):
        values = {p for r in rows for p in r[col].split(";") if p}
        (rep.info if len(values) >= want else rep.warnings).append(f"distinct {col}: {len(values)} (need {want})")
    test_people = {p for r in test for p in r["participants"].split(";") if p}
    train_people = {p for r in train for p in r["participants"].split(";") if p}
    only_test = test_people - train_people
    (rep.info if len(only_test) >= 3 else rep.warnings).append(
        f"people seen only in test: {len(only_test)} (need 3)")


def check_label_file(path: Path) -> list[str]:
    problems = []
    for n, line in enumerate(path.read_text(encoding="utf-8").splitlines(), start=1):
        if not line.strip():
            continue
        parts = line.split()
        try:
            cls, cx, cy, w, h = int(parts[0]), *map(float, parts[1:])
            if len(parts) != 5:
                raise ValueError
        except (ValueError, IndexError):
            problems.append(f"{path.name}:{n}: expected 'class cx cy w h'")
            continue
        if cls not in CLASSES:
            problems.append(f"{path.name}:{n}: class {cls} is not 0 hand, 1 package or 2 face")
        if not (0 < w <= 1 and 0 < h <= 1 and 0 <= cx <= 1 and 0 <= cy <= 1):
            problems.append(f"{path.name}:{n}: values must be between 0 and 1, and w, h above 0")
        elif cx - w / 2 < -1e-6 or cx + w / 2 > 1 + 1e-6 or cy - h / 2 < -1e-6 or cy + h / 2 > 1 + 1e-6:
            problems.append(f"{path.name}:{n}: box goes outside the photo")
    return problems


def check_labels(rows: list[dict], labels_dir: Path, rep: Report) -> None:
    counts = Counter()
    for r in rows:
        p = labels_dir / (Path(r["file"]).stem + ".txt")
        if not p.is_file():
            rep.errors.append(f"{r['file']}: label file missing (an empty file means nothing to label)")
            continue
        rep.errors.extend(check_label_file(p))
        for line in p.read_text(encoding="utf-8").split("\n"):
            if line.strip():
                counts[CLASSES.get(int(line.split()[0]), "?")] += 1
    rep.info.append("boxes: " + ", ".join(f"{k} {v}" for k, v in sorted(counts.items())))


def split(rows: list[dict], seed: int = 2027, val_target: int = VAL_TARGET) -> dict[str, str]:
    """train / val / test by whole sessions; val is about val_target photos of the train sessions."""
    by_session = defaultdict(list)
    for r in rows:
        by_session[r["session"]].append(r)
    train_sessions = sorted(s for s, rs in by_session.items() if rs[0]["intended_set"] == "train")
    random.Random(seed).shuffle(train_sessions)
    val, count = set(), 0
    for s in train_sessions:
        if count >= val_target:
            break
        val.add(s)
        count += len(by_session[s])
    out = {}
    for s, rs in by_session.items():
        name = "test" if rs[0]["intended_set"] == "test" else ("val" if s in val else "train")
        for r in rs:
            out[r["file"]] = name
    return out


def cohen_kappa(a: list[str], b: list[str]) -> float:
    if len(a) != len(b) or not a:
        raise ValueError("both lists need the same, non-zero length")
    n, cats = len(a), sorted(set(a) | set(b))
    po = sum(x == y for x, y in zip(a, b)) / n
    pe = sum((a.count(c) / n) * (b.count(c) / n) for c in cats)
    if pe == 1:
        return 1.0 if po == 1 else 0.0
    return (po - pe) / (1 - pe)


def agreement(path_a: Path, path_b: Path) -> tuple[dict[str, float], list[tuple[str, str]], int]:
    def load(p):
        with p.open(encoding="utf-8-sig", newline="") as f:
            rows = {r["file"]: r for r in csv.DictReader(f)}
        for r in rows.values():
            for k in AGREEMENT_FIELDS:
                if r.get(k, "").strip() not in YES_NO:
                    raise ValueError(f"{p.name}: {r['file']} {k} must be yes or no")
        return rows
    a, b = load(path_a), load(path_b)
    files = sorted(set(a) & set(b))
    if not files:
        raise ValueError("the two files share no photos")
    kappas, diffs = {}, []
    for k in AGREEMENT_FIELDS:
        xs, ys = [a[f][k].strip() for f in files], [b[f][k].strip() for f in files]
        kappas[k] = cohen_kappa(xs, ys)
        diffs += [(f, k) for f, x, y in zip(files, xs, ys) if x != y]
    return kappas, diffs, len(files)


def strip_gps(src: Path, dst: Path) -> bool:
    """Copies one photo without its GPS block; returns True when GPS data was removed."""
    from PIL import Image
    with Image.open(src) as img:
        exif = img.getexif()
        had = 0x8825 in exif
        if had:
            del exif[0x8825]
        dst.parent.mkdir(parents=True, exist_ok=True)
        if img.format == "JPEG":
            img.save(dst, "JPEG", exif=exif.tobytes(), quality="keep")
        else:
            img.save(dst, img.format, exif=exif.tobytes())
    return had


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    for name in ("validate", "split"):
        p = sub.add_parser(name)
        p.add_argument("data_dir", type=Path)
    p = sub.add_parser("agreement")
    p.add_argument("a", type=Path)
    p.add_argument("b", type=Path)
    p = sub.add_parser("strip-gps")
    p.add_argument("src", type=Path)
    p.add_argument("dst", type=Path)
    args = ap.parse_args(argv)

    if args.cmd in ("validate", "split"):
        rows = read_manifest(args.data_dir / "manifest.csv")
        rep = check_rows(rows, args.data_dir)
        if args.cmd == "validate":
            check_targets(rows, rep)
            if (args.data_dir / "labels").is_dir():
                check_labels(rows, args.data_dir / "labels", rep)
            else:
                rep.warnings.append("no labels/ folder yet")
            for kind, lines in (("ERROR", rep.errors), ("WARN", rep.warnings), ("OK", rep.info)):
                for line in lines:
                    print(f"{kind:5s} {line}")
            print(f"{len(rows)} photos, {len(rep.errors)} errors, {len(rep.warnings)} warnings")
            return 0 if rep.ok else 1
        if not rep.ok:
            print("\n".join(rep.errors))
            return 1
        parts = split(rows)
        with (args.data_dir / "splits.csv").open("w", encoding="utf-8", newline="") as f:
            w = csv.writer(f)
            w.writerow(["file", "split"])
            w.writerows(sorted(parts.items()))
        print(dict(Counter(parts.values())))
        return 0
    if args.cmd == "agreement":
        kappas, diffs, n = agreement(args.a, args.b)
        print(f"{n} photos labelled by both")
        for k, v in kappas.items():
            print(f"{k:18s} kappa {v:.3f}")
        for f, k in diffs:
            print(f"DISAGREE {f} {k}")
        return 0 if kappas["face_present"] >= 0.8 else 1
    removed = 0
    files = sorted(p for p in args.src.iterdir() if p.suffix.lower() in (".jpg", ".jpeg", ".png"))
    for p in files:
        removed += strip_gps(p, args.dst / p.name)
    print(f"{len(files)} photos copied, GPS removed from {removed}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
