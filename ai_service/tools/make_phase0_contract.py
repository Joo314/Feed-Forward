"""Writes the plan price test cases (delivery by percent). The optimizer examples: make_optimizer_contract.py."""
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
