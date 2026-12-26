"""API tests. Run from ai_service:  python -m pytest"""
import copy
import json
from pathlib import Path

import cv2
import numpy as np
import pytest
from fastapi.testclient import TestClient

CONTRACT = Path(__file__).resolve().parents[1] / "contract"
KEY = "test-key-for-automated-tests"
H = {"X-API-Key": KEY}
REQ = json.loads((CONTRACT / "recommendations_request.json").read_text(encoding="utf-8"))
RES = json.loads((CONTRACT / "recommendations_response.json").read_text(encoding="utf-8"))


@pytest.fixture(scope="module")
def client():
    with pytest.MonkeyPatch.context() as mp:
        mp.setenv("FEEDFORWARD_API_KEY", KEY)
        from app.main import app
        with TestClient(app) as c:
            yield c


def send(client, **changes):
    body = copy.deepcopy(REQ)
    body.update(changes)
    return client.post("/recommendations", json=body, headers=H)


def jpeg(img):
    return cv2.imencode(".jpg", img)[1].tobytes()


def verify(client, data, name="a.jpg", prior=None):
    form = None if prior is None else {"priorHashes": prior}
    return client.post("/proof/verify", files={"photo": (name, data)}, data=form, headers=H)


def test_example_matches_contract(client):
    r = send(client)
    assert r.status_code == 200
    assert r.json() == RES
    assert isinstance(r.json()["offers"][0]["total"], float)


def test_recommendations_use_the_delivery_fee(client):
    restaurants = [dict(r, deliveryFee=25.0) for r in REQ["restaurants"]]
    offers = send(client, restaurants=restaurants).json()["offers"]
    assert offers and all(o["deliveryShare"] == 25.0 for o in offers)


@pytest.mark.parametrize("headers", [{}, {"X-API-Key": "wrong"}, {"X-API-Key": ""}])
def test_key_is_required(client, headers):
    assert client.post("/recommendations", json=REQ, headers=headers).status_code == 401
    assert client.post("/proof/verify", files={"photo": b"x"}, headers=headers).status_code == 401


def test_service_does_not_start_without_key(monkeypatch):
    monkeypatch.delenv("FEEDFORWARD_API_KEY", raising=False)
    from app.main import app
    with pytest.raises(RuntimeError), TestClient(app):
        pass


@pytest.mark.parametrize("changes", [
    {"budget": 0}, {"budget": -1}, {"budget": "abc"}, {"budget": 1.005}, {"mealsCount": 0},
    {"mealsCount": 101}, {"mealsCount": 2.5}, {"requestedAt": "2027-03-01T20:00:00"},
    {"areaLongitude": None}, {"areaLatitude": 91}, {"unknownField": 1}, {"requestId": ""},
    {"fees": {"deliveryPercent": 10, "platformPercent": 1, "gatewayPercent": 100, "gatewayFixed": 2}},
    {"settings": {"savingsRange": 0}}, {"settings": {"topK": 0}},
    {"meals": [REQ["meals"][0], REQ["meals"][0]]},
    {"restaurants": [REQ["restaurants"][0], REQ["restaurants"][0]]},
    {"restaurants": [{"restaurantId": 1}]},
])
def test_invalid_requests(client, changes):
    assert send(client, **changes).status_code == 422


def test_malformed_json(client):
    assert client.post("/recommendations", content=b"{oops", headers=H).status_code == 422


def test_no_area(client):
    r = send(client, areaLatitude=None, areaLongitude=None, restaurants=[
        {"restaurantId": x["restaurantId"]} for x in REQ["restaurants"]]).json()
    assert r["offers"][0]["distanceKm"] is None
    # Without an area the 22.77 EGP saving of B outweighs the urgency of A.
    assert [o["restaurantId"] for o in r["offers"]] == [2, 1]


def test_defaults_equal_example_settings(client):
    body = {k: v for k, v in REQ.items() if k != "settings"}
    assert client.post("/recommendations", json=body, headers=H).json() == RES


def test_bad_and_unknown_meals_are_skipped(client):
    good = REQ["meals"]
    bad = [dict(good[0], mealId=90, quantity=0), dict(good[0], mealId=91, price=-5),
           dict(good[0], mealId=92, pickupUntil=good[0]["pickupFrom"]),
           dict(good[0], mealId=93, restaurantId=999)]
    r = send(client, meals=good + bad).json()
    assert r["skippedMealIds"] == [90, 91, 92, 93]
    assert r["offers"] == RES["offers"]


