"""JSON contract of the AI service (Table 5.6)."""
from decimal import Decimal
from typing import Annotated, Literal

from pydantic import AwareDatetime, BaseModel, ConfigDict, Field, PlainSerializer, model_validator

# Decimal inside, plain JSON number outside.
Number = Annotated[Decimal, PlainSerializer(float, return_type=float, when_used="json")]
Lat = Annotated[Decimal, Field(ge=-90, le=90)]
Lon = Annotated[Decimal, Field(ge=-180, le=180)]
Percent = Annotated[Decimal, Field(ge=0, lt=100)]
Weight = Annotated[Decimal, Field(ge=0, le=1)]


class Strict(BaseModel):
    # An unknown field is an integration mistake, so it is refused, not ignored.
    model_config = ConfigDict(extra="forbid")


class RestaurantIn(Strict):
    restaurantId: int
    latitude: Lat | None = None
    longitude: Lon | None = None
    recentOrders7d: int = Field(0, ge=0)
    # delivery by distance from the backend (points x point value); without it, deliveryPercent applies
    deliveryFee: Annotated[Decimal, Field(ge=0, max_digits=10, decimal_places=2)] | None = None


class MealIn(Strict):
    # Values are not limited here: one bad meal is skipped, it does not stop the request.
    mealId: int
    restaurantId: int
    price: Annotated[Decimal, Field(max_digits=10, decimal_places=2)]
    quantity: int
    pickupFrom: AwareDatetime
    pickupUntil: AwareDatetime


class FeesIn(Strict):
    deliveryPercent: Percent
    platformPercent: Percent
    gatewayPercent: Percent
    gatewayFixed: Annotated[Decimal, Field(ge=0, max_digits=10, decimal_places=2)]


class SettingsIn(Strict):
    swingCost: Annotated[Decimal, Field(gt=0, le=1)] = Decimal("0.5")
    swingArea: Weight = Decimal("0.3")
    swingUrgency: Weight = Decimal("0.2")
    savingsRange: Annotated[Decimal, Field(gt=0, le=1)] = Decimal("0.30")
    areaRadiusKm: Annotated[Decimal, Field(gt=0, le=1000)] = Decimal("10")
    minLeadMinutes: int = Field(45, ge=0, le=1440)
    minOverlapMinutes: int = Field(15, ge=0, le=1440)
    urgencyHorizonMinutes: int = Field(240, gt=0, le=10080)
    tieEpsilon: Weight = Decimal("0.02")
    topK: int = Field(5, ge=1, le=50)


class RecommendationRequest(Strict):
    requestId: str = Field(min_length=1, max_length=64)
    requestedAt: AwareDatetime
    budget: Annotated[Decimal, Field(gt=0, max_digits=10, decimal_places=2)]
    mealsCount: int = Field(ge=1, le=100)
    areaLatitude: Lat | None = None
    areaLongitude: Lon | None = None
    restaurants: list[RestaurantIn] = Field(max_length=2000)
    meals: list[MealIn] = Field(max_length=20000)
    fees: FeesIn
    settings: SettingsIn = SettingsIn()

    @model_validator(mode="after")
    def check(self):
        if (self.areaLatitude is None) != (self.areaLongitude is None):
            raise ValueError("areaLatitude and areaLongitude must be sent together")
        for name, ids in (("restaurantId", [r.restaurantId for r in self.restaurants]),
                          ("mealId", [m.mealId for m in self.meals])):
            if len(ids) != len(set(ids)):
                raise ValueError(f"{name} must be unique")
        if self.areaLatitude is not None and any(
                r.latitude is None or r.longitude is None for r in self.restaurants):
            raise ValueError("every restaurant needs a location when an area is chosen")
        return self


class ItemOut(BaseModel):
    mealId: int
    quantity: int


class OfferOut(BaseModel):
    position: int
    restaurantId: int
    items: list[ItemOut]
    mealsCount: int
    mealsTotal: Number
    deliveryShare: Number
    platformShare: Number
    gatewayFee: Number
    total: Number
    score: Number
    isPartial: bool
    budgetForAllMeals: Number | None
    pickupFrom: AwareDatetime
    pickupUntil: AwareDatetime
    remainingBudget: Number
    distanceKm: Number | None


