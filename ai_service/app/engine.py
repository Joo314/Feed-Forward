"""Feed Forward - recommendation logic (Chapter 5).

Standard library only. Every number in Chapter 5 comes from this file. Money is Decimal, never float.
"""
from __future__ import annotations

import math
from dataclasses import dataclass, field
from datetime import datetime, timedelta
from decimal import ROUND_CEILING, ROUND_HALF_UP, Decimal

CENT = Decimal("0.01")
ONE = Decimal(1)
ZERO = Decimal(0)


def D(value) -> Decimal:
    return value if isinstance(value, Decimal) else Decimal(str(value))


# ---------------------------------------------------------------- settings
@dataclass(frozen=True)
class Fees:
    delivery: Decimal = D("0.10")        # d
    platform: Decimal = D("0.01")        # f
    gateway_rate: Decimal = D("0.025")   # p (effective, VAT included)
    gateway_fixed: Decimal = D("2.00")   # c (effective, VAT included)

    def __post_init__(self):
        for name in ("delivery", "platform", "gateway_rate"):
            if not ZERO <= getattr(self, name) < ONE:
                raise ValueError(f"{name} must be in [0, 1)")
        if self.gateway_fixed < 0:
            raise ValueError("gateway_fixed must not be negative")


@dataclass(frozen=True)
class Settings:
    swing_cost: Decimal = D("0.5")       # AHP weights (Table 5.3)
    swing_area: Decimal = D("0.3")
    swing_urgency: Decimal = D("0.2")
    savings_range: Decimal = D("0.30")   # s: cost swing = this share of the budget
    area_radius_km: Decimal = D("10")    # R
    min_lead_min: int = 45               # L: minutes left until the pickup deadline
    min_overlap_min: int = 15            # W: shared pickup window of one order
    urgency_horizon_min: int = 240       # H
    tie_epsilon: Decimal = D("0.02")
    top_k: int = 5

    def __post_init__(self):
        if min(self.swing_cost, self.swing_area, self.swing_urgency) < 0 or self.swing_cost == 0:
            raise ValueError("swing weights must not be negative and cost must be above 0")
        if self.savings_range <= 0 or self.area_radius_km <= 0 or self.urgency_horizon_min <= 0:
            raise ValueError("ranges must be above 0")
        if self.min_lead_min < 0 or self.min_overlap_min < 0 or self.tie_epsilon < 0:
            raise ValueError("limits must not be negative")
        if self.top_k < 1:
            raise ValueError("top_k must be at least 1")

    def weights(self, has_area: bool) -> tuple[Decimal, Decimal, Decimal]:
        """Range-adjusted weights that add up to 1."""
        cost = self.swing_cost / self.savings_range
        area = self.swing_area if has_area else ZERO
        urgency = self.swing_urgency
        total = cost + area + urgency
        return cost / total, area / total, urgency / total


# -------------------------------------------------------------------- data
@dataclass(frozen=True)
class Meal:
    id: int
    restaurant_id: int
    price: Decimal
    quantity: int
    pickup_from: datetime
    pickup_until: datetime


@dataclass(frozen=True)
class Restaurant:
    id: int
    latitude: Decimal | None = None
    longitude: Decimal | None = None
    recent_orders: int = 0               # orders in the last seven days
    distance_km: Decimal | None = None   # only for worked examples
    delivery_fee: Decimal | None = None  # EGP, delivery by distance; without it the delivery percent applies


@dataclass(frozen=True)
class Breakdown:
    meals_total: Decimal
    delivery_share: Decimal
    platform_share: Decimal
    gateway_fee: Decimal
    total: Decimal


@dataclass(frozen=True)
class Selection:
    items: tuple[tuple[Meal, int], ...]
    window_from: datetime
    window_until: datetime
    breakdown: Breakdown

    @property
    def count(self) -> int:
        return sum(q for _, q in self.items)


@dataclass
class Offer:
    restaurant: Restaurant
    selection: Selection
    cost_value: Decimal
    area_value: Decimal | None
    urgency_value: Decimal
    score: Decimal
    is_partial: bool
    distance_km: Decimal | None
    budget_for_all: Decimal | None = None
    position: int = 0


