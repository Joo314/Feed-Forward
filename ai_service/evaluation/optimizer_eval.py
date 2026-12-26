"""Evaluation of the multi-restaurant optimizer (Section 5.15).

Compares CP-SAT with the single-restaurant greedy method on synthetic cases and with exhaustive
search on small cases, by feasibility rate, meals gained, cost, run time and rule violations.
The cases are synthetic (the app has no real orders yet), seeded so the run can be repeated.

Run from ai_service:  python evaluation/optimizer_eval.py   ->  evaluation/optimizer_results.json
"""
import itertools
import json
import random
import statistics
import sys
import time
from datetime import datetime, timedelta, timezone
from decimal import Decimal as D
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from app import engine as e  # noqa: E402
from app.optimizer import PlanFees, fees_for_pricing, optimize  # noqa: E402
from app.pricing import price_plan  # noqa: E402

NOW = datetime(2027, 3, 1, 20, 0, tzinfo=timezone(timedelta(hours=2)))
ST = e.Settings(min_lead_min=45, min_overlap_min=15)
FEES = PlanFees(platform_percent=D(0), gateway_percent=D("2.75"), gateway_fixed=D(3))   # team decision 2026-12-25
OUT = Path(__file__).with_name("optimizer_results.json")


def city(rng, restaurants, meals_per):
    meals, mid = [], 0
    for r in range(1, restaurants + 1):
        for _ in range(rng.randint(1, meals_per)):
            mid += 1
            start = rng.choice([-60, 0, 30, 60, 120])
            meals.append(e.Meal(mid, r, D(rng.randint(2500, 9000)) / 100, rng.randint(1, 12),
                                NOW + timedelta(minutes=start), NOW + timedelta(minutes=start + rng.choice([60, 120, 240]))))
    delivery = {r: D(rng.randint(10, 40)) for r in range(1, restaurants + 1)}   # points x point value, EGP
    return meals, delivery


def window_ok(items):
    start = max(max(NOW, m.pickup_from) for m, _ in items)
    return min(m.pickup_until for m, _ in items) - start >= timedelta(minutes=ST.min_overlap_min)


def greedy_single(meals, n, budget, delivery):
    """Today's method: one restaurant, cheapest portions first within one pickup, as many as the budget buys."""
    pf = fees_for_pricing(FEES)
    usable = [m for m in meals if e.eligible(m, NOW, ST)]
    best = None
    for rid in sorted({m.restaurant_id for m in usable}):
        own = [m for m in usable if m.restaurant_id == rid]
        for group in e._groups(own, NOW, ST):
            items, total = [], None
            for m in group:                       # sorted cheapest first
                for _ in range(m.quantity):
                    if sum(q for _, q in items) == n:
                        break
                    trial = dict(items)
                    trial[m] = trial.get(m, 0) + 1
                    t = price_plan({rid: sum(x.price * q for x, q in trial.items())}, pf, {rid: delivery[rid]}).total
                    if t > budget:
                        break
                    items, total = list(trial.items()), t
            if items:
                key = (-sum(q for _, q in items), total)
                if best is None or key < best[0]:
                    best = (key, items, total)
    return (0, None) if best is None else (-best[0][0], best[2])


def violations(plan, meals, n, budget, k):
    stock = {m.id: m.quantity for m in meals}
    bad = 0
    if plan.price is not None:
        bad += plan.price.total > budget
        bad += plan.count > n or len(plan.children) > k
        for c in plan.children:
            bad += any(q > stock[m.id] for m, q in c.items)
            bad += not window_ok(c.items)
            bad += any(m.pickup_until - NOW < timedelta(minutes=ST.min_lead_min) for m, _ in c.items)
    return int(bad)


