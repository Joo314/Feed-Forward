"""Writes the shared API examples and price test values from the reference logic."""
import json
import random
from datetime import datetime, timedelta, timezone
from pathlib import Path

from app.engine import D, Fees, Meal, Restaurant, Settings, price, recommend

OUT = Path(__file__).resolve().parents[1] / "contract"
CAIRO = timezone(timedelta(hours=2))
NOW = datetime(2027, 3, 1, 20, 0, tzinfo=CAIRO)
fees, st = Fees(), Settings()
AREA = (D("30.044400"), D("31.235700"))


def num(x):
    return None if x is None else float(x)


def dump(name, data):
    (OUT / name).write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")


rest = [Restaurant(1, D("30.062400"), D("31.235700"), 4), Restaurant(2, D("30.098400"), D("31.235700"), 2),
        Restaurant(3, D("30.071400"), D("31.235700"), 7), Restaurant(4, D("30.053400"), D("31.235700"), 1)]
spec = [(11, 1, "40.00", 10, 165), (12, 2, "38.00", 10, 237), (13, 3, "45.00", 10, 117), (14, 4, "35.00", 7, 69)]
meals = [Meal(i, r, D(p), q, NOW - timedelta(hours=1), NOW + timedelta(minutes=e)) for i, r, p, q, e in spec]
dump("recommendations_request.json", {
    "requestId": "example-1", "requestedAt": NOW.isoformat(), "budget": 500.00, "mealsCount": 10,
    "areaLatitude": num(AREA[0]), "areaLongitude": num(AREA[1]),
    "restaurants": [{"restaurantId": r.id, "latitude": num(r.latitude), "longitude": num(r.longitude),
                     "recentOrders7d": r.recent_orders} for r in rest],
    "meals": [{"mealId": m.id, "restaurantId": m.restaurant_id, "price": num(m.price), "quantity": m.quantity,
               "pickupFrom": m.pickup_from.isoformat(), "pickupUntil": m.pickup_until.isoformat()} for m in meals],
    "fees": {"deliveryPercent": 10.00, "platformPercent": 1.00, "gatewayPercent": 2.50, "gatewayFixed": 2.00},
    "settings": {"swingCost": 0.5, "swingArea": 0.3, "swingUrgency": 0.2, "savingsRange": 0.30, "areaRadiusKm": 10,
                 "minLeadMinutes": 45, "minOverlapMinutes": 15, "urgencyHorizonMinutes": 240,
                 "tieEpsilon": 0.02, "topK": 5}})
res = recommend(500, 10, rest, meals, NOW, fees, st, AREA)
dump("recommendations_response.json", {
    "requestId": "example-1", "modelVersion": "1.0.0", "isFallback": res.is_fallback,
    "minimumBudget": num(res.minimum_budget), "skippedMealIds": res.skipped_meals,
    "offers": [{"position": o.position, "restaurantId": o.restaurant.id,
                "items": [{"mealId": m.id, "quantity": q} for m, q in o.selection.items],
                "mealsCount": o.selection.count, "mealsTotal": num(o.selection.breakdown.meals_total),
                "deliveryShare": num(o.selection.breakdown.delivery_share),
                "platformShare": num(o.selection.breakdown.platform_share),
                "gatewayFee": num(o.selection.breakdown.gateway_fee), "total": num(o.selection.breakdown.total),
                "score": num(o.score), "isPartial": o.is_partial, "budgetForAllMeals": num(o.budget_for_all),
                "pickupFrom": o.selection.window_from.isoformat(), "pickupUntil": o.selection.window_until.isoformat(),
                "remainingBudget": num(D(500) - o.selection.breakdown.total), "distanceKm": num(o.distance_km)}
               for o in res.offers]})
rng, vectors = random.Random(2027), []
cases = [(D(m), fees) for m in ("400", "380", "450", "245", "405", "675", "50", "0.01", "33.35", "16.65")]
for _ in range(190):
    cases.append((D(rng.randint(1, 500000)) / 100,
                  Fees(D(rng.choice([5, 10, 12, 15])) / 100, D(rng.choice([1, 2])) / 100,
                       D(rng.choice([0, 250, 275, 314])) / 10000, D(rng.choice([0, 100, 200, 342])) / 100)))
for m, f in cases:
    b = price(m, f)
    vectors.append({"mealsTotal": str(b.meals_total), "deliveryPercent": str(f.delivery * 100),
                    "platformPercent": str(f.platform * 100), "gatewayPercent": str(f.gateway_rate * 100),
                    "gatewayFixed": str(f.gateway_fixed), "deliveryShare": str(b.delivery_share),
                    "platformShare": str(b.platform_share), "gatewayFee": str(b.gateway_fee), "total": str(b.total)})
dump("price_test_vectors.json", vectors)
