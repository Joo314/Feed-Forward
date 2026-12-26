"""Multi-restaurant donation optimizer (Section 5.15, FR-29): CP-SAT from Google OR-Tools.

Money is in whole piastres inside the model, so every constraint is exact integer arithmetic.

Variables (per eligible meal m of restaurant r):
    x_m  portions taken, 0 <= x_m <= min(q_m, N)
    y_r  1 when restaurant r is used
    g_rk 1 when restaurant r is collected in pickup group k (sum_k g_rk = y_r)
Constraints:
    x_m <= min(q_m, N) * sum of g_rk over the groups k that contain m   (one shared pickup per child)
    y_r <= sum_m x_m                                                    (a used restaurant gets meals)
    sum_r y_r <= K                                                      (most restaurants per donation)
    sum_m x_m <= N
    child subtotal_r = M_r + delivery_r + platform_r, with the shares rounded half up to the piastre
    sum_r subtotal_r <= floor(B(1 - p) - c)   <=>   the one gateway-inclusive total <= B
Objective, lexicographic (each stage fixes the value of the one before):
    1. most meals (exactly N when possible)       2. lowest total
    3. fewest restaurants                          4. most urgent meals first (least time left)

The single-restaurant greedy plan is the solver's starting point and the answer when the time limit
leaves no better one, so the optimizer is never worse than one restaurant. Each stage gets a share of
the time limit; a stage cut by the limit makes the answer FEASIBLE instead of OPTIMAL.
The plan is priced again with app/pricing.py, the same formula the backend uses.
"""
from __future__ import annotations

import time
from dataclasses import dataclass, field
from datetime import datetime
from decimal import Decimal

from ortools.sat.python import cp_model

from . import engine as e
from .pricing import PlanPrice, gross_up, max_subtotal_within, price_plan

OPTIMIZER_VERSION = "optimize-1.0.0"
HUNDRED = Decimal(100)


@dataclass(frozen=True)
class PlanFees:
    platform_percent: Decimal         # e.g. 1 = 1 %, two decimals at most
    gateway_percent: Decimal          # e.g. 2.75
    gateway_fixed: Decimal            # EGP
    delivery_percent: Decimal = Decimal(0)   # used only for restaurants without a delivery fee


@dataclass(frozen=True)
class Child:
    restaurant_id: int
    items: tuple[tuple[e.Meal, int], ...]
    pickup_from: datetime
    pickup_until: datetime


@dataclass
class Plan:
    status: str                       # OPTIMAL, FEASIBLE or NO_PLAN
    requested: int
    children: list[Child] = field(default_factory=list)
    price: PlanPrice | None = None
    shortfall: str | None = None      # BUDGET or NOT_ENOUGH_MEALS when fewer than N meals
    budget_needed: Decimal | None = None   # lowest total for all N meals, when the budget is short
    skipped_meals: list[int] = field(default_factory=list)

    @property
    def count(self) -> int:
        return sum(q for c in self.children for _, q in c.items)


def _piastres(value: Decimal) -> int:
    v = Decimal(value) * HUNDRED
    if v != v.to_integral_value():
        raise ValueError("amounts must have at most two decimals")
    return int(v)


def _basis_points(percent: Decimal) -> int:
    """1.25 % -> 125, so the share is M * bp / 10000 piastres."""
    return _piastres(percent)


def fees_for_pricing(fees: PlanFees) -> e.Fees:
    return e.Fees(fees.delivery_percent / HUNDRED, fees.platform_percent / HUNDRED,
                  fees.gateway_percent / HUNDRED, fees.gateway_fixed)


