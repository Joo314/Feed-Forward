"""Synthetic simulation: the recommender against the first design and simple baselines.

ALL DATA HERE IS SYNTHETIC. Every policy sees exactly the same evenings.
Run from ai_service/evaluation:  ..\\.venv\\Scripts\\python simulate.py
"""
import json
import random
import statistics as stat
import sys
from dataclasses import replace
from datetime import datetime, timedelta, timezone
from decimal import Decimal
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
from app import engine as e  # noqa: E402

TZ = timezone(timedelta(hours=2))
T0 = datetime(2027, 3, 1, 18, 0, tzinfo=TZ)
FEES, ST = e.Fees(), e.Settings()
EVENINGS, RESTAURANTS, REQUESTS = 200, 30, 60


def evening(seed):
    rng = random.Random(seed)
    rest = [e.Restaurant(i, e.D(round(30.00 + rng.random() * 0.15, 6)),
                         e.D(round(31.18 + rng.random() * 0.17, 6))) for i in range(RESTAURANTS)]
    meals = []
    for r in rest:
        base = rng.randint(25, 60)
        for j in range(rng.randint(1, 4)):
            start = T0 + timedelta(minutes=rng.choice([-120, 0, 60, 120, 180, 240]))
            meals.append(e.Meal(r.id * 10 + j, r.id, e.D(max(10, base + rng.randint(-8, 8))),
                                rng.randint(3, 15), start,
                                start + timedelta(minutes=rng.choice([60, 90, 120, 180, 240, 360]))))
    reqs = []
    for k in range(REQUESTS):
        now = T0 + timedelta(minutes=rng.randint(0, 420))
        n = rng.randint(2, 15)
        reqs.append((now, n, e.D(round(n * rng.uniform(35, 75), 2)),
                     (e.D(round(30.00 + rng.random() * 0.15, 6)), e.D(round(31.18 + rng.random() * 0.17, 6))),
                     # minutes from order to arrival at the restaurant (an assumption, same for every policy)
                     rng.lognormvariate(3.4, 0.35), rng.random()))
    return rest, meals, sorted(reqs, key=lambda x: x[0])


def naive_select(ms, n, now):
    """First design: not expired, cheapest first, no shared window, no lead time."""
    out, left = [], n
    for m in sorted((m for m in ms if m.quantity > 0 and m.pickup_until > now), key=lambda m: (m.price, m.id)):
        q = min(left, m.quantity)
        out.append((m, q))
        left -= q
        if not left:
            break
    if left:
        return None
    total = sum((m.price * q for m, q in out), Decimal(0))
    return e.Selection(tuple(out), max(max(now, m.pickup_from) for m, _ in out),
                       min(m.pickup_until for m, _ in out), e.price(total, FEES))


def candidates(rest, meals, now, n, budget, naive):
    out = []
    for r in rest:
        ms = [m for m in meals if m.restaurant_id == r.id]
        if naive:
            s = naive_select(ms, n, now)
        else:
            s = e.cheapest([m for m in ms if e.eligible(m, now, ST)], n, now, FEES, ST)
        if s and s.breakdown.total <= budget:
            out.append((r, s))
    return out


def dist(r, area):
    return float(e.haversine_km(area[0], area[1], r.latitude, r.longitude))


def first_design(c, now, budget, area):
    dmax = max(dist(r, area) for r, _ in c) or 1

    def score(x):
        r, s = x
        u = sum(q * min(1, max(0, (now - m.pickup_from) / (m.pickup_until - m.pickup_from)))
                for m, q in s.items) / s.count
        return (0.5 * (1 - float(s.breakdown.total / budget)) + 0.3 * (1 - dist(r, area) / dmax) + 0.2 * u)
    return max(c, key=score)


def ours(c, now, n, budget, area, recent):
    offers = [e.make_offer(replace(r, recent_orders=recent[r.id]), s, budget, n, area, now, ST) for r, s in c]
    o = e.fair_order(offers, ST.tie_epsilon)[0]
    return o.restaurant, o.selection


POLICIES = {
    "First design (report)": (True, lambda c, x: first_design(c, x["now"], x["budget"], x["area"])),
    "Revised model (ours)": (False, lambda c, x: ours(c, x["now"], x["n"], x["budget"], x["area"], x["recent"])),
    "Cheapest first": (False, lambda c, x: min(c, key=lambda y: (y[1].breakdown.total, y[0].id))),
    "Nearest first": (False, lambda c, x: min(c, key=lambda y: (dist(y[0], x["area"]), y[0].id))),
    "Random": (False, lambda c, x: c[int(x["u"] * len(c))]),
}


def gini(xs):
    xs, n, total = sorted(xs), len(xs), sum(xs)
    return sum((2 * i - n - 1) * x for i, x in enumerate(xs, 1)) / (n * total) if total else 0.0


def run(policy, seed):
    naive, choose = POLICIES[policy]
    rest, meals, reqs = evening(seed)
    recent = {r.id: 0 for r in rest}
    orders = impossible = late = delivered = portions = 0
    cost, km, left_min = [], [], []
    for now, n, budget, area, arrive, u in reqs:
        c = candidates(rest, meals, now, n, budget, naive)
        if not c:
            continue
        r, s = choose(c, dict(now=now, n=n, budget=budget, area=area, recent=recent, u=u))
        orders += 1
        recent[r.id] += 1
        cost.append(float(s.breakdown.total) / n)
        km.append(dist(r, area))
        left_min.append((s.window_until - now).total_seconds() / 60)
        if s.window_until - s.window_from < timedelta(minutes=ST.min_overlap_min):
            impossible += 1
        elif max(now + timedelta(minutes=arrive), s.window_from) > s.window_until:
            late += 1
        else:
            delivered += 1
            portions += n
        used = {m.id: q for m, q in s.items}
        meals = [replace(m, quantity=m.quantity - used.get(m.id, 0)) for m in meals]
    return dict(orders=orders, impossible=impossible, late=late, delivered=delivered, portions=portions,
                cost=stat.mean(cost), km=stat.mean(km), left=stat.mean(left_min),
                gini=gini(list(recent.values())))


if __name__ == "__main__":
    out = {}
    for p in POLICIES:
        rows = [run(p, s) for s in range(EVENINGS)]
        tot = {k: sum(r[k] for r in rows) for k in ("orders", "impossible", "late", "delivered", "portions")}
        out[p] = dict(tot, fail_rate=1 - tot["delivered"] / tot["orders"],
                      impossible_rate=tot["impossible"] / tot["orders"], late_rate=tot["late"] / tot["orders"],
                      **{k: stat.mean(r[k] for r in rows) for k in ("cost", "km", "left", "gini")})
        base = out[p]
        print(f"{p:24s} orders {tot['orders']:6d}  impossible {base['impossible_rate']:6.2%}  late {base['late_rate']:6.2%}"
              f"  delivered {tot['delivered']:6d}  portions {tot['portions']:6d}  EGP/meal {base['cost']:.2f}"
              f"  km {base['km']:.2f}  min left {base['left']:.0f}  gini {base['gini']:.3f}", flush=True)
    Path(__file__).with_name("simulation_results.json").write_text(json.dumps(out, indent=2))
