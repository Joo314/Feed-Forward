# Feed Forward — Backend SRS (v1.3)

> v1.3 (2026-11-30): AI team requirements applied: recommendation score and effective weights (BR-13) · `X-API-Key` header and AI error codes · forecast fallback over the last 4 weeks · delivery risk at T3 / T5 with reason codes · photo GPS removed and duplicate fingerprints · gateway-fee rounding remainder to the largest child order · synthetic test data and anonymised CSV export · Open-Meteo for weather · a new provider gets at least 1 offer in every 5 · donor chatbot added (owner decision): FR-35, BR-20, 3 tables (32 in all).

> v1.2 (2026-11-26): owner decisions applied. All five AI parts are in scope (no part is conditional any more) and the chatbot is removed. One role per account (`Users.Role`, no Donors / Admins tables). New donation and fund model: multi-restaurant donations, "Donate to a restaurant", a delivery fund and meal credit per restaurant, and restaurants sending their own surplus. Every handover photo attempt is kept and only one is accepted. FR numbers stay equal to the graduation report numbers; `FR-xx.y` is a backend part of report FR-xx. *(team decision pending)* = value kept until the team decides.

## 1. Scope
ASP.NET Core Web API (.NET 8) + SQL Server backend for Feed Forward, a platform that turns restaurant surplus into donated meals: a donor pays a discounted price, a delivery provider hands the meals to people in need near the restaurant, and a photo of the handover (hands only) proves the donation arrived. It serves the React web app for 4 roles: **Donor, Restaurant, DeliveryProvider, Admin**.

The AI service (Python / FastAPI) is called **only by the API**; the browser never calls it. Its six parts are all in scope:
1. **Hybrid recommendation**: ranks offers for the donor's budget (rules first, learned ranking only after validation).
2. **Surplus forecast**: predicts each restaurant's safe surplus for today and tomorrow (per restaurant, no meal category).
3. **Delivery risk**: estimates the chance that a provider fails a delivery, so lower-risk providers are offered the order first.
4. **Handover photo check**: checks each photo for a face, a hand and the meal package before the donor sees it.
5. **Multi-restaurant optimization (CP-SAT)**: splits one donation across several restaurants at the lowest full price.
6. **Donor chatbot**: understands Egyptian Arabic and Franco (e.g. "معايا 500 وعايز أأكل 10 في المعادي" → budget, meals, area), answers only from approved FAQ entries, and shows the donor's own order status.

When the AI does not answer, the API falls back to rules and the user's request never fails (NFR-06).

## 2. External Interfaces
| System | Use | Notes |
|---|---|---|
| Paymob (test mode in dev, live in prod) | Payment, refund | `IPaymentGateway` → `PaymobGateway`. Payment confirmed only by the webhook, verified with HMAC, processed once. The payment page expires with the stock reservation (BR-05). One payment per single order, per multi-restaurant donation or per donation to a restaurant (BR-15, BR-16). Mock mode uses the same pricing formula (success, failure, timeout). |
| AI service | `POST /recommendations` · `POST /forecast/surplus` · `POST /delivery-risk` · `POST /proof/verify` · `POST /donations/optimize` · `POST /chat` · `GET /health` | Base URL `AI_BASE_URL`, key `AI_API_KEY` (≥ 16 chars) in the `X-API-Key` request header. JSON exactly as `api_contract` (camelCase); an extra field is rejected by the AI with 422. AI replies 401 for a wrong key, 413 for a too large request, 422 for an invalid request; `GET /health` needs no key. Target p95 < 500 ms; timeout 3 s (photo check 5 s), then the fallback in BR-19. |
| Cloudinary | Handover photos | `IFileStorage`; the DB stores the URL and storage key only. Viewers get a temporary URL. |
| SMTP (Gmail, free, App Password; owner decision 2026-12-10: no SMS) | OTP (verify email, reset password) and key events | `IEmailSender` → `SmtpEmailSender` (MailKit); in Development, until `Smtp:*` is set, `LogEmailSender` writes the email to the log. |
| Firebase Cloud Messaging | Web push | `IPushSender`; device tokens stored per user. |

