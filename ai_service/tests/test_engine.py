"""Run from ai_service:  python -m pytest"""
import dataclasses
import itertools
import math
import random
import time
import unittest
from datetime import datetime, timedelta, timezone
from decimal import ROUND_HALF_UP

from app.engine import (CENT, D, Fees, Meal, Restaurant, Settings, cheapest, eligible, fair_order,
                    haversine_km, largest, meal_urgency, price, recommend)

CAIRO = timezone(timedelta(hours=2))
NOW = datetime(2027, 3, 1, 20, 0, tzinfo=CAIRO)
FEES, ST = Fees(), Settings()


def at(minutes):
    return NOW + timedelta(minutes=minutes)


def meal(i, r, p, q, start=-60, end=165):
    return Meal(i, r, D(p), q, at(start), at(end))


def worked(counts=(10, 10, 10, 7)):
    """Restaurants A, B, C, D of the worked examples (ids 1 to 4)."""
    rest = [Restaurant(1, distance_km=D(2)), Restaurant(2, distance_km=D(6)),
            Restaurant(3, distance_km=D(3)), Restaurant(4, distance_km=D(1))]
    a, b, c, d = counts
    meals = [meal(1, 1, 40, a, end=165), meal(2, 2, 38, b, end=237),
             meal(3, 3, 45, c, end=117), meal(4, 4, 35, d, end=69)]
    return rest, meals


def random_meals(rng, rid, count, base=0):
    out = []
    for i in range(count):
        start = rng.randrange(-120, 240, 15)
        out.append(Meal(base + i, rid, D(rng.randint(400, 9000)) / 100, rng.randint(0, 4),
                        at(start), at(start + rng.randrange(0, 240, 15))))
    return out


def brute(meals, n):
    """Independent check: try every combination of quantities."""
    ms = [m for m in meals if m.quantity > 0 and m.pickup_until > m.pickup_from
          and (m.pickup_until - NOW).total_seconds() >= 45 * 60]
    best = None
    for qs in itertools.product(*[range(m.quantity + 1) for m in ms]):
        if sum(qs) != n:
            continue
        used = [m for m, q in zip(ms, qs) if q]
        start = max([NOW] + [m.pickup_from for m in used])
        if (min(m.pickup_until for m in used) - start).total_seconds() < 15 * 60:
            continue
        total = sum(m.price * q for m, q in zip(ms, qs))
        best = total if best is None else min(best, total)
    return best


class Pricing(unittest.TestCase):
    def test_chapter_numbers(self):
        for m, total in ((400, "457.44"), (380, "434.67"), (450, "514.36"), (245, "280.98"),
                         (405, "463.13"), (675, "770.52")):
            self.assertEqual(price(D(m), FEES).total, D(total))
        b = price(D(400), FEES)
        self.assertEqual((b.delivery_share, b.platform_share, b.gateway_fee),
                         (D("40.00"), D("4.00"), D("13.44")))

    def test_fee_is_fully_covered_and_lines_add_up(self):
        rng = random.Random(1)
        for _ in range(20000):
            fees = Fees(D(rng.randint(0, 30)) / 100, D(rng.randint(0, 500)) / 10000,
                        D(rng.randint(0, 600)) / 10000, D(rng.randint(0, 500)) / 100)
            b = price(D(rng.randint(1, 900000)) / 100, fees)
            charged = (b.total * fees.gateway_rate + fees.gateway_fixed).quantize(CENT, ROUND_HALF_UP)
            self.assertLessEqual(charged, b.gateway_fee)
            self.assertLessEqual(b.gateway_fee - charged, D("0.02"))
            self.assertEqual(b.meals_total + b.delivery_share + b.platform_share + b.gateway_fee, b.total)

    def test_old_rule_was_short(self):
        old_total = D("457.10")
        self.assertEqual((old_total * D("0.025") + 2).quantize(CENT, ROUND_HALF_UP), D("13.43"))

    def test_total_never_decreases_with_meals_total(self):
        last = D(0)
        for c in range(1, 60000, 7):
            t = price(D(c) / 100, FEES).total
            self.assertGreaterEqual(t, last)
            last = t