class _Model:
    def __init__(self, meals, groups, delivery_fees, fees, n, max_restaurants, subtotal_cap):
        m = self.m = cp_model.CpModel()
        self.meals = meals
        self.variables = []
        self.x = {meal.id: self._int(0, min(meal.quantity, n), f"x{meal.id}") for meal in meals}
        self.y, self.g, subtotals = {}, {}, []
        d_bp, f_bp = _basis_points(fees.delivery_percent), _basis_points(fees.platform_percent)
        for rid, rgroups in groups.items():
            own = [meal for meal in meals if meal.restaurant_id == rid]
            y = self.y[rid] = self._int(0, 1, f"y{rid}")
            g = self.g[rid] = [self._int(0, 1, f"g{rid}_{k}") for k in range(len(rgroups))]
            m.add(sum(g) == y)
            for meal in own:
                inside = [g[k] for k, grp in enumerate(rgroups) if meal.id in grp]
                m.add(self.x[meal.id] <= min(meal.quantity, n) * sum(inside))
            m.add(y <= sum(self.x[meal.id] for meal in own))
            meals_total = sum(_piastres(meal.price) * self.x[meal.id] for meal in own)
            top = sum(_piastres(meal.price) * min(meal.quantity, n) for meal in own)
            platform = self._share(meals_total, f_bp, top, f"p{rid}")
            if rid in delivery_fees:
                delivery = _piastres(delivery_fees[rid]) * y
            else:
                delivery = self._share(meals_total, d_bp, top, f"d{rid}")
            subtotals.append(meals_total + delivery + platform)
        self.count = sum(self.x.values())
        self.subtotal = sum(subtotals)
        self.used = sum(self.y.values())
        m.add(self.used <= max_restaurants)
        m.add(self.count <= n)
        if subtotal_cap is not None:
            m.add(self.subtotal <= subtotal_cap)

    def _int(self, low, high, name):
        var = self.m.new_int_var(low, high, name)
        self.variables.append(var)
        return var

    def _share(self, meals_total, bp, top, name):
        """round_half_up(M * bp / 10000) as an exact integer: 10000 s <= M bp + 5000 <= 10000 s + 9999."""
        if bp == 0:
            return 0
        s = self._int(0, (top * bp + 5000) // 10000, name)
        self.m.add(10000 * s <= meals_total * bp + 5000)
        self.m.add(10000 * s + 9999 >= meals_total * bp + 5000)
        return s


def _solve(model: _Model, objective, maximize: bool, stop: float, hint=None):
    """Returns (values of every variable, objective value, status);
    status is OPTIMAL, FEASIBLE, INFEASIBLE or TIMEOUT, and the values are None without a solution."""
    left = stop - time.monotonic()
    if left <= 0.005:
        return None, None, "TIMEOUT"
    if maximize:
        model.m.maximize(objective)
    else:
        model.m.minimize(objective)
    model.m.clear_hints()
    for var, val in (hint or {}).items():
        model.m.add_hint(var, val)
    solver = cp_model.CpSolver()
    solver.parameters.max_time_in_seconds = left
    solver.parameters.num_workers = 8
    status = solver.solve(model.m)
    if status in (cp_model.OPTIMAL, cp_model.FEASIBLE):
        return ({v: solver.value(v) for v in model.variables}, solver.value(objective),
                "OPTIMAL" if status == cp_model.OPTIMAL else "FEASIBLE")
    return None, None, "INFEASIBLE" if status == cp_model.INFEASIBLE else "TIMEOUT"


def _greedy(usable, groups, delivery_fees, pricing_fees, n, budget):
    """Single-restaurant greedy plan: one pickup group, cheapest portions first, as many as the budget buys.
    It is the starting point of the solver and the answer when the solver finds nothing in time,
    so the optimizer is never worse than one restaurant. Returns (restaurant id, group index, take) or None."""
    by_id = {meal.id: meal for meal in usable}
    best = None
    for rid, rgroups in groups.items():
        fee = {rid: delivery_fees[rid]} if rid in delivery_fees else {}
        for k, grp in enumerate(rgroups):
            units = []
            for meal in sorted((by_id[mid] for mid in grp), key=lambda m: (m.price, m.pickup_until, m.id)):
                units += [meal] * min(meal.quantity, n - len(units))
                if len(units) == n:
                    break
            prefix = [Decimal(0)]
            for meal in units:
                prefix.append(prefix[-1] + meal.price)
            lo, hi = 0, len(units)            # the total grows with the number of cheapest portions
            while lo < hi:
                mid = (lo + hi + 1) // 2
                if price_plan({rid: prefix[mid]}, pricing_fees, fee).total <= budget:
                    lo = mid
                else:
                    hi = mid - 1
            if lo:
                total = price_plan({rid: prefix[lo]}, pricing_fees, fee).total
                if best is None or (-lo, total) < best[0]:
                    take = {}
                    for meal in units[:lo]:
                        take[meal.id] = take.get(meal.id, 0) + 1
                    best = ((-lo, total), rid, k, take)
    return None if best is None else best[1:]


# share of the time limit for each stage; 10 % is kept for building the model and pricing the plan
STAGE_SHARES = (0.40, 0.25, 0.10, 0.10)
SHORTFALL_SHARE = 0.15


def optimize(meals: list[e.Meal], n: int, budget: Decimal, fees: PlanFees, now: datetime,
             settings: e.Settings, max_restaurants: int = 3, time_limit_ms: int = 2000,
             delivery_fees: dict[int, Decimal] | None = None) -> Plan:
    """Best plan for N meals within the budget B; see the module docstring."""
    if n < 1 or budget <= 0 or max_restaurants < 1 or time_limit_ms <= 0:
        raise ValueError("mealsCount, budget, maxRestaurants and timeLimitMs must be above 0")
    start = time.monotonic()
    limit = time_limit_ms / 1000
    deadline = start + 0.9 * limit
    delivery_fees = dict(delivery_fees or {})
    usable = [meal for meal in meals if e.eligible(meal, now, settings)]
    skipped = sorted(meal.id for meal in meals if meal not in usable)
    groups: dict[int, list[frozenset[int]]] = {}
    for rid in sorted({meal.restaurant_id for meal in usable}):
        own = [meal for meal in usable if meal.restaurant_id == rid]
        found = {frozenset(meal.id for meal in grp) for grp in e._groups(own, now, settings)}
        groups[rid] = sorted((grp for grp in found if not any(grp < other for other in found)), key=sorted)
    pricing_fees = fees_for_pricing(fees)
    cap = _piastres(max_subtotal_within(budget, pricing_fees))
    plan = Plan("NO_PLAN", n, skipped_meals=skipped)
    if not usable:
        plan.shortfall = "NOT_ENOUGH_MEALS"
        return plan

    take: dict[int, int] = {}
    exact = True
    if cap > 0:
        model = _Model(usable, groups, delivery_fees, fees, n, max_restaurants, cap)
        left_minutes = {meal.id: int((meal.pickup_until - now).total_seconds() // 60) for meal in usable}
        urgency = sum(left_minutes[mid] * x for mid, x in model.x.items())
        greedy = _greedy(usable, groups, delivery_fees, pricing_fees, n, budget)
        hint = None
        if greedy:
            g_rid, g_k, g_take = greedy
            take = dict(g_take)
            hint = {x: g_take.get(mid, 0) for mid, x in model.x.items()}
            hint.update({y: int(rid == g_rid) for rid, y in model.y.items()})
            hint.update({g: int(rid == g_rid and k == g_k) for rid, gs in model.g.items() for k, g in enumerate(gs)})
        stages = ((model.count, True), (model.subtotal, False), (model.used, False), (urgency, False))
        for (objective, maximize), share in zip(stages, STAGE_SHARES):
            values, value, status = _solve(model, objective, maximize,
                                           min(deadline, time.monotonic() + share * limit), hint)
            if values is None:
                exact = False   # out of time (the greedy plan, or the last stage's plan, stays)
                break
            hint = values
            take = {mid: values[x] for mid, x in model.x.items()}
            if status == "OPTIMAL":
                model.m.add(objective == value)
            else:
                exact = False
                break   # out of time: keep the best plan found so far

    by_id = {meal.id: meal for meal in usable}
    for rid in groups:
        items = tuple((by_id[mid], q) for mid, q in sorted(take.items()) if q and by_id[mid].restaurant_id == rid)
        if items:
            plan.children.append(Child(
                rid, items,
                max(max(now, meal.pickup_from) for meal, _ in items),
                min(meal.pickup_until for meal, _ in items)))
    if plan.children:
        plan.status = "OPTIMAL" if exact else "FEASIBLE"
        totals = {c.restaurant_id: sum((meal.price * q for meal, q in c.items), Decimal(0)) for c in plan.children}
        plan.price = price_plan(totals, pricing_fees,
                                {rid: fee for rid, fee in delivery_fees.items() if rid in totals})
        if plan.price.total > budget:
            raise AssertionError("budget constraint broken")
    if plan.count < n:
        stop = min(start + limit * 0.95, time.monotonic() + SHORTFALL_SHARE * limit)
        plan.shortfall, plan.budget_needed = _shortfall(usable, groups, delivery_fees, fees, n, max_restaurants,
                                                        pricing_fees, stop)
    return plan


def _shortfall(usable, groups, delivery_fees, fees, n, max_restaurants, pricing_fees, deadline):
    """Why fewer than N meals: (NOT_ENOUGH_MEALS, None) when no plan of N meals exists at any budget,
    else (BUDGET, lowest total for N meals). None where the time limit stopped the proof."""
    model = _Model(usable, groups, delivery_fees, fees, n, max_restaurants, None)
    model.m.add(model.count == n)
    values, subtotal, status = _solve(model, model.subtotal, False, deadline)
    if status == "INFEASIBLE":
        return "NOT_ENOUGH_MEALS", None
    if status == "TIMEOUT":
        return None, None
    if status == "FEASIBLE":
        return "BUDGET", None
    return "BUDGET", gross_up(Decimal(subtotal) / HUNDRED, pricing_fees)
