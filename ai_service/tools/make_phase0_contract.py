"""Writes the photo-check example, the draft optimizer contract and the plan price test cases."""
import json
import random
from decimal import Decimal as D
from pathlib import Path

from app.engine import Fees
from app.pricing import price_plan

OUT = Path(__file__).resolve().parents[1] / "contract"
PAYMOB = Fees(D("0.10"), D("0.01"), D("0.0275"), D("3.00"))


def num(x):
    return float(x)


def dump(name, data):
    (OUT / name).write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")


meals = [{"mealId": 11, "restaurantId": 1, "price": 40.0, "quantity": 12},
         {"mealId": 12, "restaurantId": 2, "price": 38.0, "quantity": 10},
         {"mealId": 13, "restaurantId": 3, "price": 45.0, "quantity": 15}]
for m in meals:
    m.update(pickupFrom="2027-03-01T19:00:00+02:00", pickupUntil="2027-03-01T22:45:00+02:00")
dump("optimize_request.json", {
    "_status": "DRAFT - phase 7 of the plan; not implemented yet",
    "requestId": "plan-example-1", "requestedAt": "2027-03-01T20:00:00+02:00",
    "budget": 700.00, "mealsCount": 15, "maxRestaurants": 3, "timeLimitMs": 2000,
    "restaurants": [{"restaurantId": i} for i in (1, 2, 3)],
    "meals": meals,
    "fees": {"deliveryPercent": 10.00, "platformPercent": 1.00, "gatewayPercent": 2.75, "gatewayFixed": 3.00},
    "settings": {"minLeadMinutes": 45, "minOverlapMinutes": 15}})
plan = price_plan({1: D(200), 2: D(380)}, PAYMOB)  # 5 x 40 from restaurant 1, 10 x 38 from restaurant 2
items = {1: [{"mealId": 11, "quantity": 5}], 2: [{"mealId": 12, "quantity": 10}]}
dump("optimize_response.json", {
    "_status": "DRAFT - phase 7 of the plan; numbers come from app/pricing.py",
    "requestId": "plan-example-1", "modelVersion": "optimize-0.1.0", "solverStatus": "OPTIMAL",
    "mealsCount": 15, "isPartial": False,
    "allocations": [{"restaurantId": c.restaurant_id, "items": items[c.restaurant_id],
                     "mealsTotal": num(c.meals_total), "deliveryShare": num(c.delivery_share),
                     "platformShare": num(c.platform_share), "subtotal": num(c.subtotal),
                     "gatewayFeeShare": num(c.gateway_fee), "total": num(c.total),
                     "pickupFrom": "2027-03-01T20:00:00+02:00", "pickupUntil": "2027-03-01T22:45:00+02:00"}
                    for c in plan.children],
    "subtotal": num(plan.subtotal), "gatewayFee": num(plan.gateway_fee), "total": num(plan.total),
    "remainingBudget": num(D(700) - plan.total)})
rng, cases = random.Random(2027), []
for _ in range(200):
    fees = Fees(D(rng.choice([5, 10, 12, 15])) / 100, D(rng.choice([1, 2])) / 100,
                D(rng.choice([0, 250, 275, 314])) / 10000, D(rng.choice([0, 100, 200, 300, 342])) / 100)
    totals = {r: D(rng.randint(100, 300000)) / 100 for r in rng.sample(range(1, 40), rng.randint(1, 3))}
    p = price_plan(totals, fees)
    cases.append({"deliveryPercent": str(fees.delivery * 100), "platformPercent": str(fees.platform * 100),
                  "gatewayPercent": str(fees.gateway_rate * 100), "gatewayFixed": str(fees.gateway_fixed),
                  "children": [{"restaurantId": c.restaurant_id, "mealsTotal": str(c.meals_total),
                                "deliveryShare": str(c.delivery_share), "platformShare": str(c.platform_share),
                                "subtotal": str(c.subtotal), "gatewayFeeShare": str(c.gateway_fee),
                                "total": str(c.total)} for c in p.children],
                  "subtotal": str(p.subtotal), "gatewayFee": str(p.gateway_fee), "total": str(p.total)})
dump("plan_price_test_vectors.json", cases)
print(json.dumps(json.loads((OUT / "optimize_response.json").read_text(encoding="utf-8")), indent=1)[:1500])
