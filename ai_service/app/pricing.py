"""Price of a multi-restaurant donation (Section 5.15): one payment, one gateway fee.

Each child order pays its meals, its delivery share and its platform share. The gateway fee
is computed once on the sum of the child subtotals, so that after the gateway keeps its
percentage and fixed fee exactly that sum remains, and it is then split across the children.
The backend must use the same rules; ai_service/contract/ holds shared test cases.
"""
from dataclasses import dataclass
from decimal import ROUND_CEILING, ROUND_HALF_UP, Decimal

from .engine import CENT, ONE, Fees


@dataclass(frozen=True)
class ChildPrice:
    restaurant_id: int
    meals_total: Decimal
    delivery_share: Decimal
    platform_share: Decimal
    subtotal: Decimal
    gateway_fee: Decimal   # this child's share of the one gateway fee
    total: Decimal         # what is refunded if this child order fails


@dataclass(frozen=True)
class PlanPrice:
    children: tuple[ChildPrice, ...]
    subtotal: Decimal
    gateway_fee: Decimal
    total: Decimal


def gross_up(subtotal: Decimal, fees: Fees) -> Decimal:
    """The one payment whose gateway fee is covered: ceil((S + c) / (1 - p)) to the piastre."""
    return ((subtotal + fees.gateway_fixed) / (ONE - fees.gateway_rate)).quantize(CENT, ROUND_CEILING)


def price_plan(meals_totals: dict[int, Decimal], fees: Fees,
               delivery_fees: dict[int, Decimal] | None = None) -> PlanPrice:
    """meals_totals: restaurant id -> meals total of that child order (EGP).

    delivery_fees: restaurant id -> delivery fee in EGP (delivery by distance, the backend's
    DeliveryPricing). A restaurant without one pays the delivery percent of its meals total.
    """
    delivery_fees = delivery_fees or {}
    if not meals_totals:
        raise ValueError("a plan needs at least one restaurant")
    parts = []
    for rid, m in sorted(meals_totals.items()):
        m = Decimal(m).quantize(CENT, ROUND_HALF_UP)
        if m <= 0:
            raise ValueError("every child order needs a positive meals total")
        if rid in delivery_fees:
            delivery = Decimal(delivery_fees[rid]).quantize(CENT, ROUND_HALF_UP)
            if delivery < 0:
                raise ValueError("a delivery fee must not be negative")
        else:
            delivery = (m * fees.delivery).quantize(CENT, ROUND_HALF_UP)
        platform = (m * fees.platform).quantize(CENT, ROUND_HALF_UP)
        parts.append((rid, m, delivery, platform, m + delivery + platform))
    subtotal = sum(p[4] for p in parts)
    total = gross_up(subtotal, fees)
    fee = total - subtotal
    shares = {p[0]: (fee * p[4] / subtotal).quantize(CENT, ROUND_HALF_UP) for p in parts}
    # rounding difference goes to the largest child (lowest id on a tie), so the shares add up exactly
    largest = max(parts, key=lambda p: (p[4], -p[0]))[0]
    shares[largest] += fee - sum(shares.values())
    children = tuple(ChildPrice(rid, m, d, f, s, shares[rid], s + shares[rid]) for rid, m, d, f, s in parts)
    return PlanPrice(children, subtotal, fee, total)


def max_subtotal_within(budget: Decimal, fees: Fees) -> Decimal:
    """Largest plan subtotal whose total stays within the budget.

    total = ceil((S + c) / (1 - p)) <= B  <=>  S <= B(1 - p) - c, rounded down to the piastre,
    because S is a whole number of piastres. This is the linear budget constraint of the optimizer.
    """
    limit = Decimal(budget) * (ONE - fees.gateway_rate) - fees.gateway_fixed
    return limit.quantize(CENT, rounding="ROUND_FLOOR")