class SelectionTests(unittest.TestCase):
    def test_matches_brute_force(self):
        rng, hits = random.Random(2), 0
        for _ in range(3000):
            ms = random_meals(rng, 1, rng.randint(1, 5))
            n = rng.randint(1, 6)
            got = cheapest([m for m in ms if eligible(m, NOW, ST)], n, NOW, FEES, ST)
            want = brute(ms, n)
            self.assertEqual(got and got.breakdown.meals_total, want)
            hits += want is not None
        self.assertGreater(hits, 500)

    def test_largest_matches_brute_force(self):
        rng = random.Random(3)
        for _ in range(1500):
            ms = random_meals(rng, 1, rng.randint(1, 4))
            n, budget = rng.randint(1, 6), D(rng.randint(5, 400))
            got = largest([m for m in ms if eligible(m, NOW, ST)], n, budget, NOW, FEES, ST)
            want = max((k for k in range(1, n + 1) if (t := brute(ms, k)) is not None
                        and price(t, FEES).total <= budget), default=0)
            self.assertEqual(got.count if got else 0, want)

    def test_separate_windows_are_never_mixed(self):
        ms = [meal(1, 1, 20, 5, 0, 120), meal(2, 1, 25, 5, 180, 300)]
        self.assertIsNone(cheapest(ms, 10, NOW, FEES, ST))
        self.assertEqual(cheapest(ms, 5, NOW, FEES, ST).items[0][0].id, 1)

    def test_lead_time_boundary(self):
        self.assertFalse(eligible(meal(1, 1, 20, 5, -120, 2), NOW, ST))
        self.assertFalse(eligible(meal(1, 1, 20, 5, -120, 44), NOW, ST))
        self.assertTrue(eligible(meal(1, 1, 20, 5, -120, 45), NOW, ST))

    def test_window_after_midnight(self):
        self.assertTrue(eligible(meal(1, 1, 20, 5, 200, 360), NOW, ST))

    def test_other_time_zone_gives_same_result(self):
        rest, ms = worked()
        utc = NOW.astimezone(timezone.utc)
        a = recommend(500, 10, rest, ms, NOW)
        b = recommend(500, 10, rest, ms, utc)
        self.assertEqual([(o.restaurant.id, o.score) for o in a.offers],
                         [(o.restaurant.id, o.score) for o in b.offers])


