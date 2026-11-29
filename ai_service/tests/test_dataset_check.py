import csv
from collections import Counter

import pytest
from PIL import Image

from tools import dataset_check as dc


def row(file="S001_P01_0001.jpg", **kw):
    base = dict(file=file, session=file[:4], participants=file[5:8], device="D1", photographer="T1",
                lighting="day", place="outdoor", packaging="paper_bag", gloves="no",
                intended_face="none", intended_set="train", notes="")
    return {**base, **kw}


def write_manifest(path, rows):
    with path.open("w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=dc.COLUMNS)
        w.writeheader()
        w.writerows(rows)


def test_template_is_valid():
    rows = dc.read_manifest(dc.Path(__file__).resolve().parents[1] / "data_protocol" / "manifest_template.csv")
    assert dc.check_rows(rows).ok


@pytest.mark.parametrize("bad, message", [
    (dict(file="ahmed.jpg"), "file name must look like"),
    (dict(session="S002"), "differs from column"),
    (dict(participants="Ahmed"), "never names"),
    (dict(participants="P02"), "is not in participants"),
    (dict(lighting="sunset"), "lighting"),
    (dict(intended_set="maybe"), "intended_set"),
    (dict(device="phone"), "device"),
])
def test_bad_rows(bad, message):
    rep = dc.check_rows([row(**bad)])
    assert any(message in e for e in rep.errors), rep.errors


def test_duplicate_and_mixed_session():
    rep = dc.check_rows([row(), row(), row("S001_P01_0002.jpg", intended_set="test")])
    assert any("duplicate" in e for e in rep.errors)
    assert any("both train and test" in e for e in rep.errors)


def test_missing_photo_file(tmp_path):
    rep = dc.check_rows([row()], tmp_path)
    assert any("not found" in e for e in rep.errors)


def test_split_keeps_sessions_together():
    rows = []
    for s in range(1, 41):
        for i in range(1, 21):
            rows.append(row(f"S{s:03d}_P{s % 12 + 1:02d}_{i:04d}.jpg", intended_set="test" if s > 30 else "train"))
    parts = dc.split(rows)
    by_session = {}
    for f, name in parts.items():
        by_session.setdefault(f[:4], set()).add(name)
    assert all(len(v) == 1 for v in by_session.values())
    c = Counter(parts.values())
    assert c["test"] == 200 and c["val"] >= 100 and c["train"] + c["val"] == 600
    assert parts == dc.split(rows)  # same seed, same split


def test_targets_report_shortfalls():
    rep = dc.Report()
    dc.check_targets([row(intended_set="test", intended_face="frontal")], rep)
    assert any("test none: 0 of 150" in w for w in rep.warnings)
    assert any("people seen only in test" in w for w in rep.warnings)


def test_label_files(tmp_path):
    good = tmp_path / "a.txt"
    good.write_text("0 0.5 0.5 0.2 0.2\n1 0.1 0.1 0.2 0.2\n\n", encoding="utf-8")
    assert dc.check_label_file(good) == []
    bad = tmp_path / "b.txt"
    bad.write_text("3 0.5 0.5 0.2 0.2\n0 0.95 0.5 0.2 0.2\n0 0.5 0.5 0 0.2\nhello\n", encoding="utf-8")
    problems = dc.check_label_file(bad)
    assert len(problems) == 4


def test_kappa():
    assert dc.cohen_kappa(["yes", "no"] * 10, ["yes", "no"] * 10) == 1
    assert dc.cohen_kappa(["yes"] * 10, ["yes"] * 10) == 1
    # textbook example: 70% observed, 50% chance agreement -> 0.4
    a = ["yes"] * 25 + ["yes"] * 25 + ["no"] * 50
    b = ["yes"] * 25 + ["no"] * 25 + ["no"] * 20 + ["yes"] * 5 + ["no"] * 25
    # observed 70/100, chance 0.5*0.3 + 0.5*0.7 = 0.5 -> (0.7 - 0.5) / (1 - 0.5) = 0.4
    assert round(dc.cohen_kappa(a, b), 4) == 0.4


def test_agreement_files(tmp_path):
    fields = ["file", *dc.AGREEMENT_FIELDS]
    for name, flip in (("a.csv", False), ("b.csv", True)):
        with (tmp_path / name).open("w", encoding="utf-8", newline="") as f:
            w = csv.writer(f)
            w.writerow(fields)
            for i in range(10):
                face = "yes" if i < 5 else "no"
                if flip and i == 0:
                    face = "no"
                w.writerow([f"S001_P01_{i:04d}.jpg", face, face, "yes", "yes"])
    kappas, diffs, n = dc.agreement(tmp_path / "a.csv", tmp_path / "b.csv")
    assert n == 10 and ("S001_P01_0000.jpg", "face_present") in diffs
    assert 0 < kappas["face_present"] < 1


def test_strip_gps(tmp_path):
    img = Image.new("RGB", (64, 48), (120, 80, 40))
    exif = Image.Exif()
    exif[0x0112] = 6                       # orientation stays
    exif[0x8825] = {1: "N", 2: (30.0, 2.0, 40.0)}  # GPS block goes
    img.save(tmp_path / "S001_P01_0001.jpg", exif=exif.tobytes())
    assert dc.strip_gps(tmp_path / "S001_P01_0001.jpg", tmp_path / "out" / "x.jpg")
    with Image.open(tmp_path / "out" / "x.jpg") as out:
        e = out.getexif()
        assert 0x8825 not in e and e.get(0x0112) == 6


def test_command_line(tmp_path, capsys):
    rows = [row(f"S001_P01_{i:04d}.jpg") for i in range(1, 4)]
    write_manifest(tmp_path / "manifest.csv", rows)
    for r in rows:
        Image.new("RGB", (8, 8)).save(tmp_path / r["file"])
    assert dc.main(["validate", str(tmp_path)]) == 0
    assert dc.main(["split", str(tmp_path)]) == 0
    assert (tmp_path / "splits.csv").read_text(encoding="utf-8").startswith("file,split")
