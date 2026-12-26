"""The whole photo decision in one run: face rule + hand rule + package + brand + contact.

    accept = no face, and a package that is ours with a hand touching it
    review = a person looks first: possible face (current service face score >= Limits.review), or a
             box whose steady brand score is between accept_min and sure_min (brand_band.py)

  box_test : generated delivery photos, every group has a known right answer
  test     : all real test photos; none shows our box, so every accept is a mistake

    python training/system_eval.py <datasets folder> [--exclude a14]   -> runs/detector_v1/system_eval.json
"""
import argparse
import json
import os
import sys
from pathlib import Path

import torch

from box_test_eval import group
from evaluate_test import rate
from face_second_look import SURE, SecondLook, is_face
from hand_rule import is_hand
from brand_band import steady
from train_brand import crop, tensor
from train_brand import Brand, read

REVIEW_FACE = 0.70   # app/photo.py Limits.review (that module needs MediaPipe, absent in this environment)

CONTACT = 0.10   # largest gap between hand box and package box, as a share of the package's longer side


def one_cut(model, img, box) -> float:
    with torch.no_grad():
        return float(model(tensor([crop(img, box)]))[0])


def gap(a, b) -> float:
    return max(0, max(a[0], b[0]) - min(a[2], b[2]), max(a[1], b[1]) - min(a[3], b[3])) / max(
        b[2] - b[0], b[3] - b[1], 1)


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("root")
    ap.add_argument("--exclude", default="a14")
    ap.add_argument("--steady", action="store_true",
                    help="brand score = mean of 4 cuts (band.json); rejected: it turned away a real box (a25)")
    a = ap.parse_args()
    root = Path(a.root)
    run = root / "runs" / os.environ.get("DETECTOR", "detector_v1")
    load = lambda p: json.loads(p.read_text(encoding="utf-8"))  # noqa: E731
    data, hand_looks = load(run / "boxes.json"), load(run / "hand_close_up.json")
    face_rule = tuple(load(run / "face_rule.json")["rule"].values())
    hand_rule = tuple(load(run / "hand_rule.json")["rule"].values())
    package_min = load(run / "thresholds.json")["classes"]["package"]["threshold"]
    band = load(root / "runs" / "brand_v2" / ("band.json" if a.steady else "band_plain.json"))
    service = {}
    for k in range(3):   # the current service's own face check: same for every detector
        service.update(load(root / "runs" / "detector_v1" / f"service_face_{k}.json"))
    review_face = REVIEW_FACE
    brand, look = Brand(root / "runs" / "detector_v1" / "weights" / "best.pt"), SecondLook()  # brand_v2 was built on v1
    brand.load_state_dict(torch.load(root / "runs" / "brand_v2" / "brand.pt", weights_only=True))
    brand.eval()

    def decide(r):
        img = None
        boxes = {c: sorted((b[1:] for b in r["plain"] if b[0] == c), reverse=True) for c in (0, 1, 2)}
        packs = [b[1:] for b in boxes[1] if b[0] >= package_min]
        ours, doubt = [], False
        if packs:
            img = read(r["img"])
            scores = [(one_cut(brand, img, b) if not a.steady else steady(brand, img, b), b) for b in packs]
            ours = [b for s, b in scores if s >= band["accept_min"]]
            doubt = bool(ours) and max(s for s, _ in scores) < band["sure_min"]
        if r["img"] in hand_looks:
            hands = [h[3] for h in hand_looks[r["img"]] if is_hand([h], *hand_rule)]
        else:                                    # hands not human-checked here: plain score only
            hands = [b[1:] for b in boxes[0] if b[0] >= hand_rule[1]]
        faces = [b for b in boxes[2][:4] if b[0] >= face_rule[0]]
        if faces and img is None:
            img = read(r["img"])
        face = is_face([[b[0], 1.0 if b[0] >= SURE else look(img, b[1:])] for b in faces], *face_rule)
        why = [n for n, bad in (("FACE", face), ("NO_HAND", not hands), ("NO_PACKAGE", not packs),
                                ("NOT_OURS", packs and not ours),
                                ("NOT_HELD", hands and ours and
                                 min(gap(h, p) for h in hands for p in ours) > CONTACT)) if bad]
        if why:
            return "retake", why
        maybe = max(service.get(r["img"], []) or [0.0]) >= review_face
        if maybe or doubt:
            return "review", ["POSSIBLE_FACE"] * maybe + ["DOUBTFUL_BRAND"] * doubt
        return "accept", []

    out, skip = {"box_test": {}, "photos": []}, set(a.exclude.split(","))
    right = total = 0
    for r in data["box_test"]:
        stem = Path(r["img"]).stem
        if stem in skip:
            continue
        g, (decision, why) = group(stem), decide(r)
        ok = (decision == "accept") == (g == "accept")
        s = out["box_test"].setdefault(g, {"accept": 0, "review": 0, "retake": 0})
        s[decision] += 1
        right, total = right + ok, total + 1
        out["photos"].append({"photo": stem, "group": g, "decision": decision, "reasons": why, "correct": ok})
    out["box_test_correct"] = rate(right, total)
    accepted, wrong, n_why, hard, hard_acc, reviewed = 0, [], {}, 0, 0, 0
    for r in data["test"]:
        decision, why = decide(r)
        for w in why:
            n_why[w] = n_why.get(w, 0) + 1
        # hard case: a hand and a package are both found, so only the brand check can say no
        hard_case = not ({"NO_HAND", "NO_PACKAGE"} & set(why))
        hard += hard_case
        hard_acc += hard_case and decision == "accept"
        reviewed += decision == "review"
        if decision == "accept":
            accepted += 1
            wrong.append(r["img"])
    out["real_photos_wrongly_accepted"] = rate(accepted, len(data["test"]))
    out["real_photos_with_hand_and_package_accepted"] = rate(hard_acc, hard)
    out["real_photos_sent_to_review"] = rate(reviewed, len(data["test"]))
    out["real_photos_reasons"], out["real_photos_accepted_list"] = n_why, wrong
    (run / ("system_eval_steady.json" if a.steady else "system_eval.json")).write_text(json.dumps(out, indent=2), encoding="utf-8")
    for p in out["photos"]:
        if not p["correct"] or p["decision"] == "review":
            print(p)
    print(json.dumps({k: v for k, v in out.items() if k != "photos"}, indent=1))
    return 0


if __name__ == "__main__":
    sys.exit(main())