## 3. Business Rules
- **BR-01 One restaurant per order.** An order has 1..n items, all from the same restaurant. A multi-restaurant donation is one parent `Donation` with one child order per restaurant (BR-15).
- **BR-02 Pricing** (identical in the backend and the AI service; must match all 200 cases of `price_test_vectors.json`). `M` = Σ(UnitPrice × Qty), `d` DeliveryPercent, `f` PlatformPercent, `p` GatewayPercent, `c` GatewayFixed:
  - `DeliveryShare = round(M·d, 2)`, `PlatformShare = round(M·f, 2)`: `decimal` with `MidpointRounding.AwayFromZero`.
  - `Subtotal = M + DeliveryShare + PlatformShare`
  - `Total = ceiling((Subtotal + c) / (1 − p) × 100) / 100` (rounded **up** to the piastre).
  - `GatewayFee = Total − Subtotal`.
  - Examples: (d 10%, f 1%, p 2.5%, c 2) M = 400 → Total 457.44, GatewayFee 13.44 · seed (p 2.75%, c 3) M = 400 → Total 459.65, GatewayFee 15.65.
- **BR-02a Fair fee.** The donor never pays more than the real gateway cost: `p` / `c` equal the gateway's final rate **including any tax** (seed 2.75% + 3 EGP until the gateway's written reply); the admin may only lower them, never add a margin. The formula assumes the gateway takes its percent on the full amount paid *(to be confirmed in writing by the gateway)*.
- **BR-02b One gateway fee per payment.** A multi-restaurant donation pays one gateway fee: BR-02 is applied once to the sum of the child subtotals. Each child order carries a share of that fee in proportion to its subtotal (rounded to the piastre; the child with the largest subtotal takes the remainder so the shares add up exactly to the fee).
- **BR-03 Fee snapshot.** An order copies all amounts and percents at creation; later setting changes do not affect it.
- **BR-04 Settings.** FeeSettings holds `DeliveryPercent, PlatformPercent, GatewayPercent, GatewayFixed, MaxReassignAttempts, PaymentTimeoutMin (10), AcceptTimeoutMin (15), PickupTimeoutMin (30), DeliveryTimeoutMin (60), EffectiveFrom`. RecommendationSettings holds the recommendation parameters (BR-13). A new row per change; the latest `EffectiveFrom ≤ now` is used. The pre-pickup timeouts must fit the 45-min minimum lead (BR-13) *(team decision pending on final values)*.
- **BR-05 Reservation.** Placing an order reduces `Meal.QuantityAvailable` in the same DB transaction; Cancelled releases it. A multi-restaurant donation reserves the meals of all its child orders in one transaction (all or nothing). An unpaid order or donation is cancelled after `PaymentTimeoutMin` (10 min), which returns the quantity even if the donor closed the page.
- **BR-06 Offer model.** When an order becomes ReadyForPickup or Reassigned, it is offered to approved, active providers, lower delivery risk first (BR-19); new providers still get offers (fair exploration): a new provider gets at least 1 offer in every 5, whatever the risk *(what counts as "new": team decision pending)*. The first Accept wins (concurrency-safe). Each accept creates a Delivery row with `AttemptNo`. A provider's location is optional: only with the provider's consent it is read at offer time (an input to the delivery risk) and stored on the Delivery when they accept.
- **BR-07 Timers** (BackgroundService, every 1 min). These are also the exits that stop an order from hanging in Paid / Assigned / Reassigned:
  - PendingPayment > PaymentTimeout → Cancelled.
  - Paid and restaurant not ready before `PickupUntil` → Failed.
  - ReadyForPickup / Reassigned with no accept > AcceptTimeout → Reassigned (attempt + 1).
  - Assigned, not picked up within PickupTimeout (and never after `PickupUntil`) → Reassigned (attempt + 1).
  - Attempts reach `MaxReassignAttempts` → Failed.
  - PickedUp, not delivered within DeliveryTimeout → Failed, provider flagged for review (no reassign).