@dataclass
class Result:
    offers: list[Offer] = field(default_factory=list)
    is_fallback: bool = False
    minimum_budget: Decimal | None = None
    skipped_meals: list[int] = field(default_factory=list)


# ------------------------------------------------------------------- price
def price(meals_total: Decimal, fees: Fees, delivery_fee: Decimal | None = None) -> Breakdown:
    """Total that fully covers the gateway fee charged on the total itself.

    delivery_fee: the restaurant's delivery fee in EGP (points x point value); None = the delivery percent.
    """
    m = D(meals_total).quantize(CENT, ROUND_HALF_UP)
    delivery = (m * fees.delivery if delivery_fee is None else D(delivery_fee)).quantize(CENT, ROUND_HALF_UP)
    platform = (m * fees.platform).quantize(CENT, ROUND_HALF_UP)
    subtotal = m + delivery + platform
    total = ((subtotal + fees.gateway_fixed) / (ONE - fees.gateway_rate)).quantize(
        CENT, ROUND_CEILING
    )
    return Breakdown(m, delivery, platform, total - subtotal, total)


# ---------------------------------------------------------------- distance
def haversine_km(lat1, lon1, lat2, lon2) -> Decimal:
    p1, p2 = math.radians(float(lat1)), math.radians(float(lat2))
    dp, dl = p2 - p1, math.radians(float(lon2) - float(lon1))
    a = math.sin(dp / 2) ** 2 + math.cos(p1) * math.cos(p2) * math.sin(dl / 2) ** 2
    return D(round(2 * 6371 * math.asin(min(1.0, math.sqrt(a))), 3))


# --------------------------------------------------------------- selection
def eligible(meal: Meal, now: datetime, st: Settings) -> bool:
    if meal.quantity <= 0 or meal.price <= 0 or meal.pickup_until <= meal.pickup_from:
        return False
    if meal.pickup_until - now < timedelta(minutes=st.min_lead_min):
        return False
    start = max(now, meal.pickup_from)
    return meal.pickup_until - start >= timedelta(minutes=st.min_overlap_min)


def _groups(meals: list[Meal], now: datetime, st: Settings):
    """Every maximal group of meals that can share one pickup.

    A set of meals shares a window of at least W iff all of them are open from
    t to t + W, where t is the latest opening time in the set. So it is enough
    to test each distinct opening time as t.
    """
    overlap = timedelta(minutes=st.min_overlap_min)
    for t in sorted({max(now, m.pickup_from) for m in meals}):
        group = [m for m in meals if max(now, m.pickup_from) <= t and m.pickup_until >= t + overlap]
        if group:
            yield sorted(group, key=lambda m: (m.price, m.pickup_until, m.id))


def _take(group: list[Meal], n: int, now: datetime, fees: Fees,
          delivery_fee: Decimal | None = None) -> Selection | None:
    items, left = [], n
    for meal in group:
        q = min(left, meal.quantity)
        if q:
            items.append((meal, q))
            left -= q
        if not left:
            break
    if left:
        return None
    total = sum((m.price * q for m, q in items), ZERO)
    return Selection(
        tuple(items),
        max(max(now, m.pickup_from) for m, _ in items),
        min(m.pickup_until for m, _ in items),
        price(total, fees, delivery_fee),
    )


def cheapest(meals: list[Meal], n: int, now: datetime, fees: Fees, st: Settings,
             delivery_fee: Decimal | None = None) -> Selection | None:
    """Cheapest n portions that can be collected in one pickup."""
    found = [s for g in _groups(meals, now, st) if (s := _take(g, n, now, fees, delivery_fee))]
    return min(found, key=lambda s: _selection_key(s, now, st), default=None)


def largest(meals, n_max, budget, now, fees, st, delivery_fee=None) -> Selection | None:
    """Most portions (at most n_max) that the budget can buy in one pickup."""
    best = None
    for group in _groups(meals, now, st):
        top = min(n_max, sum(m.quantity for m in group))
        for n in range(top, 0, -1):
            s = _take(group, n, now, fees, delivery_fee)
            if s.breakdown.total <= budget:
                key = (-n,) + _selection_key(s, now, st)
                if best is None or key < best[0]:
                    best = (key, s)
                break
    return best[1] if best else None


