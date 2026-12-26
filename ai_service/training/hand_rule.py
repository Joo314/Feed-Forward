"""Hand decision with a second look, chosen on validation and reported on test.

    hand = any box with  score >= high   or   (score >= low and MediaPipe close-up >= confirm)

Chosen: the most hands found on validation without more false alarms than the single threshold of
thresholds.json. Needs boxes.json (collect_boxes.py) and hand_close_up.json (hand_close_up.py).

    python training/hand_rule.py <datasets folder>      -> runs/detector_v1/hand_rule.json
"""
import json
import os
import sys
from pathlib import Path

from evaluate_test import rate

HAND = 0


def is_hand(looks, low, high, confirm) -> bool:
    """looks: [plain score, mirror score, close-up score, box]; the mirrored photo did not help."""
    return any(p >= high or (p >= low and q >= confirm) for p, _, q, _ in looks)


def main() -> int:
    run = Path(sys.argv[1]) / "runs" / os.environ.get("DETECTOR", "detector_v1")
    data = json.loads((run / "boxes.json").read_text(encoding="utf-8"))
    looks = json.loads((run / "hand_close_up.json").read_text(encoding="utf-8"))
    old = json.loads((run / "thresholds.json").read_text(encoding="utf-8"))["classes"]["hand"]["threshold"]

    def counts(split, rule):
        tp = pos = fp = neg = 0
        for r in data[split]:
            if HAND in r["checked"]:
                hit = is_hand(looks[r["img"]], *rule)
                if any(t[0] == HAND for t in r["truth"]):
                    pos, tp = pos + 1, tp + hit
                else:
                    neg, fp = neg + 1, fp + hit
        return tp, pos, fp, neg

    single = (old, old, 1.0)
    allowed = counts("val", single)[2]
    rules = [(lo, hi, c) for lo in (.01, .015, .02, .03, .05)
             for hi in (.05, .08, .1, .15, .2, .25, .3, .4, .5) if hi >= lo for c in (.3, .5, .7)]
    scored = [(counts("val", r), r) for r in rules]
    rule = max((s for s in scored if s[0][2] <= allowed), key=lambda s: (s[0][0], -s[0][2]))[1]
    out = {"rule": dict(zip(("low", "high", "confirm"), rule)), "chosen_on": "val"}
    for split in ("val", "test"):
        for name, r in (("single_threshold", single), ("second_look", rule)):
            tp, pos, fp, neg = counts(split, r)
            out.setdefault(split, {})[name] = {"found_when_present": rate(tp, pos),
                                               "false_alarm_when_absent": rate(fp, neg)}
    (run / "hand_rule.json").write_text(json.dumps(out, indent=2), encoding="utf-8")
    print(json.dumps(out))
    return 0


if __name__ == "__main__":
    sys.exit(main())
