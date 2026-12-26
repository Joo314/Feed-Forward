"""The CP-SAT optimizer against exhaustive search, plus its safety rules (Section 5.15)."""
import itertools
import random
from datetime import datetime, timedelta, timezone
from decimal import Decimal as D

import pytest

from app import engine as e
from app.optimizer import PlanFees, fees_for_pricing, optimize
from app.pricing import price_plan

NOW = datetime(2027, 3, 1, 20, 0, tzinfo=timezone(timedelta(hours=2)))
ST = e.Settings(min_lead_min=45, min_overlap_min=15)
FEES = PlanFees(platform_percent=D(0), gateway_percent=D("2.75"), gateway_fixed=D(3))


def meal(mid, rid, price, qty, start=-60, end=165):
    return e.Meal(mid, rid, D(price), qty, NOW + timedelta(minutes=start), NOW + timedelta(minutes=end))


def shares_pickup(chosen):
    start = max(max(NOW, m.pickup_from) for m in chosen)
    return min(m.pickup_until for m in chosen) - start >= timedelta(minutes=ST.min_overlap_min)


def key_of(alloc, meals, fees, delivery):
    """((-meals, subtotal, restaurants, urgency), total) of a plan, or None when it breaks a pickup rule."""
    by_r = {}
    for m, q in zip(meals, alloc):
        if q:
            by_r.setdefault(m.restaurant_id, []).append((m, q))
    if not by_r:
        return (0, D(0), 0, 0), D(0)
    for items in by_r.values():
        if not shares_pickup([m for m, _ in items]):
            return None
    totals = {r: sum(m.price * q for m, q in items) for r, items in by_r.items()}
    plan = price_plan(totals, fees_for_pricing(fees), {r: f for r, f in delivery.items() if r in totals})
    urgency = sum(int((m.pickup_until - NOW).total_seconds() // 60) * q for m, q in zip(meals, alloc))
    return (-sum(alloc), plan.subtotal, len(by_r), urgency), plan.total


def brute(meals, n, budget, fees, k, delivery):
    usable = [m for m in meals if e.eligible(m, NOW, ST)]
    best = None
    for alloc in itertools.product(*[range(min(m.quantity, n) + 1) for m in usable]):
        if sum(alloc) > n:
            continue
        got = key_of(alloc, usable, fees, delivery)
        if got is None:
            continue
        key, total = got
        if key[2] > k or total > budget:
            continue
        best = key if best is None or key < best else best
    return best


def plan_key(plan, meals, fees, delivery):
    usable = [m for m in meals if e.eligible(m, NOW, ST)]
    take = {m.id: q for c in plan.children for m, q in c.items}
    alloc = [take.get(m.id, 0) for m in usable]
    return key_of(alloc, usable, fees, delivery)[0]


def random_case(rng):
    meals = []
    for mid in range(1, rng.randint(2, 5) + 1):
        start = rng.choice([-60, 0, 30, 90])
        meals.append(meal(mid, rng.randint(1, 3), D(rng.randint(1500, 6000)) / 100, rng.randint(1, 3),
                          start, start + rng.choice([20, 60, 150, 240])))
    fees = PlanFees(D(rng.choice([0, 1, 2])), D(rng.choice([0, "2.75"])), D(rng.choice([0, 3])),
                    D(rng.choice([0, 10])))
    delivery = {r: D(rng.choice([0, 1500, 2250])) / 100 for r in (1, 2, 3) if rng.random() < 0.6}
    return meals, rng.randint(1, 5), D(rng.randint(3000, 30000)) / 100, fees, rng.randint(1, 3), delivery


def test_matches_exhaustive_search():
    rng = random.Random(7)
    checked = 0
    for _ in range(150):
        meals, n, budget, fees, k, delivery = random_case(rng)
        plan = optimize(meals, n, budget, fees, NOW, ST, k, 10000, delivery)
        assert plan.status in ("OPTIMAL", "NO_PLAN")
        expected = brute(meals, n, budget, fees, k, delivery)
        got = plan_key(plan, meals, fees, delivery)
        assert got == expected, (meals, n, budget, fees, k, delivery)
        checked += 1
    assert checked == 150


def test_plan_never_breaks_a_rule():
    rng = random.Random(11)
    for _ in range(100):
        meals, n, budget, fees, k, delivery = random_case(rng)
        plan = optimize(meals, n, budget, fees, NOW, ST, k, 10000, delivery)
        if not plan.children:
            continue
        stock = {m.id: m.quantity for m in meals}
        assert plan.price.total <= budget
        assert plan.count <= n and len(plan.children) <= k
        for c in plan.children:
            assert all(q <= stock[m.id] for m, q in c.items)
            assert c.pickup_until - c.pickup_from >= timedelta(minutes=15)
            assert all(m.pickup_until - NOW >= timedelta(minutes=45) for m, _ in c.items)
        assert sum(ch.total for ch in plan.price.children) == plan.price.total


def test_split_beats_one_restaurant():
    # no restaurant has 15 meals; three together do
    meals = [meal(11, 1, 40, 12), meal(12, 2, 38, 10), meal(13, 3, 45, 15)]
    plan = optimize(meals, 15, D(700), FEES, NOW, ST, 3, 5000, {1: D(15), 2: D(15), 3: D(15)})
    assert plan.status == "OPTIMAL" and plan.count == 15 and plan.shortfall is None
    assert {c.restaurant_id: sum(q for _, q in c.items) for c in plan.children} == {1: 5, 2: 10}
    assert plan.price.total <= D(700)


def test_budget_short_gives_the_budget_needed():
    meals = [meal(1, 1, 50, 10)]
    plan = optimize(meals, 10, D(100), FEES, NOW, ST, 3, 5000, {1: D(20)})
    assert plan.count == 1 and plan.shortfall == "BUDGET"
    full = price_plan({1: D(500)}, fees_for_pricing(FEES), {1: D(20)})
    assert plan.budget_needed == full.total


def test_not_enough_meals():
    plan = optimize([meal(1, 1, 30, 2)], 5, D(1000), FEES, NOW, ST, 3, 5000)
    assert plan.count == 2 and plan.shortfall == "NOT_ENOUGH_MEALS" and plan.budget_needed is None


def test_late_and_short_windows_are_skipped():
    meals = [meal(1, 1, 30, 5, end=30),        # deadline in 30 min < 45 min lead
             meal(2, 1, 30, 5, start=150, end=160),   # 10 min window < 15
             meal(3, 2, 30, 5)]
    plan = optimize(meals, 3, D(500), FEES, NOW, ST, 3, 5000)
    assert plan.skipped_meals == [1, 2]
    assert [c.restaurant_id for c in plan.children] == [2]


def test_meals_that_cannot_share_a_pickup_are_not_combined():
    meals = [meal(1, 1, 20, 3, start=-60, end=60), meal(2, 1, 10, 3, start=90, end=200)]
    plan = optimize(meals, 6, D(1000), FEES, NOW, ST, 3, 5000)
    assert plan.count == 3 and plan.shortfall == "NOT_ENOUGH_MEALS"


def test_max_restaurants():
    meals = [meal(i, i, 20, 1) for i in range(1, 6)]
    plan = optimize(meals, 5, D(1000), FEES, NOW, ST, 2, 5000)
    assert plan.count == 2 and len(plan.children) == 2


def test_nothing_affordable():
    plan = optimize([meal(1, 1, 50, 3)], 1, D("4"), FEES, NOW, ST, 3, 5000)
    assert plan.status == "NO_PLAN" and not plan.children and plan.shortfall == "BUDGET"


def test_out_of_time_keeps_the_single_restaurant_plan():
    meals = [meal(1, 1, 40, 6), meal(2, 2, 38, 10)]
    plan = optimize(meals, 10, D(700), FEES, NOW, ST, 3, 1, {1: D(25), 2: D(20)})   # 1 ms: no time to solve
    assert plan.status == "FEASIBLE"
    assert [(c.restaurant_id, [(m.id, q) for m, q in c.items]) for c in plan.children] == [(2, [(2, 10)])]
    assert plan.price.total <= D(700)


def test_never_worse_than_one_restaurant():
    rng = random.Random(23)
    for _ in range(60):
        meals, n, budget, fees, k, delivery = random_case(rng)
        many = optimize(meals, n, budget, fees, NOW, ST, k, 10000, delivery)
        one = optimize(meals, n, budget, fees, NOW, ST, 1, 10000, delivery)
        assert plan_key(many, meals, fees, delivery)[:2] <= plan_key(one, meals, fees, delivery)[:2]


@pytest.mark.parametrize("args", [(0, D(100), 3, 1000), (1, D(0), 3, 1000), (1, D(100), 0, 1000), (1, D(100), 3, 0)])
def test_bad_input(args):
    n, budget, k, ms = args
    with pytest.raises(ValueError):
        optimize([meal(1, 1, 20, 1)], n, budget, FEES, NOW, ST, k, ms)
