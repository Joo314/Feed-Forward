"""Run the live photo check on a box test set and report how often it decides right.

The folder holds one sub-folder per group of data_protocol/real_box_test.md:
accept, face, no_hand, other_pack, empty_hand. Results go to <folder>/results.json (never commit the photos).

    python tools/box_test.py datasets/real_box_test --kind real
    python tools/box_test.py datasets/synthetic_box_test --kind synthetic

Only a real set can say anything about accuracy in real use: "ready" is never true for a synthetic one.
"""
import argparse
import json
import math
import sys
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

GROUPS = {"accept": 50, "face": 20, "no_hand": 10, "other_pack": 15, "empty_hand": 5}
IMAGES = {".jpg", ".jpeg", ".png", ".webp"}
MIN_ACCEPTED = 0.90          # proposed bar: at least 90% of the good photos pass ...
MAX_WRONGLY_ACCEPTED = 0     # ... and not one bad photo does


def interval(k: int, n: int) -> tuple[float, float]:
    """95% Wilson interval."""
    if n == 0:
        return 0.0, 1.0
    z, p = 1.96, k / n
    mid, half = p + z * z / (2 * n), z * math.sqrt(p * (1 - p) / n + z * z / (4 * n * n))
    return max(0.0, (mid - half) / (1 + z * z / n)), min(1.0, (mid + half) / (1 + z * z / n))


def summarize(rows: list[dict], kind: str) -> dict:
    groups = {}
    for g in GROUPS:
        own = [r for r in rows if r["group"] == g]
        if own:
            groups[g] = {"photos": len(own), **{d: sum(r["decision"] == d for r in own) for d in ("accept", "retake", "review", "error")}}
    good = [r for r in rows if r["group"] == "accept"]
    bad = [r for r in rows if r["group"] != "accept"]
    passed, wrong = sum(r["decision"] == "accept" for r in good), sum(r["decision"] == "accept" for r in bad)
    complete = all(groups.get(g, {}).get("photos", 0) >= n for g, n in GROUPS.items())
    return {"kind": kind, "groups": groups,
            "goodAccepted": passed, "good": len(good), "goodAccepted95": [round(v, 3) for v in interval(passed, len(good))],
            "badAccepted": wrong, "bad": len(bad), "badAccepted95": [round(v, 3) for v in interval(wrong, len(bad))],
            "complete": complete,
            "ready": kind == "real" and complete and passed >= MIN_ACCEPTED * len(good) and wrong <= MAX_WRONGLY_ACCEPTED}


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("folder", type=Path)
    ap.add_argument("--kind", choices=("real", "synthetic"), required=True)
    a = ap.parse_args(argv)
    from app.photo import PhotoChecker

    photos = [(g, p) for g in GROUPS for p in sorted((a.folder / g).glob("*")) if p.suffix.lower() in IMAGES]
    if not photos:
        print(f"No photos under {a.folder}. Sub-folders: {', '.join(GROUPS)}")
        return 1
    checker = PhotoChecker()

    def check(item):
        group, path = item
        started = time.perf_counter()
        try:
            r = checker.check(path.read_bytes())
        except Exception as ex:            # one unreadable photo is a result, not the end of the run
            r = {"decision": "error", "reasons": [str(ex)]}
        return {"group": group, "photo": path.name, "decision": r["decision"], "reasons": r["reasons"],
                **{k: r.get(k) for k in ("faceScore", "handScore", "packageScore", "brandScore", "modelVersion")},
                "seconds": round(time.perf_counter() - started, 2)}

    with ThreadPoolExecutor(2) as pool:
        rows = list(pool.map(check, photos))
    out = {"summary": summarize(rows, a.kind), "photos": rows}
    (a.folder / "results.json").write_text(json.dumps(out, indent=2), encoding="utf-8")
    print(json.dumps(out["summary"], indent=2))
    for r in rows:
        if (r["decision"] == "accept") != (r["group"] == "accept"):
            print(r["group"], r["photo"], r["decision"], ",".join(r["reasons"]), "brand", r["brandScore"])
    return 0


if __name__ == "__main__":
    sys.exit(main())