def _selection_key(s: Selection, now, st):
    return (s.breakdown.total, -urgency(s, now, st), s.window_from, tuple(m.id for m, _ in s.items))


# ----------------------------------------------------------------- scoring
def meal_urgency(meal: Meal, now: datetime, st: Settings) -> Decimal:
    """1 when only the lead time is left, 0 when L + H minutes or more are left."""
    left = D((meal.pickup_until - now).total_seconds()) / 60
    u = ONE - (left - st.min_lead_min) / D(st.urgency_horizon_min)
    return max(ZERO, min(ONE, u))


def urgency(s: Selection, now: datetime, st: Settings) -> Decimal:
    return sum((meal_urgency(m, now, st) * q for m, q in s.items), ZERO) / s.count


def make_offer(r: Restaurant, s: Selection, budget, n, area, now, st) -> Offer:
    distance = r.distance_km
    if distance is None and area is not None:
        distance = haversine_km(area[0], area[1], r.latitude, r.longitude)
    area_value = None if distance is None else max(ZERO, ONE - distance / st.area_radius_km)
    wc, wa, wu = st.weights(area_value is not None)
    cost_value = ONE - s.breakdown.total / budget
    u = urgency(s, now, st)
    score = wc * cost_value + wa * (area_value or ZERO) + wu * u
    return Offer(r, s, cost_value, area_value, u, score.quantize(D("0.000001")), s.count < n, distance)


def _quality_key(o: Offer):
    return (-o.score, o.selection.breakdown.total, o.restaurant.id)


def fair_order(offers: list[Offer], eps: Decimal) -> list[Offer]:
    """Leader groups: no offer moves above one that is eps or more better."""
    rest, out = sorted(offers, key=_quality_key), []
    while rest:
        leader = rest[0].score
        group = [o for o in rest if o is rest[0] or leader - o.score < eps]
        rest = rest[len(group):]
        out += sorted(group, key=lambda o: (o.restaurant.recent_orders,) + _quality_key(o))
    return out


# --------------------------------------------------------------- main call
def recommend(budget, n: int, restaurants: list[Restaurant], meals: list[Meal], now: datetime,
              fees: Fees = Fees(), st: Settings = Settings(), area=None) -> Result:
    budget = D(budget)
    if budget <= 0:
        raise ValueError("budget must be above 0")
    if not 1 <= n <= 100:
        raise ValueError("mealsCount must be from 1 to 100")
    if now.tzinfo is None:
        raise ValueError("now must carry a time zone")

    known = {r.id for r in restaurants}
    ok = [m for m in meals if m.restaurant_id in known and eligible(m, now, st)]
    res = Result(skipped_meals=sorted({m.id for m in meals} - {m.id for m in ok}))
    by_rest = {r.id: [m for m in ok if m.restaurant_id == r.id] for r in restaurants}
    full = {r.id: cheapest(by_rest[r.id], n, now, fees, st, r.delivery_fee) for r in restaurants}

    feasible = [make_offer(r, s, budget, n, area, now, st) for r in restaurants
                if (s := full[r.id]) and s.breakdown.total <= budget]
    if feasible:
        res.offers = fair_order(feasible, st.tie_epsilon)
    else:
        res.is_fallback = True
        partial = []
        for r in restaurants:
            s = largest(by_rest[r.id], n, budget, now, fees, st, r.delivery_fee)
            if s:
                o = make_offer(r, s, budget, n, area, now, st)
                o.budget_for_all = full[r.id].breakdown.total if full[r.id] else None
                partial.append(o)
        for count in sorted({o.selection.count for o in partial}, reverse=True):
            res.offers += fair_order([o for o in partial if o.selection.count == count], st.tie_epsilon)
        if not partial:
            ones = [s.breakdown.total for r in restaurants
                    if (s := cheapest(by_rest[r.id], 1, now, fees, st, r.delivery_fee))]
            res.minimum_budget = min(ones, default=None)
    res.offers = res.offers[: st.top_k]
    for i, o in enumerate(res.offers, 1):
        o.position = i
    return res