def test_fallback_and_minimum_budget(client):
    r = send(client, mealsCount=15).json()
    assert r["isFallback"] and all(o["isPartial"] for o in r["offers"])
    r = send(client, budget=5).json()
    assert r["offers"] == [] and r["minimumBudget"] > 5
    r = send(client, meals=[]).json()
    assert r["offers"] == [] and r["minimumBudget"] is None


def test_too_large_bodies(client):
    assert client.post("/recommendations", content=b" " * (8 * 1024 * 1024 + 1),
                       headers=H).status_code == 413
    assert verify(client, b"\xff\xd8\xff" + b"0" * (11 * 1024 * 1024)).status_code == 413


@pytest.mark.parametrize("data", [b"", b"hello", b"GIF89a" + b"0" * 99, b"\xff\xd8\xff" + b"0" * 500,
                                  b"\x89PNG\r\n\x1a\n" + b"0" * 500, b"<svg></svg>"])
def test_files_that_are_not_photos(client, data):
    assert verify(client, data).status_code == 422


def test_huge_dimensions_are_refused(client):
    big = np.zeros((9000, 9000), np.uint8)
    for ext in (".png", ".jpg"):
        assert verify(client, cv2.imencode(ext, big)[1].tobytes()).status_code == 422


def test_exif_rotation_is_applied():
    from app.photo import decode
    raw = cv2.imencode(".jpg", np.full((40, 80, 3), 127, np.uint8))[1].tobytes()
    # APP1 segment with one tag: orientation 6 (rotate 90 degrees)
    exif = b"Exif" + bytes([0, 0]) + b"MM" + bytes([0, 42, 0, 0, 0, 8, 0, 1, 1, 18, 0, 3, 0, 0, 0, 1,
                                                    0, 6, 0, 0, 0, 0, 0, 0])
    tagged = raw[:2] + bytes([0xFF, 0xE1]) + (len(exif) + 2).to_bytes(2, "big") + exif + raw[2:]
    assert decode(tagged).shape[:2] == (80, 40)


def test_dark_and_small_photos(client):
    r = verify(client, jpeg(np.zeros((600, 600, 3), np.uint8))).json()
    assert r["decision"] == "retake" and "LOW_QUALITY" in r["reasons"]
    r = verify(client, jpeg(np.random.default_rng(1).integers(0, 255, (100, 100, 3), np.uint8))).json()
    assert r["decision"] == "retake" and "LOW_QUALITY" in r["reasons"]


def test_photo_without_hand_is_never_accepted(client):
    img = np.random.default_rng(2).integers(0, 255, (600, 800, 3), np.uint8)
    assert verify(client, jpeg(img)).json()["decision"] != "accept"


def test_decision_table():
    from app.photo import Limits, PhotoChecker
    lim = Limits()
    c = PhotoChecker.__new__(PhotoChecker)
    c.limits = lim
    ok = dict(score=0.0, hands=1, quality_ok=True, duplicate=False, package=True)
    d = lambda **k: c.decide(**{**ok, **k})  # noqa: E731
    assert d() == ("accept", [])
    assert d(score=lim.reject) == ("retake", ["FACE"])
    assert d(score=lim.review) == ("review", ["POSSIBLE_FACE"])
    assert d(score=lim.review - 0.001) == ("accept", [])
    assert d(hands=0) == ("retake", ["NO_HAND"])
    assert d(package=False) == ("retake", ["NO_PACKAGE"])
    assert d(quality_ok=False) == ("retake", ["LOW_QUALITY"])
    assert d(duplicate=True) == ("review", ["DUPLICATE"])
    # a copy goes to a person even when it also shows a face
    assert d(duplicate=True, score=0.99) == ("review", ["FACE", "DUPLICATE"])
    # a sure face asks for a new photo, and every other problem is still reported
    assert d(score=0.99, hands=0, quality_ok=False) == ("retake", ["FACE", "LOW_QUALITY", "NO_HAND"])
    assert d(score=lim.review, hands=0) == ("review", ["POSSIBLE_FACE", "NO_HAND"])
    assert d(score=lim.review, quality_ok=False) == ("retake", ["POSSIBLE_FACE", "LOW_QUALITY"])
    # checks that did not run (None) never block a photo
    assert d(duplicate=None, package=None) == ("accept", [])
    # the trained detector's face rule alone is enough for a retake
    assert d(sure_face=True) == ("retake", ["FACE"])
    # the package must be a Feed Forward box held by the hand; a doubtful box goes to a person
    assert d(ours="yes", held=True) == ("accept", [])
    assert d(ours="no") == ("retake", ["NOT_OURS"])
    assert d(ours="yes", held=False) == ("retake", ["NOT_HELD"])
    assert d(ours="doubt", held=True) == ("review", ["DOUBTFUL_BRAND"])
    assert d(ours="doubt", held=False) == ("retake", ["NOT_HELD", "DOUBTFUL_BRAND"])
    assert d(package=False, ours="no") == ("retake", ["NO_PACKAGE"])


