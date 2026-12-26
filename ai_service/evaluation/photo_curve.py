"""Risk and coverage on the unseen test photos for several review limits."""
import json

import photo_report as R

rows = R.load("original")
lim = R.Limits()
for r in rows:
    r["s"] = R.score(r)
out = []
for part in ("calibration", "test"):
    f = R.part(rows, part, "face")
    f5 = R.part(rows, part, "face", 0.05, 9)
    h = R.part(rows, part, "hands")
    for t in (0.3, 0.5, 0.7, 0.875):
        def ok(r):
            return (r["s"] < t and r["hands"] > 0 and r["side"] >= lim.min_side
                    and r["sharpness"] >= lim.min_sharpness and r["brightness"] >= lim.min_brightness)
        row = {"part": part, "limit": t, "blocked5": [sum(r["s"] >= t for r in f5), len(f5)],
               "leak": [sum(map(ok, f)), len(f)], "hands_flagged": [sum(r["s"] >= t for r in h), len(h)],
               "hands_accepted": [sum(map(ok, h)), len(h)]}
        out.append(row)
        print(row)
(R.HERE / "photo_curve.json").write_text(json.dumps(out, indent=2))
