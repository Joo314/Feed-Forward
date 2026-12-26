"""Selects and downloads the COCO val2017 images used to test the photo check.

Labels come from the human-made person keypoints of COCO:
  face    at least one person with a visible nose and a visible eye
  hands   people with a visible wrist, every person is labelled, and no facial point is labelled
  scene   no person in the image
"""
import json
import math
import random
import urllib.request
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

HERE = Path(__file__).resolve().parent / "coco"
NOSE, EYES, EARS, WRISTS = 0, (1, 2), (3, 4), (9, 10)


def main():
    kp = json.loads((HERE / "annotations/person_keypoints_val2017.json").read_text())
    inst = json.loads((HERE / "annotations/instances_val2017.json").read_text())
    images = {i["id"]: i for i in kp["images"]}
    people, has_person = {}, set()
    for a in kp["annotations"]:
        people.setdefault(a["image_id"], []).append(a)
    for a in inst["annotations"]:
        if a["category_id"] == 1:
            has_person.add(a["image_id"])

    def pts(a):
        k = a["keypoints"]
        return [(k[i], k[i + 1], k[i + 2]) for i in range(0, 51, 3)]

    def dist(p, q):
        return math.hypot(p[0] - q[0], p[1] - q[1])

    face, hands = [], []
    for i, anns in people.items():
        longest = max(images[i]["width"], images[i]["height"])
        size = 0.0
        for a in anns:
            p = pts(a)
            if p[NOSE][2] == 2 and any(p[j][2] == 2 for j in EYES):
                est = 0.0
                if all(p[j][2] == 2 for j in EYES):
                    est = 2.9 * dist(p[EYES[0]], p[EYES[1]])
                for j in EARS:
                    if p[j][2] == 2:
                        est = max(est, 1.7 * dist(p[NOSE], p[j]))
                size = max(size, est / longest)
        if size:
            face.append({"id": i, "label": "face", "face_size": round(size, 4)})
            continue
        clean = all(not a["iscrowd"] and a["num_keypoints"] > 0 and
                    not any(pts(a)[j][2] for j in (NOSE, *EYES, *EARS)) for a in anns)
        if clean and any(pts(a)[w][2] == 2 for a in anns for w in WRISTS):
            hands.append({"id": i, "label": "hands"})
    scene = [{"id": i, "label": "scene"} for i in images if i not in has_person]
    rng = random.Random(2027)
    for x in (face, hands, scene):
        x.sort(key=lambda r: r["id"])
        rng.shuffle(x)
    print("available:", len(face), len(hands), len(scene))
    chosen = face[:1200] + hands + scene[:500]
    for r in chosen:
        r["file"] = images[r["id"]]["file_name"]
        r["split"] = "calibration" if rng.random() < 0.4 else "test"
    (HERE / "images").mkdir(exist_ok=True)

    def get(r):
        dst = HERE / "images" / r["file"]
        if not dst.exists():
            for _ in range(4):
                try:
                    data = urllib.request.urlopen("http://images.cocodataset.org/val2017/" + r["file"], timeout=60).read()
                    dst.write_bytes(data)
                    return True
                except OSError:
                    continue
            return False
        return True
    with ThreadPoolExecutor(16) as ex:
        ok = list(ex.map(get, chosen))
    chosen = [r for r, good in zip(chosen, ok) if good]
    (HERE / "selection.json").write_text(json.dumps(chosen))
    print("downloaded:", len(chosen), {k: sum(r["label"] == k for r in chosen) for k in ("face", "hands", "scene")})


if __name__ == "__main__":
    main()