def test_answer_shape_and_hash(client):
    img = np.random.default_rng(4).integers(0, 255, (600, 800, 3), np.uint8)
    r = verify(client, jpeg(img)).json()
    assert set(r) == {"decision", "reasons", "faceScore", "facePlaces", "handsCount", "handScore",
                      "packageScore", "brandScore", "perceptualHash", "nearestHashDistance", "checks",
                      "modelVersion"}
    assert len(r["perceptualHash"]) == 16 and int(r["perceptualHash"], 16) >= 0
    assert r["nearestHashDistance"] is None and 0 <= r["packageScore"] <= 1
    assert r["checks"] == {"quality": True, "face": True, "hand": True, "package": True, "duplicate": False}
    same = verify(client, jpeg(img), prior=r["perceptualHash"] + ",ffffffffffffffff").json()
    assert same["nearestHashDistance"] == 0
    assert "DUPLICATE" not in same["reasons"]  # threshold not chosen yet (plan, phase 5)


@pytest.mark.parametrize("prior", ["xyz", "123", "0123456789abcdeg", ",".join(["0" * 16] * 5001)])
def test_bad_prior_hashes(client, prior):
    img = np.random.default_rng(5).integers(0, 255, (300, 300, 3), np.uint8)
    assert verify(client, jpeg(img), prior=prior).status_code == 422


def test_face_places_counts_each_place_once():
    from app.photo import Candidate, face_places
    sure = dict(first=0.99, yunet=0.99, blaze=0.99, size=0.1)
    same = [Candidate(x=0.5, y=0.5, rotated=False, **sure), Candidate(x=0.51, y=0.49, rotated=True, **sure)]
    other = Candidate(x=0.1, y=0.1, rotated=False, **sure)
    assert face_places(same, 0.875) == 1 and face_places(same + [other], 0.875) == 2
    assert face_places([Candidate(0.1, 0.0, 0.0, 0.5, 0.5, 0.1, False)], 0.875) == 0


def test_hash_helpers():
    from app.photo import hamming, perceptual_hash
    a = np.random.default_rng(6).integers(0, 255, (400, 400, 3), np.uint8)
    h = perceptual_hash(a)
    assert hamming(h, h) == 0 and hamming("0" * 16, "f" * 16) == 64
    assert hamming(h, perceptual_hash(cv2.GaussianBlur(a, (3, 3), 0))) < hamming(h, perceptual_hash(255 - a))


def test_close_up_geometry():
    from app.photo import ROTATIONS, close_up, unrotate
    a = np.zeros((100, 100, 3), np.uint8)
    a[20, 70] = 255
    for r in ROTATIONS:
        b = a if r is None else cv2.rotate(a, r)
        y, x = np.argwhere(b[..., 0])[0]
        assert unrotate(x + 0.5, y + 0.5, 100, r) == (70.5, 20.5)
        assert close_up(a, -500, -500, 40, r).sum() == 0  # fully outside is black, not an error
        assert close_up(a, 70, 20, 40, r).sum() > 0


def test_more_evidence_never_lowers_the_probability():
    from app.photo import Candidate
    low = Candidate(0.2, 0.2, 0.2, 0.5, 0.5, 0.1, False)
    for field in ("first", "yunet", "blaze"):
        high = Candidate(**{**low.__dict__, field: 0.9})
        assert high.probability > low.probability


def test_two_photos_at_once(client):
    from concurrent.futures import ThreadPoolExecutor
    data = jpeg(np.random.default_rng(3).integers(0, 255, (500, 500, 3), np.uint8))
    with ThreadPoolExecutor(4) as ex:
        answers = list(ex.map(lambda _: verify(client, data).json(), range(8)))
    assert all(a == answers[0] for a in answers)


def test_health_needs_no_key(client):
    assert client.get("/health").json()["status"] == "ok"