class RecommendationResponse(BaseModel):
    requestId: str
    modelVersion: str
    isFallback: bool
    minimumBudget: Number | None
    skippedMealIds: list[int]
    offers: list[OfferOut]


ProofReason = Literal["FACE", "POSSIBLE_FACE", "LOW_QUALITY", "DUPLICATE", "NO_HAND", "NO_PACKAGE",
                      "NOT_OURS", "NOT_HELD", "DOUBTFUL_BRAND"]


class ProofChecks(BaseModel):
    """Which checks ran. A check that did not run never blocks a photo."""
    quality: bool
    face: bool
    hand: bool
    package: bool
    duplicate: bool


class ProofResponse(BaseModel):
    """Answer of POST /proof/verify (Section 5.14, Table 4.4)."""
    decision: Literal["accept", "retake", "review"]
    reasons: list[ProofReason]
    faceScore: float
    facePlaces: int
    handsCount: int
    handScore: float
    packageScore: float | None
    brandScore: float | None
    perceptualHash: str
    nearestHashDistance: int | None
    checks: ProofChecks
    modelVersion: str


# ------------------------------------------------- POST /donations/optimize (Section 5.15)
Money = Annotated[Decimal, Field(ge=0, max_digits=10, decimal_places=2)]
Percent2 = Annotated[Decimal, Field(ge=0, lt=100, decimal_places=2)]


class PlanRestaurantIn(Strict):
    restaurantId: int
    # delivery by distance from the backend (points x point value); without it, deliveryPercent applies
    deliveryFee: Money | None = None


class PlanFeesIn(Strict):
    deliveryPercent: Percent2 = Decimal(0)
    platformPercent: Percent2
    gatewayPercent: Percent
    gatewayFixed: Money


class PlanSettingsIn(Strict):
    minLeadMinutes: int = Field(45, ge=0, le=1440)
    minOverlapMinutes: int = Field(15, ge=0, le=1440)


class OptimizeRequest(Strict):
    requestId: str = Field(min_length=1, max_length=64)
    requestedAt: AwareDatetime
    budget: Annotated[Decimal, Field(gt=0, max_digits=10, decimal_places=2)]
    mealsCount: int = Field(ge=1, le=100)
    maxRestaurants: int = Field(3, ge=1, le=10)
    timeLimitMs: int = Field(2000, ge=100, le=2500)
    restaurants: list[PlanRestaurantIn] = Field(min_length=1, max_length=500)
    meals: list[MealIn] = Field(min_length=1, max_length=2000)
    fees: PlanFeesIn
    settings: PlanSettingsIn = PlanSettingsIn()

    @model_validator(mode="after")
    def check(self):
        restaurant_ids = [r.restaurantId for r in self.restaurants]
        for name, ids in (("restaurantId", restaurant_ids), ("mealId", [m.mealId for m in self.meals])):
            if len(ids) != len(set(ids)):
                raise ValueError(f"{name} must be unique")
        if any(m.restaurantId not in set(restaurant_ids) for m in self.meals):
            raise ValueError("every meal's restaurantId must be in restaurants")
        return self


class PlanChildOut(Strict):
    restaurantId: int
    items: list[ItemOut]
    mealsCount: int
    mealsTotal: Number
    deliveryShare: Number
    platformShare: Number
    subtotal: Number
    gatewayFeeShare: Number
    total: Number
    pickupFrom: AwareDatetime
    pickupUntil: AwareDatetime


class OptimizeResponse(Strict):
    requestId: str
    modelVersion: str
    solverStatus: Literal["OPTIMAL", "FEASIBLE", "NO_PLAN"]
    requestedMeals: int
    mealsCount: int
    isPartial: bool
    shortfall: Literal["BUDGET", "NOT_ENOUGH_MEALS"] | None
    budgetNeeded: Number | None
    allocations: list[PlanChildOut]
    subtotal: Number | None
    gatewayFee: Number | None
    total: Number | None
    remainingBudget: Number | None
    skippedMealIds: list[int]
