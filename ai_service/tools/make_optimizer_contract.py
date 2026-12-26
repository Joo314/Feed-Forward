"""Writes the optimizer contract: the request/response example (answered by the real endpoint) and
200 plan price cases with delivery by distance (a delivery fee per child order, platform 0 %).

Run from ai_service:  python tools/make_optimizer_contract.py
"""
import json
import os
import random
import sys
from decimal import Decimal as D
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from app.engine import Fees  # noqa: E402
from app.pricing import price_plan  # noqa: E402

OUT = Path(__file__).resolve().parents[1] / "contract"


def dump(name, data):
    (OUT / name).write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")


WINDOW = {"pickupFrom": "2027-03-01T19:00:00+02:00", "pickupUntil": "2027-03-01T22:45:00+02:00"}
REQUEST = {
    "requestId": "plan-example-1",
    "requestedAt": "2027-03-01T20:00:00+02:00",
    "budget": 700.0, "mealsCount": 15, "maxRestaurants": 3, "timeLimitMs": 2000,
    "restaurants": [{"restaurantId": 1, "deliveryFee": 25.0}, {"restaurantId": 2, "deliveryFee": 20.0},
                    {"restaurantId": 3, "deliveryFee": 30.0}],
    "meals": [dict(mealId=11, restaurantId=1, price=40.0, quantity=6, **WINDOW),
              dict(mealId=12, restaurantId=2, price=38.0, quantity=10, **WINDOW),
              dict(mealId=13, restaurantId=3, price=45.0, quantity=15, **WINDOW)],
    "fees": {"deliveryPercent": 0.0, "platformPercent": 0.0, "gatewayPercent": 2.75, "gatewayFixed": 3.0},
    "settings": {"minLeadMinutes": 45, "minOverlapMinutes": 15},
}


def main():
    os.environ.setdefault("FEEDFORWARD_API_KEY", "contract-generation-key-123")
    from fastapi.testclient import TestClient
    from app.main import app
    with TestClient(app) as c:
        r = c.post("/donations/optimize", json=REQUEST, headers={"X-API-Key": os.environ["FEEDFORWARD_API_KEY"]})
        r.raise_for_status()
    dump("optimize_request.json", REQUEST)
    dump("optimize_response.json", r.json())

    rng, cases = random.Random(2028), []
    for _ in range(200):
        fees = Fees(D(0), D(rng.choice([0, 0, 1])) / 100, D(rng.choice([0, 250, 275, 314])) / 10000,
                    D(rng.choice([0, 100, 200, 300, 342])) / 100)
        ids = rng.sample(range(1, 40), rng.randint(1, 3))
        totals = {r: D(rng.randint(100, 300000)) / 100 for r in ids}
        delivery = {r: D(rng.choice([0, 1000, 1500, 2250, 3000, 4575])) / 100 for r in ids}
        p = price_plan(totals, fees, delivery)
        cases.append({
            "platformPercent": str(fees.platform * 100), "gatewayPercent": str(fees.gateway_rate * 100),
            "gatewayFixed": str(fees.gateway_fixed),
            "children": [{"restaurantId": ch.restaurant_id, "mealsTotal": str(ch.meals_total),
                          "deliveryFee": str(delivery[ch.restaurant_id]), "deliveryShare": str(ch.delivery_share),
                          "platformShare": str(ch.platform_share), "subtotal": str(ch.subtotal),
                          "gatewayFeeShare": str(ch.gateway_fee), "total": str(ch.total)} for ch in p.children],
            "subtotal": str(p.subtotal), "gatewayFee": str(p.gateway_fee), "total": str(p.total)})
    dump("plan_price_distance_test_vectors.json", cases)


if __name__ == "__main__":
    main()