def exhaustive(meals, n, budget, k, delivery):
    """Best (meals, subtotal) by trying every allocation; small cases only."""
    pf = fees_for_pricing(FEES)
    usable = [m for m in meals if e.eligible(m, NOW, ST)]
    best = (0, D(0))
    for alloc in itertools.product(*[range(min(m.quantity, n) + 1) for m in usable]):
        count = sum(alloc)
        if not count or count > n:
            continue
        by_r = {}
        for m, q in zip(usable, alloc):
            if q:
                by_r.setdefault(m.restaurant_id, []).append((m, q))
        if len(by_r) > k or not all(window_ok(v) for v in by_r.values()):
            continue
        plan = price_plan({r: sum(m.price * q for m, q in v) for r, v in by_r.items()}, pf,
                          {r: delivery[r] for r in by_r})
        if plan.total <= budget and (count, -plan.subtotal) > (best[0], -best[1]):
            best = (count, plan.subtotal)
    return best


def main():
    rng = random.Random(2027)
    rows = []
    for case in range(200):
        meals, delivery = city(rng, rng.randint(5, 40), 4)
        n = rng.randint(5, 60)
        budget = D(n * rng.randint(35, 80))
        t = time.perf_counter()
        plan = optimize(meals, n, budget, FEES, NOW, ST, 3, 2000, delivery)
        ms = (time.perf_counter() - t) * 1000
        g_count, g_total = greedy_single(meals, n, budget, delivery)
        rows.append({
            "case": case, "n": n, "budget": float(budget), "ms": round(ms, 1), "status": plan.status,
            "cpsat_meals": plan.count, "cpsat_total": None if plan.price is None else float(plan.price.total),
            "greedy_meals": g_count, "greedy_total": None if g_total is None else float(g_total),
            "restaurants": len(plan.children), "violations": violations(plan, meals, n, budget, 3)})

    small = []
    for case in range(150):
        meals, delivery = city(rng, rng.randint(2, 3), 2)
        meals = [m for m in meals][:5]
        meals = [e.Meal(m.id, m.restaurant_id, m.price, min(m.quantity, 3), m.pickup_from, m.pickup_until) for m in meals]
        n = rng.randint(2, 6)
        budget = D(n * rng.randint(40, 80))
        plan = optimize(meals, n, budget, FEES, NOW, ST, 3, 10000, delivery)
        best = exhaustive(meals, n, budget, 3, delivery)
        got = (plan.count, D(0) if plan.price is None else plan.price.subtotal)
        small.append(got == best)

    full_c = sum(r["cpsat_meals"] == r["n"] for r in rows)
    full_g = sum(r["greedy_meals"] == r["n"] for r in rows)
    both = [r for r in rows if r["cpsat_meals"] == r["n"] and r["greedy_meals"] == r["n"]]
    summary = {
        "cases": len(rows),
        "all_meals_reached": {"cpsat": full_c, "greedy_single": full_g},
        "meals_gained_total": sum(r["cpsat_meals"] - r["greedy_meals"] for r in rows),
        "cases_with_more_meals": sum(r["cpsat_meals"] > r["greedy_meals"] for r in rows),
        "cases_cpsat_fewer_meals": sum(r["cpsat_meals"] < r["greedy_meals"] for r in rows),
        "saving_when_both_full_egp": {
            "cases": len(both),
            "total": round(sum(r["greedy_total"] - r["cpsat_total"] for r in both), 2),
            "cheaper_cases": sum(r["cpsat_total"] < r["greedy_total"] for r in both),
            "dearer_cases": sum(r["cpsat_total"] > r["greedy_total"] for r in both)},
        "split_plans": sum(r["restaurants"] > 1 for r in rows),
        "status": {s: sum(r["status"] == s for r in rows) for s in sorted({r["status"] for r in rows})},
        "ms": {"median": round(statistics.median(r["ms"] for r in rows), 1),
               "p95": round(sorted(r["ms"] for r in rows)[int(0.95 * len(rows)) - 1], 1),
               "max": round(max(r["ms"] for r in rows), 1)},
        "violations": sum(r["violations"] for r in rows),
        "exhaustive_small_cases": {"cases": len(small), "same_optimum": sum(small)},
    }
    OUT.write_text(json.dumps({"summary": summary, "rows": rows}, indent=1), encoding="utf-8")
    print(json.dumps(summary, indent=1))


if __name__ == "__main__":
    main()