- **BR-08 Failed always ends.** A failed order paid by a donor → Refunded through a Paymob refund (partial refund of the parent payment for a child order of a donation, never more than the amount captured). A failed order paid from meal credit → Refunded by returning the meal value to the restaurant's credit. A failed order sent from a restaurant's surplus → ends Failed (nothing was paid). **The platform bears the gateway fee on a refund:** the donor gets back the full amount paid for that order, gateway fee included (for a child order, its share of the parent payment); any fee the gateway keeps is recorded as a platform cost.
- **BR-09 Report window.** The donor may report within 24 h of the photo becoming visible; one report per order; only orders placed by a donor.
- **BR-10 Donor never chooses the address;** the provider chooses the beneficiary near the pickup point. The area chosen in a recommendation is a **preference**, not a delivery address.
- **BR-11 Handover photo.** Hands only; JPEG/PNG ≤ 10 MB (field `photo`); taken with the in-app camera (no gallery upload) using a one-time, time-limited capture token per delivery; required to mark Delivered. **Every attempt is stored** (HandoverProofs, `AttemptNo`); at most one attempt per delivery is Accepted or ApprovedByAdmin (filtered unique index).
- **BR-12 Input rules.** Password ≥ 8 chars with a letter and a digit · phone Egyptian, 11 digits starting `01` · meal name 3–100 chars · 0 < DiscountedPrice < OriginalPrice · quantity 1–500 · PickupFrom < PickupUntil ≤ PickupFrom + 24 h · report reason 10–500 chars · VehicleType ∈ {OnFoot, Bicycle, Motorcycle, Car} · free text (names, address, description, report reason) Arabic / English only · recommendation budget > 0, meals count 1–100. Detailed per-entity validation lives in CLASSES_SPECS.md.
- **BR-13 Recommendation.**
  - Candidate meals: `Status = Available`, restaurant `Approved` **and** its user `IsActive`, sent with the restaurant location.
  - `recentOrders7d` = the restaurant's orders in the last 7 days excluding `PendingPayment` and `Cancelled` (fairness input).
  - Area: optional `AreaId` from the Areas list → `areaLatitude / areaLongitude`; no area → no distance shown.
  - Applied by the AI and re-checked by Place Order: last pickup time ≥ `MinLeadMinutes` (45) after the request; the meals of one offer share ≥ `MinOverlapMinutes` (15) of pickup window.
  - Base ranking by cost, chosen area and urgency with the score `S = wc·(1 − T/B) + wa·max(0, 1 − D/R) + wu·U`: T = order total, B = donor budget, D = distance from the restaurant to the chosen area, R = `AreaRadiusKm` (10 km), U = 1 − (minutes left − `MinLeadMinutes` 45) / `UrgencyHorizonMinutes` 240, clamped to 0..1 and averaged over the meals by quantity. Raw AHP weights SwingCost 0.5 / SwingArea 0.3 / SwingUrgency 0.2; the cost weight is divided by `SavingsRange` (0.30), then the three are divided by their sum, so the effective weights are cost 0.769 · area 0.138 · urgency 0.092. No area chosen → area weight 0, effective cost 0.893 · urgency 0.107. Scores closer than `TieEpsilon` (0.02) count as a tie. A learned ranking score is blended in only after it beats the base ranking on validation (FR-28).
  - Every request is stored (RecommendationRequests) with the model version used, and every shown, clicked, selected, paid, delivered or refunded offer is logged (RecommendationEvents); an order placed from an offer is linked to its event.
- **BR-14 Handover photo check.** Each stored attempt goes to `POST /proof/verify`:
  - `accept` (no face; hand and package found; not a duplicate) → attempt Accepted, order Delivered, photo visible.
  - `retake` (face found or package missing) and attempt < 3 → attempt kept as Retake, provider takes a new photo.
  - Third doubtful attempt, or no AI reply within 5 s → attempt NeedsReview (hidden), order Delivered.
  - The administrator reviews hidden photos: ApprovedByAdmin → visible, and the 24 h report window starts; RejectedByAdmin → order Failed and refunded (BR-08).
  - Who sees the photo: the donor (orders placed by a donor) and the restaurant and the admin (orders sent by a restaurant), only when Accepted or ApprovedByAdmin, through a temporary URL. Attempts that were not accepted are visible to the admin only.
