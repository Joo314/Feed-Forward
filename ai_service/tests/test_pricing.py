import random
from decimal import Decimal as D

import pytest

from app.engine import Fees, price
from app.pricing import max_subtotal_within, price_plan

PAYMOB = Fees(D("0.10"), D("0.01"), D("0.0275"), D("3.00"))


def test_one_restaurant_equals_the_single_order_price():
    rng = random.Random(1)
    for _ in range(3000):
        m = D(rng.randint(1, 500000)) / 100
        one, plan = price(m, PAYMOB), price_plan({7: m}, PAYMOB)
        assert (plan.total, plan.gateway_fee) == (one.total, one.gateway_fee)
        assert plan.children[0].total == one.total


def test_fee_once_and_shares_add_up():
    rng = random.Random(2)
    for _ in range(5000):
        fees = Fees(D(rng.choice([0, 5, 10, 15])) / 100, D(rng.choice([0, 1, 2])) / 100,
                    D(rng.choice([0, 250, 275, 314])) / 10000, D(rng.choice([0, 200, 300, 342])) / 100)
        totals = {r: D(rng.randint(1, 200000)) / 100 for r in rng.sample(range(1, 50), rng.randint(1, 3))}
        plan = price_plan(totals, fees)
        assert sum(c.gateway_fee for c in plan.children) == plan.gateway_fee
        assert sum(c.total for c in plan.children) == plan.total
        assert plan.subtotal + plan.gateway_fee == plan.total
        assert all(c.gateway_fee >= 0 for c in plan.children)
        # the gateway's own charge on the total is covered
        assert plan.total * fees.gateway_rate + fees.gateway_fixed <= plan.gateway_fee
        # never more expensive than paying each restaurant separately
        assert plan.total <= sum(price(m, fees).total for m in totals.values())


def test_linear_budget_constraint_is_exact():
    rng = random.Random(3)
    for _ in range(20000):
        fees = Fees(D("0.10"), D("0.01"), D(rng.choice([0, 250, 275, 314])) / 10000,
                    D(rng.choice([0, 200, 300, 342])) / 100)
        budget = D(rng.randint(100, 200000)) / 100
        m = D(rng.randint(1, 200000)) / 100
        plan = price_plan({1: m}, fees)
        assert (plan.total <= budget) == (plan.subtotal <= max_subtotal_within(budget, fees))


def test_report_example():
    # Section 1.5.3: a 50 EGP meal, 10% + 1%, gateway 2.75% + 3 EGP -> 60.16 EGP, fee 4.66 EGP
    plan = price_plan({1: D(50)}, PAYMOB)
    assert (plan.total, plan.gateway_fee) == (D("60.16"), D("4.66"))


@pytest.mark.parametrize("bad", [{}, {1: D(0)}, {1: D(-5)}])
def test_bad_plans(bad):
    with pytest.raises(ValueError):
        price_plan(bad, PAYMOB)


CONTRACT = __import__("pathlib").Path(__file__).resolve().parents[1] / "contract"


@pytest.mark.parametrize("name", ["plan_price_test_vectors.json", "plan_price_distance_test_vectors.json"])
def test_contract_plan_cases(name):
    import json
    cases = json.loads((CONTRACT / name).read_text(encoding="utf-8"))
    assert len(cases) == 200
    for case in cases:
        fees = Fees(D(case.get("deliveryPercent", "0")) / 100, D(case["platformPercent"]) / 100,
                    D(case["gatewayPercent"]) / 100, D(case["gatewayFixed"]))
        totals = {c["restaurantId"]: D(c["mealsTotal"]) for c in case["children"]}
        delivery = {c["restaurantId"]: D(c["deliveryFee"]) for c in case["children"] if "deliveryFee" in c}
        plan = price_plan(totals, fees, delivery)
        assert str(plan.total) == case["total"] and str(plan.gateway_fee) == case["gatewayFee"]
        for got, want in zip(plan.children, case["children"]):
            assert (str(got.delivery_share), str(got.gateway_fee), str(got.total)) == (
                want["deliveryShare"], want["gatewayFeeShare"], want["total"])


def test_distance_delivery_fee_is_per_child():
    plan = price_plan({1: D(200), 2: D(380)}, Fees(D(0), D(0), D("0.0275"), D(3)), {1: D(25), 2: D(20)})
    assert [c.delivery_share for c in plan.children] == [D(25), D(20)]
    assert plan.subtotal == D(625) and plan.total == D("645.76")
