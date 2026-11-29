"""Feed Forward AI service.

Set FEEDFORWARD_API_KEY, then run:  uvicorn app.main:app --port 8000
"""
import hmac
import os
from contextlib import asynccontextmanager

import re

from fastapi import Depends, FastAPI, Form, HTTPException, Request, Security, UploadFile
from fastapi.responses import JSONResponse
from fastapi.security import APIKeyHeader
from starlette.concurrency import run_in_threadpool

from . import engine as e
from .photo import HASH_PATTERN, PHOTO_MODEL_VERSION, PhotoChecker, PhotoError
from .schemas import (ItemOut, OfferOut, ProofResponse, RecommendationRequest,
                      RecommendationResponse)

MODEL_VERSION = "1.0.0"
MAX_PHOTO_BYTES = 10 * 1024 * 1024
MAX_JSON_BYTES = 8 * 1024 * 1024
MAX_PRIOR_HASHES = 5000
PROOF_PATH = "/proof/verify"
header = APIKeyHeader(name="X-API-Key", auto_error=False)


@asynccontextmanager
async def lifespan(app: FastAPI):
    key = os.environ.get("FEEDFORWARD_API_KEY", "")
    if len(key) < 16:
        raise RuntimeError("FEEDFORWARD_API_KEY must be set (at least 16 characters)")
    app.state.key = key.encode()
    app.state.photo = await run_in_threadpool(PhotoChecker)
    yield
    app.state.photo.close()


app = FastAPI(title="Feed Forward AI service", version=MODEL_VERSION, lifespan=lifespan)


@app.middleware("http")
async def limit_body(request: Request, call_next):
    """Refuse big bodies before they are read into memory."""
    if request.method == "POST":
        photo = request.url.path == PROOF_PATH
        limit = MAX_PHOTO_BYTES + 17 * MAX_PRIOR_HASHES + 8192 if photo else MAX_JSON_BYTES
        length = request.headers.get("content-length", "")
        if not length.isdigit():
            return JSONResponse({"detail": "Content-Length is required"}, 411)
        if int(length) > limit:
            return JSONResponse({"detail": "Request is too large"}, 413)
    return await call_next(request)


def authorize(request: Request, key: str | None = Security(header)):
    if not key or not hmac.compare_digest(key.encode(), request.app.state.key):
        raise HTTPException(401, "Invalid API key")


@app.get("/health")
def health():
    return {"status": "ok", "modelVersion": MODEL_VERSION, "photoModelVersion": PHOTO_MODEL_VERSION}


@app.post("/recommendations", response_model=RecommendationResponse,
          dependencies=[Depends(authorize)])
def recommendations(body: RecommendationRequest):
    s, f, hundred = body.settings, body.fees, e.D(100)
    fees = e.Fees(f.deliveryPercent / hundred, f.platformPercent / hundred,
                  f.gatewayPercent / hundred, f.gatewayFixed)
    settings = e.Settings(s.swingCost, s.swingArea, s.swingUrgency, s.savingsRange, s.areaRadiusKm,
                          s.minLeadMinutes, s.minOverlapMinutes, s.urgencyHorizonMinutes,
                          s.tieEpsilon, s.topK)
    area = None if body.areaLatitude is None else (body.areaLatitude, body.areaLongitude)
    result = e.recommend(
        body.budget, body.mealsCount,
        [e.Restaurant(r.restaurantId, r.latitude, r.longitude, r.recentOrders7d)
         for r in body.restaurants],
        [e.Meal(m.mealId, m.restaurantId, m.price, m.quantity, m.pickupFrom, m.pickupUntil)
         for m in body.meals],
        body.requestedAt, fees, settings, area)
    return RecommendationResponse(
        requestId=body.requestId, modelVersion=MODEL_VERSION, isFallback=result.is_fallback,
        minimumBudget=result.minimum_budget, skippedMealIds=result.skipped_meals,
        offers=[_offer(o, body.budget) for o in result.offers])


def _offer(o: e.Offer, budget) -> OfferOut:
    b = o.selection.breakdown
    return OfferOut(
        position=o.position, restaurantId=o.restaurant.id,
        items=[ItemOut(mealId=m.id, quantity=q) for m, q in o.selection.items],
        mealsCount=o.selection.count, mealsTotal=b.meals_total, deliveryShare=b.delivery_share,
        platformShare=b.platform_share, gatewayFee=b.gateway_fee, total=b.total, score=o.score,
        isPartial=o.is_partial, budgetForAllMeals=o.budget_for_all,
        pickupFrom=o.selection.window_from, pickupUntil=o.selection.window_until,
        remainingBudget=budget - b.total, distanceKm=o.distance_km)


@app.post(PROOF_PATH, response_model=ProofResponse, dependencies=[Depends(authorize)])
def verify_proof(request: Request, photo: UploadFile, priorHashes: str = Form("")):
    """Checks one handover photo in memory; the service never stores it.

    priorHashes: comma-separated perceptual hashes (16 hex characters each) of earlier
    proofs that this photo must not repeat, sent by the API.
    """
    hashes = [h.strip().lower() for h in priorHashes.split(",") if h.strip()]
    if len(hashes) > MAX_PRIOR_HASHES or not all(re.fullmatch(HASH_PATTERN, h) for h in hashes):
        raise HTTPException(422, f"priorHashes must be at most {MAX_PRIOR_HASHES} hashes of 16 hex characters")
    data = photo.file.read(MAX_PHOTO_BYTES + 1)
    if len(data) > MAX_PHOTO_BYTES:
        raise HTTPException(413, "Photo is too large")
    try:
        return request.app.state.photo.check(data, hashes)
    except PhotoError as err:
        raise HTTPException(422, str(err)) from err