class Ranking(unittest.TestCase):
    def test_weights(self):
        w = [round(x, 3) for x in ST.weights(True)]
        self.assertEqual(w, [D("0.769"), D("0.138"), D("0.092")])
        w = [round(x, 3) for x in ST.weights(False)]
        self.assertEqual(w, [D("0.893"), D("0.000"), D("0.107")])
        for flag in (True, False):
            self.assertAlmostEqual(sum(ST.weights(flag)), 1, places=20)

    def test_worked_example(self):
        res = recommend(500, 10, *worked(), NOW)
        self.assertFalse(res.is_fallback)
        self.assertEqual([(o.restaurant.id, round(o.score, 3), o.selection.breakdown.total)
                          for o in res.offers],
                         [(1, D("0.222"), D("457.44")), (2, D("0.174"), D("434.67"))])

    def test_fallback_example(self):
        rest, ms = worked((12, 10, 15, 7))
        res = recommend(500, 15, rest, ms, NOW)
        self.assertTrue(res.is_fallback)
        self.assertEqual([(o.restaurant.id, o.selection.count, o.selection.breakdown.total,
                           o.budget_for_all) for o in res.offers],
                         [(1, 10, D("457.44"), None), (2, 10, D("434.67"), None),
                          (3, 9, D("463.13"), D("770.52")), (4, 7, D("280.98"), None)])
        self.assertTrue(all(o.is_partial for o in res.offers))

    def test_score_equals_adjusted_cost_order(self):
        """Score order = order of T - 0.18 B P - 0.12 B U."""
        rng = random.Random(4)
        for _ in range(500):
            rest = [Restaurant(i, distance_km=D(rng.randint(0, 150)) / 10) for i in range(1, 7)]
            ms = [meal(i, i, rng.randint(20, 45), 10, end=rng.randint(45, 400)) for i in range(1, 7)]
            res = recommend(600, 10, rest, ms, NOW, st=Settings(tie_epsilon=D("0")), area=None)
            cost = [o.selection.breakdown.total - 600 * (D("0.18") * o.area_value
                    + D("0.12") * o.urgency_value) for o in res.offers]
            self.assertTrue(all(b - a > D("-0.01") for a, b in zip(cost, cost[1:])))

    def test_third_restaurant_does_not_change_pair(self):
        rest, ms = worked()
        base = {o.restaurant.id: o.score for o in recommend(500, 10, rest, ms, NOW).offers}
        more = recommend(500, 10, rest + [Restaurant(9, distance_km=D(40))],
                         ms + [meal(9, 9, 39, 10)], NOW)
        for o in more.offers:
            if o.restaurant.id in base:
                self.assertEqual(o.score, base[o.restaurant.id])

    def test_area_value_is_never_negative(self):
        for km in (10, 11, 400):
            res = recommend(500, 10, [Restaurant(1, distance_km=D(km))], [meal(1, 1, 40, 10)], NOW)
            self.assertEqual(res.offers[0].area_value, 0)

    def test_fair_order_bound_and_cycle(self):
        class O:
            pass

        def offer(i, score, recent):
            o = O()
            o.score, o.restaurant = D(score), Restaurant(i, recent_orders=recent)
            o.selection = O()
            o.selection.breakdown = price(D(100), FEES)
            return o
        xs = [offer(1, "0.500", 9), offer(2, "0.485", 5), offer(3, "0.470", 1)]
        orders = {tuple(o.restaurant.id for o in fair_order(list(p), D("0.02")))
                  for p in itertools.permutations(xs)}
        self.assertEqual(orders, {(2, 1, 3)})
        rng = random.Random(5)
        for _ in range(2000):
            os_ = [offer(i, str(rng.randint(0, 1000) / 1000), rng.randint(0, 9)) for i in range(8)]
            out = fair_order(os_, D("0.02"))
            self.assertEqual(len({id(o) for o in out}), 8)
            for a, b in itertools.combinations(out, 2):
                self.assertLess(b.score - a.score, D("0.02"))

    def test_urgency(self):
        self.assertEqual(meal_urgency(meal(1, 1, 5, 1, -60, 45), NOW, ST), 1)
        self.assertEqual(meal_urgency(meal(1, 1, 5, 1, -60, 285), NOW, ST), 0)
        long, short = meal(1, 1, 5, 1, -600, 60), meal(2, 1, 5, 1, 0, 60)
        self.assertEqual(meal_urgency(long, NOW, ST), meal_urgency(short, NOW, ST))

    def test_sensitivity_to_savings_range(self):
        for s in ("0.20", "0.25", "0.30", "0.40", "0.50"):
            res = recommend(500, 10, *worked(), NOW, st=Settings(savings_range=D(s)))
            self.assertEqual(res.offers[0].restaurant.id, 1)
        res = recommend(500, 10, *worked(), NOW, st=Settings(savings_range=D("0.10")))
        self.assertEqual(res.offers[0].restaurant.id, 2)