- **BR-15 Multi-restaurant donation.** The donor gives a budget and a meals count; the AI optimizer (`/donations/optimize`) proposes an allocation across restaurants; the API re-prices it with BR-02 / BR-02b and the donor confirms the full breakdown. One Donation, one payment, one child order per restaurant. Donation status follows its children: Completed (all delivered), PartiallyRefunded (some refunded), Refunded (all refunded), Failed (payment failed). No plan or AI timeout → the donor is offered single-restaurant recommendations.
- **BR-16 Donate to a restaurant.** The donor chooses a restaurant and an amount `A` and does not track anything: right after payment they see "Payment done" and a thank-you message. The amount is split: `DeliveryAmount = round(A·d, 2)` → the restaurant's delivery fund · `PlatformAmount = round(A·f, 2)` → the platform · `GatewayFee` → the gateway (same `p` / `c` as BR-02) · `MealsAmount` = the remainder → the restaurant's meal credit. `A` must leave `MealsAmount > 0`.
- **BR-17 Delivery fund and meal credit.** Each restaurant has a ledger (RestaurantLedgerEntries) with three accounts: DeliveryFund, MealCredit, Advance. A provider who delivers an order sent by the restaurant is paid its DeliveryShare from the delivery fund once the photo is Accepted or ApprovedByAdmin. If the fund is short, the platform still pays the provider (BR-21) and records the shortfall as an Advance owed by the restaurant, which is repaid first from the next money that enters the fund. Balances are the sum of the entries; entries are never edited or deleted.
- **BR-18 Restaurant-sent orders.** A restaurant can send meals to people in need from its meal credit (`Source = RestaurantCredit`, the meal value is taken from the credit) or from its own surplus (`Source = RestaurantSurplus`, free). These orders start as Paid and follow the same delivery flow, offer model and photo check. They have no donor: the provider's phone is not shown to anyone outside the platform and there is no report window.
- **BR-19 AI use and fallback.** The API sends the AI only the data it needs (never a name, phone, email, address or payment data) and validates every AI answer. Every stored AI output records its `ModelVersionId`. Fallbacks: recommendation → list sorted by total price; forecast → restaurant baseline (same weekday average over the last 4 weeks), marked `Baseline`; delivery risk → deadline and workload rules; photo check → NeedsReview (hidden); optimization → single-restaurant recommendations; chat → "The assistant is not available now" message and the normal screen buttons. Forecasts are advice only and are never added to stock.
- **BR-20 Donor chatbot.** Signed-in donors only. The API stores the message and sends the AI the message, the last 10 messages of the session, the Areas list and the active FAQ entries (no name, phone, email, address or payment data). The AI returns only `intent`, `slots` (budget, mealsCount, areaId, orderId; each may be null) and `action` (NONE, ASK_SLOT, CONFIRM_DONATION, SHOW_ORDER, SHOW_HISTORY, OPEN_REPORT, CONTACT_SUPPORT). The API runs the action itself: it validates the numbers and the area (BR-12) and checks that an order belongs to the same donor. The chat never pays, cancels, refunds or changes data; a donation is confirmed on a card and paid with the normal button. A question that is not in the FAQ → "I don't know" and a link to support. Limit: 20 messages per minute per user (429). Messages are deleted after a retention period *(team decision pending)*.
- **BR-21 Automatic payouts (owner decision 2026-12-10).** The platform pays restaurants and providers automatically through Paymob Payouts to their mobile wallet, in two stages. (1) **Restaurant:** when the provider confirms pickup (T10) the restaurant is paid the meal value (MealsTotal) of a donor purchase or of a meal-credit order (its role ends at handover; nothing for a surplus order). A meal-credit order that fails after pickup does not give the credit back (the restaurant was paid); one that fails before pickup does (BR-17). (2) **Provider:** when the handover photo becomes Accepted or ApprovedByAdmin the provider is paid its DeliveryShare (for restaurant-sent orders the amount is taken from the restaurant's delivery fund, BR-17). If the photo is rejected, a report is confirmed or the provider never delivers, the provider gets nothing (and may be flagged or suspended), the restaurant keeps its payout and the donor is refunded in full by the platform (BR-08). Each payout has an idempotency key and is created once; a worker sends Pending payouts while Paymob Payouts is configured and retries failures (up to 5 attempts); a payee without a wallet number stays Pending until it adds one.

## 4. Order States
`PendingPayment, Paid, ReadyForPickup, Assigned, Reassigned, PickedUp, Delivered, UnderReview, Failed, Refunded, Cancelled` (Figure 4.9.1; the ids are the arrow labels).

| Id | From → To | Event [guard] / action |
|---|---|---|
| T0 | — → PendingPayment | Donor places an order [stock, 45-min lead and 15-min window re-checked] / reserve meals, copy fees (BR-03) |
| T22 | — → Paid | Restaurant sends meals [from its meal credit or surplus] / take the meal value from the credit (credit only) |
| T1 | PendingPayment → Paid | Paymob webhook for the order or its parent donation [HMAC valid, processed once] |
| T2 | PendingPayment → Cancelled | Donor cancels, payment fails or PaymentTimeoutMin passes / release meals |
| T3 | Paid → ReadyForPickup | Restaurant marks ready / offer to providers, lower risk first (BR-06) |
| T4, T7 | ReadyForPickup, Reassigned → Assigned | Provider accepts [was offered the order; first accept wins] / new Delivery |
| T5, T6, T8 | ReadyForPickup, Assigned, Reassigned → Reassigned | Timers in BR-07 [attempts left] / AttemptCount + 1 |
| T9, T13, T14 | Reassigned, PickedUp, Paid → Failed | Timers in BR-07 |
| T10 | Assigned → PickedUp | Provider confirms pickup |
| T11 | PickedUp → PickedUp | Photo check says retake [attempt < 3] / attempt kept |
| T12 | PickedUp → Delivered | Photo Accepted, or saved hidden as NeedsReview (BR-14) / notify; pay the provider from the fund for restaurant-sent orders (BR-17) |
| T15 | Delivered → UnderReview | Donor reports (BR-09) |
| T16 | UnderReview → Delivered | Admin rejects the report |
| T17 | UnderReview → Failed | Admin confirms the report / optional provider suspension |
| T18 | Delivered → Failed | Admin rejects a hidden photo |
| T19 | Failed → Refunded | Refund succeeds, or the meal credit is returned (BR-08) |
| T20 | Delivered → end | Report window closed without a report |
| T21 | Failed → end | Order sent from a restaurant's surplus (nothing to refund) |

Donation states (Figure 4.9.2): `Pending, Active, Completed, PartiallyRefunded, Failed, Refunded`. Handover photo attempt states (Figure 4.9.3): `Pending, Accepted, Retake, NeedsReview, ApprovedByAdmin, RejectedByAdmin`.

## 5. Functional Requirements
Numbers = graduation report FR numbers. `FR-xx.y` = backend part of report FR-xx. Use cases UC1–UC31 trace to these FRs (report Table 4.1).

**FR-01 Register and log in**
- FR-01.1 Register (Donor, Restaurant, Provider, Admin) with email + password in one step. Restaurant sends name, address and location; Provider sends vehicle type and whether they consent to location capture. Admin must send the secret admin registration code (`Admin:RegistrationCode`, kept in User Secrets).
- FR-01.2 Verify the email address with a 6-digit OTP sent by email (10 min). Login blocked until verified. Resend OTP. The phone stays required (contact and login by phone) but is not verified by a code.
- FR-01.3 Login → access token (15 min) + refresh token (7 days, rotated, stored hashed). Login with email or phone + password. Refresh, Logout. Admin approval is **not** required to log in (restaurant and provider can log in while `Pending`).
- FR-01.4 Forgot / reset password with an OTP sent by email.
- FR-01.5 Change password while logged in (current + new password); revokes all refresh tokens.

**FR-02 Administrator approval**
- FR-02.1 Restaurant and Provider stay `Pending` until Admin approves; `Rejected` / `Suspended` cannot work.
- FR-02.2 Admin approves / rejects restaurants and providers; suspends / reactivates any user.

**FR-03 Role-based access**
- FR-03 Role-based access on every endpoint.

**FR-04 Manage profile**
- FR-04.1 Restaurant profile (name, address, lat/lng required, phone).
- FR-04.2 Provider profile (vehicle type, location consent).

**FR-05 List surplus meals**
- FR-05 Add meal (name, image, original price, discounted price, quantity, PickupFrom, PickupUntil). `QuantityListed` = quantity at listing, never changes. A warning (not a block) when the window is < 45 min (the meal will not appear in recommendations).

**FR-06 Edit or withdraw a listing**
- FR-06 Edit / withdraw a meal only if it has no order items.

**FR-07 Handle incoming orders**
- FR-07 View incoming orders; mark a Paid order ReadyForPickup.

**FR-08 Browse and search meals**
- FR-08 Browse / search available meals (paged).

**FR-09 Get recommendations**
- FR-09.1 Get recommendations: budget > 0, meals 1–100, optional **area from the Areas list** (a preference, not an address). Returns ranked offers with the full price breakdown, or the fallback / minimum-budget / no-meals states (BR-13).
- FR-09.2 Log every recommendation request and its offers (BR-13).

**FR-10 Place an order and pay**
- FR-10.1 Place order: re-check quantity, 45-min lead, 15-min common window, and recompute the total. Optional `RecommendationEventId` of the offer chosen.
- FR-10.2 Pay through Paymob (create payment, redirect, webhook).
- FR-10.3 Cancel an unpaid order.

**FR-11 Show the price breakdown**
- FR-11 Return the price breakdown (meals, delivery share, platform share, gateway fee, total) before payment; if the total differs from the expected total → 409 `TOTAL_CHANGED` with old and new breakdown, and the donor must confirm.

**FR-12 Track the order**
- FR-12 Track order: status, timeline, provider name + phone once Assigned (orders placed by a donor only).

**FR-13 Receive proof of donation**
- FR-13 View the handover photo when Delivered (temporary URL; only if Accepted / ApprovedByAdmin, BR-14).

**FR-14 View donation history**
- FR-14 Donation history (paged): orders, multi-restaurant donations and donations to restaurants.

**FR-15 Accept an order**
- FR-15.1 List the orders offered to me (pickup info only, no donor data).
- FR-15.2 Accept one (first accept wins).

**FR-16 Confirm pickup**
- FR-16 Confirm pickup.

**FR-17 Take a handover photo**
- FR-17.1 Get a capture token, take the photo in the app and upload it; every attempt is stored (BR-11).
- FR-17.2 The photo check decides the attempt (FR-27, BR-14); the order becomes Delivered when an attempt is Accepted or saved as NeedsReview.

**FR-18 View earnings**
- FR-18 View earnings: every payout (pending, sent, failed) for my deliveries (BR-21).

**FR-19 Reassign or fail undelivered orders**
- FR-19 Run the timers in BR-07; Failed → BR-08.

**FR-20 Send notifications**
- FR-20.1 Notify (in-app always; email + push for key events): order paid (donor, restaurant), ready (providers offered the order), assigned (donor), picked up (donor), delivered + photo (donor, or restaurant for restaurant-sent orders), reassigned / failed / refunded (donor), donation thank-you (donor), photo needs review (admin), account approved / rejected (user), report decision (donor).
- FR-20.2 Mark notifications read.
- FR-20.3 Register / remove FCM device tokens.

**FR-21 Configure fees**
- FR-21.1 Update FeeSettings (gateway values include tax, BR-02a).
- FR-21.2 Update RecommendationSettings (each value within its allowed range).

**FR-22 Monitor and manage**
- FR-22.1 View all orders and donations with filters; view deliveries and photos.
- FR-22.2 View all payouts to restaurants and providers (pending, sent, failed) and retry a failed one (BR-21).
- FR-22.3 Review flagged providers.
- FR-22.4 Manage Areas (name AR/EN, lat/lng, active).

**FR-23 Report an undelivered order**
- FR-23 Report an undelivered order (reason) within 24 h (BR-09).

**FR-24 Review reports**
- FR-24 Confirm (→ Failed → BR-08, optional provider suspension) or reject (→ Delivered).

**FR-25 Forecast safe surplus**
- FR-25.1 The restaurant records daily statistics (prepared and sold until a cutoff time) and sees its forecast of safe surplus for today and tomorrow with an interval (inputs: history, weekday, holidays, Ramadan, weather (Open-Meteo, free, no key)).
- FR-25.2 Donors can browse restaurants ranked by forecast surplus.

**FR-26 Estimate delivery risk**
- FR-26 Before offering an order (T3 ReadyForPickup and T5 Reassigned), get each eligible provider's failure probability, using history up to the decision time only, and offer lower risk first (BR-06); use the rules in BR-19 when the AI does not answer. Every assessment is stored with its model version and reason codes. A risk value never penalises a provider on its own; a new provider gets at least 1 offer in every 5 (BR-06).

**FR-27 Verify handover evidence**
- FR-27.1 Check every photo attempt (BR-14) and store the AI result (ProofChecks). GPS / EXIF data is removed before the photo is stored. The request carries the fingerprints of the same provider's earlier photos and of all accepted photos of the last 30 days (duplicate check).
- FR-27.2 Admin reviews hidden photos (NeedsReview) → ApprovedByAdmin / RejectedByAdmin.

**FR-28 Learn from recommendation outcomes**
- FR-28 Log exposure and outcomes of every offer (BR-13) and activate a learned ranking only after it beats the base ranking on validation.

**FR-29 Optimize a multi-restaurant donation**
- FR-29 Get an allocation across restaurants from the optimizer and show the full price (BR-02b, BR-15).

**FR-30 Run a multi-restaurant donation**
- FR-30 Create the Donation and its child orders and reserve all meals in one transaction; take one payment; update the donation status from its children; refund failed children partially (BR-08).

**FR-31 Manage model versions**
- FR-31 Record every model version with its metrics, activate one per AI part, and monitor AI failures and fallbacks.

**FR-32 Donate to a restaurant**
- FR-32 Pay an amount to a chosen restaurant, split as in BR-16; show "Payment done" and a thank-you message.

**FR-33 Delivery fund and meal credit**
- FR-33 Restaurant sees its delivery fund, meal credit and advances with their entries; pay providers from the fund and record advances (BR-17).

**FR-34 Send meals from credit or surplus**
- FR-34 Restaurant creates an order from its meal credit or its own surplus (BR-18).

**FR-35 Donor chatbot**
- FR-35.1 A donor sends a chat message (≤ 500 chars) and gets a reply, quick buttons and, for a donation, a confirmation card (budget, meals, area) that opens the normal recommendation and payment flow (BR-20).
- FR-35.2 The donor can rate an assistant reply (Helpful / NotHelpful).
- FR-35.3 The admin manages the approved FAQ entries (Arabic and English).

## 6. API Conventions
- Base route `/api/v1`. JSON camelCase.
- Routes: **plural** for collections (`/orders`, `/orders/{id}`, `/meals`); **singular** for single-instance resources (`/admin/settings`, `/health`, `/restaurants/me`). Multi-word segments kebab-case (`/recommendation-settings`).
- Errors: RFC 7807 ProblemDetails with `code` (UPPER_SNAKE) and `traceId`, per the `joo-api-error-standard` skill. Status codes: 400 validation, 401, 403, 404 (also "not yours"), 409 state / concurrency / `TOTAL_CHANGED`, 429 rate limit (+ `Retry-After`), 500. Exception details only in Development; the user sees a short Arabic message.
- Paging: query `page`, `pageSize` (default 20, max 50); response `{ items, page, pageSize, totalCount }`. Success responses return the object itself (no `data` wrapper).
- Auth transport (JWT): access token in the response body (the frontend keeps it in memory and sends `Authorization: Bearer`); refresh token only in an `httpOnly; Secure; SameSite=Strict` cookie on `/api/v1/auth`. The cookie carries only the refresh token; authentication is JWT, not cookie sessions.
- Language: the UI is Arabic and English; the API returns enum values in English and bilingual data as `…Ar` / `…En`. Free-text inputs accept Arabic and English letters, digits, spaces and common punctuation only (`LANGUAGE_NOT_ALLOWED`).
- Times ISO 8601 **with offset** (`2027-03-01T20:00:00+02:00`), stored as `datetimeoffset`; money `decimal(10,2)` EGP.
- Enums: PascalCase strings. AI-contract values in UPPER_SNAKE or lower case are kept as-is in AI JSON and mapped to PascalCase C# enums in the AI clients.
- AI errors (422, timeout, 5xx) are internal: logged, never returned to the client.
- Idempotent payment handling: each payment and refund has an `IdempotencyKey`; the same Paymob transaction is processed once.

## 6a. Test Data (dev only)
- Synthetic data, marked as synthetic: 30 restaurants with Cairo / Giza locations · 100 meals with varied pickup times (some after midnight, some small quantities) · 120 days of RestaurantDailyStats per restaurant · 2,000 delivery attempts with varied failure rates · one test account per role. Synthetic data proves the integration only, never model accuracy.
- CSV export for AI training without names or phones, with a column description (data dictionary).

## 7. Non-Functional Requirements
- NFR-01 Security: passwords hashed with `PasswordHasher<T>`; HTTPS only; JWT bearer auth; AI key only on the server.
- NFR-02 Authorization: role-based on every endpoint; a user reads/changes only their own data (no IDOR).
- NFR-03 Payments: no card data stored; webhook verified with HMAC and processed once (idempotent).
- NFR-04 Privacy: handover photos show hands only; beneficiary never identified; attempts that were not accepted are seen by the admin only; personal data only for authorized users and never sent to the AI.
- NFR-05 Performance: 95% of API requests < 2 s at 100 concurrent users; AI calls target p95 < 500 ms with a 3 s timeout (photo check 5 s), after which the fallback answers at once.
- NFR-06 Reliability: payment + order status change in one transaction (one `SaveChangesAsync` over the shared DbContext); every Failed order ends as in BR-08; the AI being down never blocks ordering or delivery.
- NFR-07 Concurrency: meal reservation and provider Accept are safe under concurrent requests (rowversion / optimistic concurrency).
- NFR-08 Validation: every request DTO validated with FluentValidation; errors returned as ProblemDetails.
- NFR-09 Maintainability: **N-tier** (no Clean Architecture): DAL → BLL → PL (PL = Controllers + DTOs); Repository pattern (no Unit of Work, owner decision 2026-12-09); no extra layers or patterns.
- NFR-10 Scalability: 50 restaurants and 1,000 orders/day without redesign.
- NFR-11 Usability (API side): clear status values and messages so a donor completes a donation in ≤ 5 screens.
- NFR-12 Availability: 99% between 6 PM and 2 AM (crosses midnight; times carry their offset).
- NFR-13 AI traceability: every AI output stored with its model version; learned models go live only after validation against a baseline.

## 8. Technical Constraints
- ASP.NET Core Web API (.NET 8), C#; React frontend (out of scope here).
- SQL Server on the developer machine (installed SQL Server / LocalDB with SSMS). No SQLite, no cloud DB in dev.
- Architecture: **N-tier**, 3 projects DAL → BLL → PL (+ Tests). No Clean Architecture / Onion layers.
- EF Core Code First; entity configuration with **Fluent API** only (no data annotations on entities).
- DAL: generic `IRepository<T>` + specific repositories where needed (they share the scoped DbContext; one `SaveChangesAsync` per request writes everything as one transaction; no Unit of Work).
- BLL: services per feature; FluentValidation validators; manual mapping (no AutoMapper).
- Own Users table (no ASP.NET Identity).
- Tests: xUnit against a separate local SQL Server test database (`FeedForward_Test`).
- No new packages without the owner's approval.

## 9. Data Entities (input to Class Specs + ERD)
32 tables, plural PascalCase without underscores (report Figures 4.4.1–4.4.8, Data Dictionary in Appendix A, plus the 3 chatbot tables):
- Accounts and settings: Users, Restaurants, DeliveryProviders, RefreshTokens, EmailOtps, DeviceTokens, Notifications, FeeSettings, RecommendationSettings.
- Orders and payments: Meals, Donations, Orders, OrderItems, Payments, Refunds.
- Funds, delivery and reports: RestaurantDonations, RestaurantLedgerEntries, Payouts, Deliveries, HandoverProofs, Reports.
- AI and recommendations: Areas, ModelVersions, RecommendationRequests, RecommendationEvents, RestaurantDailyStats, Forecasts, DeliveryRiskAssessments, ProofChecks.
- Donor chatbot: ChatSessions, ChatMessages, FaqEntries.

One role per account: donors and administrators are Users rows with that Role (no Donors / Admins tables). RecommendationResults is replaced by RecommendationEvents.