def test_letterbox_and_box_helpers():
    from app.proof_models import brand_crop, gap, letterbox
    img = np.full((300, 600, 3), 7, np.uint8)
    view, r, left, top = letterbox(img, 960)
    assert view.shape == (960, 960, 3) and r == 1.6 and left == 0 and top == 240
    assert (view[:240] == 114).all() and (view[240:720] == 7).all()
    assert gap((0, 0, 10, 10), (10, 0, 20, 10)) == 0 and gap((0, 0, 10, 10), (20, 0, 30, 10)) == 1
    assert brand_crop(img, (-500, -500, -400, -400), 224, 1.1, 114).min() == 114   # outside is grey, not an error


def test_photo_without_our_box_is_not_accepted(client):
    img = np.random.default_rng(7).integers(0, 255, (720, 960, 3), np.uint8)
    r = verify(client, jpeg(img)).json()
    assert r["decision"] != "accept" and ("NO_PACKAGE" in r["reasons"] or "NOT_OURS" in r["reasons"])


# ------------------------------------------------------------ POST /donations/optimize
OPT_REQ = json.loads((CONTRACT / "optimize_request.json").read_text(encoding="utf-8"))
OPT_RES = json.loads((CONTRACT / "optimize_response.json").read_text(encoding="utf-8"))


def optimize_with(client, **changes):
    body = copy.deepcopy(OPT_REQ)
    body.update(changes)
    return client.post("/donations/optimize", json=body, headers=H)


def test_optimize_matches_the_contract(client):
    r = optimize_with(client)
    assert r.status_code == 200
    assert r.json() == OPT_RES


def test_optimize_needs_the_key(client):
    assert client.post("/donations/optimize", json=OPT_REQ).status_code == 401


def test_optimize_short_budget_explains_the_shortfall(client):
    body = optimize_with(client, budget=300).json()
    assert body["isPartial"] and body["shortfall"] == "BUDGET"
    assert body["mealsCount"] < 15 and body["total"] <= 300
    assert body["budgetNeeded"] == OPT_RES["total"]


def test_optimize_falls_back_to_percent_delivery(client):
    restaurants = [{"restaurantId": r["restaurantId"]} for r in OPT_REQ["restaurants"]]
    fees = dict(OPT_REQ["fees"], deliveryPercent=10.0)
    body = optimize_with(client, restaurants=restaurants, fees=fees).json()
    for a in body["allocations"]:
        assert a["deliveryShare"] == round(a["mealsTotal"] * 0.10, 2)


@pytest.mark.parametrize("change", [
    {"mealsCount": 0}, {"mealsCount": 101}, {"budget": 0}, {"maxRestaurants": 0}, {"timeLimitMs": 50},
    {"restaurants": [{"restaurantId": 1}, {"restaurantId": 1}]},
    {"restaurants": [{"restaurantId": 1}]},                      # meals of restaurants 2 and 3 have no row
    {"fees": dict(OPT_REQ["fees"], platformPercent=1.005)},      # two decimals at most
    {"restaurants": [{"restaurantId": 1, "deliveryFee": -1}, {"restaurantId": 2}, {"restaurantId": 3}]},
    {"extra": 1},
])
def test_optimize_refuses_bad_input(client, change):
    assert optimize_with(client, **change).status_code == 422


def test_models_lists_the_versions_in_use(client):
    assert client.get("/models").status_code == 401
    models = {m["modelType"]: m for m in client.get("/models", headers=H).json()["models"]}
    from app.main import MODEL_VERSION, OPTIMIZER_VERSION, PHOTO_MODEL_VERSION
    assert models["ProofCheck"]["version"] == PHOTO_MODEL_VERSION
    assert models["Optimization"]["version"] == OPTIMIZER_VERSION == OPT_RES["modelVersion"]
    assert models["Ranking"]["version"] == MODEL_VERSION
    assert set(models["ProofCheck"]["artifacts"]) == {"proof_detector.onnx", "proof_brand.onnx"}


def test_a_changed_model_file_stops_the_service(monkeypatch, tmp_path):
    from app import registry
    data = json.loads(registry.REGISTRY.read_text(encoding="utf-8"))
    data[0]["artifacts"] = {"proof_brand.onnx": "0" * 64}
    fake = tmp_path / "model_versions.json"
    fake.write_text(json.dumps(data), encoding="utf-8")
    monkeypatch.setattr(registry, "REGISTRY", fake)
    from app.main import SERVED
    with pytest.raises(RuntimeError, match="changed without a new"):
        registry.load(SERVED)