class Whole(unittest.TestCase):
    def test_random_requests(self):
        rng, kinds = random.Random(6), {"full": 0, "fallback": 0, "empty": 0}
        for _ in range(3000):
            rest = [Restaurant(i, D("30.0") + D(rng.randint(0, 900)) / 10000,
                               D("31.2") + D(rng.randint(0, 900)) / 10000, rng.randint(0, 30))
                    for i in range(1, rng.randint(2, 8))]
            ms = [m for r in rest for m in random_meals(rng, r.id, rng.randint(0, 4), r.id * 100)]
            n, budget = rng.randint(1, 8), D(rng.randint(1000, 60000)) / 100
            area = rng.choice([None, (D("30.05"), D("31.25"))])
            res = recommend(budget, n, rest, ms, NOW, area=area)
            kinds["empty" if not res.offers else "fallback" if res.is_fallback else "full"] += 1
            self.assertLessEqual(len(res.offers), 5)
            for o in res.offers:
                self.assertLessEqual(o.selection.breakdown.total, budget)
                self.assertEqual(o.selection.count < n, o.is_partial)
                if not res.is_fallback:
                    self.assertEqual(o.selection.count, n)
                s = o.selection
                self.assertGreaterEqual(s.window_until - s.window_from, timedelta(minutes=15))
                self.assertGreaterEqual(s.window_until - NOW, timedelta(minutes=45))
                for m, q in s.items:
                    self.assertTrue(1 <= q <= m.quantity and m.restaurant_id == o.restaurant.id)
                self.assertTrue(0 <= o.score <= 1)
            if not res.offers and res.minimum_budget is not None:
                self.assertGreater(res.minimum_budget, budget)
                self.assertTrue(recommend(res.minimum_budget, 1, rest, ms, NOW).offers)
            same = recommend(budget, n, rest[::-1], ms[::-1], NOW, area=area)
            self.assertEqual([(o.restaurant.id, o.score) for o in res.offers],
                             [(o.restaurant.id, o.score) for o in same.offers])
        self.assertTrue(all(v > 50 for v in kinds.values()), kinds)

    def test_bad_input(self):
        for b, n in ((0, 1), (-5, 1), (10, 0), (10, 101)):
            with self.assertRaises(ValueError):
                recommend(b, n, [], [], NOW)
        with self.assertRaises(ValueError):
            recommend(10, 1, [], [], datetime(2027, 1, 1))
        with self.assertRaises(ValueError):
            Fees(gateway_rate=D(1))

    def test_bad_settings(self):
        for bad in ({"savings_range": D(0)}, {"area_radius_km": D(0)}, {"urgency_horizon_min": 0},
                    {"swing_cost": D(0)}, {"tie_epsilon": D(-1)}, {"top_k": 0}, {"min_lead_min": -1}):
            with self.assertRaises(ValueError):
                Settings(**bad)

    def test_nothing_available(self):
        res = recommend(500, 10, [], [], NOW)
        self.assertEqual((res.offers, res.minimum_budget), ([], None))

    def test_budget_exactly_equal_to_total(self):
        rest, ms = worked()
        res = recommend("457.44", 10, rest[:1], ms, NOW)
        self.assertEqual((len(res.offers), res.is_fallback), (1, False))
        self.assertTrue(recommend("457.43", 10, rest[:1], ms, NOW).is_fallback)

    def test_delivery_fee_replaces_the_percent(self):
        rest, ms = worked()
        far = dataclasses.replace(rest[0], delivery_fee=D(80))
        o = recommend(500, 10, [far], ms, NOW).offers[0]
        self.assertEqual(o.selection.breakdown.delivery_share, D("80.00"))
        self.assertEqual(o.selection.breakdown.total, price(D(400), FEES, D(80)).total)
        self.assertLessEqual(o.selection.breakdown.total, D(500))
        # A fee that takes the full order over the budget leaves a smaller offer, never one above the budget.
        o = recommend("457.44", 10, [far], ms, NOW)
        self.assertTrue(o.is_fallback)
        self.assertLessEqual(o.offers[0].selection.breakdown.total, D("457.44"))

    def test_haversine_known_distance(self):
        # One degree of latitude on a sphere of radius 6371 km.
        self.assertEqual(haversine_km(30, 31, 31, 31), D(round(math.pi * 6371 / 180, 3)))
        self.assertEqual(haversine_km(30, 31, 30, 31), 0)

    def test_speed_200_restaurants(self):
        rng = random.Random(7)
        rest = [Restaurant(i, D(30), D(31), 0) for i in range(200)]
        ms = [m for r in rest for m in random_meals(rng, r.id, 10, r.id * 100)]
        runs = []
        for _ in range(20):
            t = time.perf_counter()
            recommend(5000, 20, rest, ms, NOW, area=(D(30), D(31)))
            runs.append(time.perf_counter() - t)
        print(f"\n200 restaurants, 2000 meals: worst of 20 = {max(runs) * 1000:.0f} ms")
        self.assertLess(max(runs), 0.5)


if __name__ == "__main__":
    unittest.main()
