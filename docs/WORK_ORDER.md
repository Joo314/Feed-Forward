# Feed Forward — Work Order (suggestion)

Input: docs/SRS.md v1.3 + docs/CLASSES_SPECS.md v0.4 (FR numbers = graduation report; `FR-xx.y` = part). All six AI parts are in scope, the donor chatbot included. No people or dates here (the report's Gantt chart holds the 18-week plan).
Web API adaptation of the cycle: **Request DTO + validator → Controller → Service + BRs → Repository/UoW → BR tests** (no Views; React is a separate project).
Task order inside every cycle: **DAL → BLL → PL → Test**.

**Cross-cutting NFRs** (placed where first needed): NFR-01 Security, NFR-02 Authorization, NFR-08 Validation, NFR-09 Maintainability → Phase 1 · NFR-06 Reliability, NFR-07 Concurrency, NFR-03 Payments → Phase 2 · NFR-04 Privacy → Phase 2 (photos) · NFR-13 AI traceability → Phase 5 · NFR-05/10/12 Performance, Scalability, Availability → checked in the final hardening cycle.

## Delivery plan: 4 big cycles (approved by the owner 2026-12-09)
The whole backend is closed in 4 cycles. Each cycle is done A to Z (DAL → BLL → PL → BR tests) and ends with something testable from Swagger. The F-items below keep their detail; this table only says which cycle closes them.

| Cycle | Items | Ends with |
|---|---|---|
| **1 Foundations & accounts** | S1 (rest: repositories / UoW, ErrorCodes + ProblemDetails middleware, JWT, test project) · S2 (admin, first FeeSetting, first RecommendationSetting, Areas, rule-based ModelVersion rows) · F1–F5 · F6 · F13 · `GET /health` · `GET /users/me` | every role registers, verifies the phone, logs in and is approved by the admin |
| **2 Core donation flow** ✅ 2026-12-10 | F7–F12 · F14–F17 · F19 · *Admin photo review* (FR-27.2, moved here from F30 so a NeedsReview photo can become visible without AI) · offers ordered by the BR-06 rules (deadline, workload, new provider 1 in 5) until F31 · offer waves: first 3 min to the 5 lowest-risk providers (one with < 5 completed deliveries), then all | a donor buys meals, pays (Paymob test), a provider delivers with a photo, the admin approves it, the donor sees it; timers and refunds run |
| **3 Admin & money** ✅ 2026-12-10 | F20–F24 · F26 · F27 · F28 · `GET /restaurants` (approved, paged: donor picks a restaurant to donate to) | reports, settings, automatic payouts, email / push, donate to a restaurant, delivery fund, meal credit, restaurant-sent orders |
| **4 AI** | F29 · F18 · F30 (Verify photo) · F31 · F32 · F33 (+ anonymised CSV export with data dictionary, SRS 6a) · F25 · F35 · S2 dev synthetic data · F34 hardening | all six AI parts with their fallbacks; NFR-05 / 10 / 12 checked |

Cross-cutting in every cycle: NFR-11 (clear status values and error codes), NFR-02 (ownership in the service), NFR-08 (validator per request DTO).

---

## Phase 1 — Foundations

### F0 Setup (needs: —) · NFR-08, NFR-09
- **Cycle S1 Solution & DB**
  - [ ] DAL: projects DAL / BLL / API + references (`net8.0`); all enums; the v0.4 entities (32 tables) + Fluent configurations per CLASSES_SPECS (`datetimeoffset`, constraint names); AppDbContext.
  - [ ] DAL: initial migration on local SQL Server (the owner connects the database).
  - [x] DAL: `IGenericRepository<T>`, `GenericRepository<T>` + specific repositories (no Unit of Work, owner decision 2026-12-09).
  - [x] BLL: `ErrorCodes` + `ServiceResult` (joo-api-error-standard).
  - [ ] PL: Program.cs — DbContext + ProblemDetails middleware (`code` + `traceId`, exception details only in Development), JWT bearer and Swagger.
  - [ ] Test: test project + `FeedForward_Test` DB fixture; smoke test that migration applies.
- **Cycle S2 Seed**
  - DAL: seed Admin user (from config) + first FeeSetting (10 / 1 / 2.75 / 3 / 3 / 10 / 15 / 30 / 60) + first RecommendationSetting (0.5 / 0.3 / 0.2 / 0.30 / 10 / 45 / 15 / 240 / 0.02 / 5 / 3 / 2000) + Areas list + one rule-based ModelVersion row per AI part.
  - DAL (dev only): synthetic test data: 30 restaurants with real Cairo/Giza locations, 100 meals (some after midnight), 20 donors, 10 providers, 200 orders in all states, 120 days of RestaurantDailyStats per restaurant, 2,000 delivery attempts with varied failure rates, a few multi-restaurant donations and donations to restaurants; one test account per role.
  - Test: seed runs once (idempotent).

> **Auth cycle (F1–F4 + FR-01.5) — not started (the 2026-11-23 code was deleted on 2026-11-30). Decisions kept: OTP by email since 2026-12-10 (verify email, reset by email; Gmail SMTP); Tests project only when the owner asks.**

### F1 Register — FR-01.1 · BR-12 · NFR-01, NFR-08 · needs: S1
- **Cycle Add User (Register)**
  - DAL: `IUserRepository.GetByEmailAsync`, `GetByPhoneAsync`.
  - BLL: `RegisterRequest` + validator; `AuthService.RegisterAsync` (hash password, create the User; Restaurant / DeliveryProvider profile row = Pending; Admin only with the secret registration code; no row for Donor or Admin).
  - PL: `POST /auth/register`.
  - Test: duplicate email or phone rejected · Admin without a valid code rejected (`ADMIN_CODE_INVALID`) · Restaurant / Provider profile created as Pending.

### F2 Phone verification — FR-01.2 · NFR-01 · needs: F1
- **Cycle Add EmailOtp (Send / Resend)**
  - DAL: EmailOtp repo query (latest unused by user + purpose); `IEmailSender` + `SmtpEmailSender` (Gmail SMTP).
  - BLL: `OtpService.SendAsync` (hash 6-digit code, 10 min, invalidate old, 60 s resend limit). Register calls it.
  - PL: `POST /auth/resend-otp`.
  - Test: old OTP invalidated · resend within 60 s rejected.
- **Cycle Edit User (Verify phone)**
  - BLL: `VerifyPhoneRequest` + validator; `AuthService.VerifyPhoneAsync` (max 5 attempts, expiry).
  - PL: `POST /auth/verify-email`.
  - Test: wrong code ×5 → invalid · expired → rejected · success sets IsEmailVerified.

### F3 Login & tokens — FR-01.3 · NFR-01, NFR-02 · needs: F2
- **Cycle Login**
  - BLL: `LoginRequest` + validator; `AuthService.LoginAsync` (email or phone + password; refuse unverified phone or inactive user; approval is not checked at login); JWT (15 min, role + user id claims) + refresh token (hashed, 7 days).
  - PL: `POST /auth/login`; JwtBearer config.
  - Test: each refusal case · Pending restaurant can log in · token contains role.
- **Cycle Refresh / Logout**
  - DAL: RefreshToken repo (by hash).
  - BLL: `RefreshAsync` (rotation, reuse → revoke all), `LogoutAsync`.
  - PL: `POST /auth/refresh`, `POST /auth/logout`.
  - Test: rotation · reused revoked token revokes all.

### F4 Reset password — FR-01.4 · BR-12 · needs: F2
- **Cycle Forgot / Reset**
  - BLL: `ForgotPasswordRequest`, `ResetPasswordRequest` + validators; reuse the email OTP with Purpose = ResetPassword; revoke refresh tokens on reset.
  - PL: `POST /auth/forgot-password`, `POST /auth/reset-password`.
  - Test: unknown phone returns the same 200 · reset revokes tokens.
- **Cycle Change password (FR-01.5)** — PL `POST /auth/change-password` · Test: wrong current password rejected · all refresh tokens revoked.

### F5 Approval & roles — FR-02.1, FR-03, FR-02.2 · NFR-02 · needs: F3
- **Cycle List pending accounts** — BLL `AccountReviewService.ListPendingAsync` (paged) · PL `GET /admin/accounts?status=Pending` · Test: paging.
- **Cycle Edit ApprovalStatus (Approve / Reject / Suspend / Reactivate)** — BLL status rules + ReviewNote + `User.IsActive` · PL `PUT /admin/accounts/{id}/status` · Test: rejected/suspended cannot log in.
- **Cycle Role policies** — PL `[Authorize(Roles)]` on all controllers · Test: donor calling restaurant endpoint → 403.

---

## Phase 2 — Core donation flow

### F6 Restaurant profile — FR-04.1 · BR-12 · needs: F5
- **Cycle Details / Edit Restaurant** — BLL `UpdateRestaurantRequest` + validator, `RestaurantService` · PL `GET/PUT /restaurants/me` · Test: lat/lng ranges, only own profile.

### F7 Meals — FR-05, FR-06 · BR-12 · NFR-02 · needs: F6
- **Cycle Add Meal** — DAL `IFileStorage` + `CloudinaryStorage` · BLL `CreateMealRequest` + validator, `MealService.CreateAsync` (only Approved restaurant) · PL `POST /meals` (multipart) · Test: price/quantity/pickup rules.
- **Cycle Edit Meal** — BLL edit only if no OrderItem · PL `PUT /meals/{id}` · Test: ordered meal → 409, other restaurant's meal → 403/404.
- **Cycle Delete Meal (Withdraw)** — BLL Status = Withdrawn, same rule · PL `DELETE /meals/{id}` · Test: as above.
- **Cycle List my meals** — PL `GET /restaurants/me/meals` (paged).

### F8 Browse meals — FR-08 · NFR-05 · needs: F7
- **Cycle List available meals** — DAL `IMealRepository.SearchAvailableAsync` (Approved restaurant, Available, qty > 0, PickupUntil > now, text search, paged) · PL `GET /meals` · Test: expired / withdrawn / unapproved hidden.
- **Cycle Details Meal** — PL `GET /meals/{id}`.

### F9 Place order — FR-10.1, FR-11 · BR-01, BR-02, BR-02a, BR-03, BR-05, BR-12 · NFR-06, NFR-07 · needs: F8
- **Cycle Add Order**
  - DAL: `IOrderRepository`, `IFeeSettingRepository.GetCurrentAsync`.
  - BLL: `PlaceOrderRequest` + validator; `PricingCalculator` (BR-02: AwayFromZero, total rounded up); `OrderService.PlaceAsync` (one restaurant, recheck stock, 45-min lead, 15-min common window, reserve in transaction, snapshot fees, `Source = DonorPurchase`, optional RecommendationEventId, ExpectedTotal mismatch → 409 `TOTAL_CHANGED` with breakdown).
  - PL: `POST /orders`.
  - Test: all 200 cases of `price_test_vectors.json` match (400 → 457.44 with 2.5% + 2; 459.65 with the seed) · meal ending < 45 min → rejected · no 15-min common window → rejected · mixed restaurants rejected · not enough qty rejected · concurrent orders cannot oversell · fee snapshot unchanged after settings change.

### F10 Pay — FR-10.2 · BR-08 · NFR-03, NFR-06 · needs: F9
- **Cycle Add Payment (Start)** — DAL `IPaymentGateway` + `PaymobGateway` (auth, order, payment key) · BLL `PaymentService.StartAsync` (only PendingPayment, owner, `IdempotencyKey`, payment page expires with the reservation) · PL `POST /orders/{id}/pay` → payment URL · Test: wrong owner / wrong status.
- **Cycle Edit Payment (Webhook)** — BLL HMAC check, idempotent by TransactionRef, Payment Succeeded + Order Paid in one transaction · PL `POST /payments/paymob/webhook` (anonymous) · Test: bad HMAC rejected · duplicate webhook processed once · failed payment keeps PendingPayment.
- **Cycle Refund** — DAL Refunds · BLL `PaymentService.RefundAsync` (Failed → Refunded via a Refund row; full or partial, never above the captured amount; the amount is everything the donor paid for the order, gateway fee included, because the platform bears the fee (BR-08); Payment Refunded / PartiallyRefunded) · Test: only Failed orders refunded, once (same IdempotencyKey).

### F11 Cancel unpaid — FR-10.3 · BR-05 · needs: F9
- **Cycle Cancel Order** — BLL release reserved qty · PL `POST /orders/{id}/cancel` · Test: only PendingPayment, stock restored.

### F12 Restaurant handles orders — FR-07 · needs: F10
- **Cycle List restaurant orders** — PL `GET /restaurants/me/orders?status=` (paged).
- **Cycle Edit Order (Mark ready)** — BLL Paid → ReadyForPickup (T3), then offer to providers (BR-06; until F31 the offer order is the rules fallback) · PL `POST /orders/{id}/ready` · Test: wrong status / other restaurant.

### F13 Provider profile — FR-04.2 · BR-12 · needs: F5
- **Cycle Details / Edit Provider** — PL `GET/PUT /providers/me` (VehicleType, LocationConsent) · Test: VehicleType enum · location never stored without consent.

### F14 Delivery — FR-15, FR-16, FR-17.1 · BR-06, BR-10, BR-11 · NFR-04, NFR-07 · needs: F12, F13
- **Cycle List available orders** — DAL ReadyForPickup/Reassigned orders · PL `GET /deliveries/available` (no donor data, pickup info only).
- **Cycle Add Delivery (Accept)** — BLL create Delivery (AttemptNo), Order → Assigned, first accept wins (RowVersion + filtered UQ) · PL `POST /orders/{id}/accept` · Test: two providers accept at once → one wins · unapproved provider → 403.
- **Cycle Edit Delivery (Pickup)** — BLL Assigned → PickedUp, only own active delivery · PL `POST /deliveries/{id}/pickup` · Test: other provider rejected.
- **Cycle Capture token** — BLL one-time, time-limited token issued at pickup, stored hashed (`Delivery.CaptureTokenHash`) · PL `POST /deliveries/{id}/capture-token` · Test: reused or expired token rejected.
- **Cycle Add HandoverProof** — BLL file rules, upload, store **every attempt** (`AttemptNo`), pass it to `ProofReviewService` (until F30 the fallback applies: NeedsReview, order Delivered) · PL `POST /deliveries/{id}/proof` (multipart, field `photo`, ≤ 10 MB, capture token) · Test: no file / wrong type / > 10 MB / not PickedUp / no token rejected · second accepted attempt blocked by the filtered unique index.

### F15 Donor tracking — FR-12, FR-13 · NFR-02, NFR-04 · needs: F14
- **Cycle Details Order (Track)** — BLL timeline + provider name/phone only when Assigned or later · PL `GET /orders/{id}` · Test: other donor → 404 · phone hidden before Assigned.
- **Cycle Details HandoverProof** — PL `GET /orders/{id}/proof` (owner + Admin only, temporary URL, only Accepted / ApprovedByAdmin) · Test: hidden attempt → 404 for the donor.

### F16 Timers — FR-19 · BR-07, BR-08 · NFR-06 · needs: F10, F14
- **Cycle Order timers** — DAL `IOrderRepository.GetDueForTimersAsync` · BLL `OrderService.RunTimersAsync` (6 rules of BR-07; Failed → BR-08 by source) · PL `OrderTimerWorker` (every 1 min) · Test: one test per BR-07 rule · attempts reach Max → Failed → Refunded · delivery timeout flags provider.

### F17 In-app notifications — FR-20.1 (in-app part) · needs: F9
- **Cycle Add Notification** — BLL `NotificationService.NotifyAsync` called from order/account events · Test: each event creates the right notification.
- **Cycle List my notifications** — PL `GET /notifications` (paged).

---

## Phase 3 — Secondary

### F18 Recommendations — FR-09.1, FR-09.2, FR-22.4 · BR-13 · NFR-05 · needs: F8, F9
- **Cycle Areas** — BLL `AreaService` · PL `GET /areas` (donor, active only), `GET/POST/PUT /admin/areas` · Test: inactive area hidden.
- **Cycle Recommend** — DAL `IAiRecommendationClient` (`AI_BASE_URL`, `AI_API_KEY` in the `X-API-Key` header, 3 s timeout), `GetRecentOrders7d` · BLL `GetRecommendationsRequest` + validator (budget > 0, meals 1–100, optional active AreaId); payload exactly as `recommendations_request.json` (Available meals, Approved + Active restaurants, recentOrders7d, area lat/lng, fees, settings); fallback sorted by total via `PricingCalculator` · PL `POST /recommendations` · Test: request matches the contract file · example returns `recommendations_response.json` · AI stopped → fallback answers right after the 3 s timeout · suspended restaurant excluded · invalid input → 400.
- **Cycle Log recommendations** — DAL RecommendationRequests / RecommendationEvents · BLL save the request with its ModelVersionId, one Shown event per offer (also for the fallback), later Clicked / Selected / Paid / Delivered / Refunded · Test: an order placed from an offer links to its event.

### F19 Donation history — FR-14 · needs: F9
- **Cycle List my orders** — PL `GET /orders/mine` (paged, newest first; orders, multi-restaurant donations and donations to restaurants).

### F20 Reports — FR-23, FR-24 · BR-09, BR-08 · needs: F14, F10
- **Cycle Add Report** — BLL owner, Delivered, donor-placed orders only, ≤ 24 h after the photo became visible, one per order, Order → UnderReview · PL `POST /orders/{id}/report` · Test: 25 h → rejected · second report → 409.
- **Cycle List reports (Admin)** — PL `GET /admin/reports?status=`.
- **Cycle Edit Report (Decide)** — BLL Confirm → Failed → refund (+ optional provider suspend) / Reject → Delivered · PL `PUT /admin/reports/{id}` · Test: both paths.

### F21 Admin monitoring — FR-22.1, FR-22.3 · needs: F14
- **Cycle List all orders** — PL `GET /admin/orders` (filters: status, restaurant, date; paged).
- **Cycle Details order (Admin)** — includes deliveries and every photo attempt.
- **Cycle List flagged providers / Unflag** — PL `GET /admin/providers/flagged`, `PUT /admin/providers/{id}/flag`.

### F22 Fee settings — FR-21.1, FR-21.2 · BR-04 · needs: S2
- **Cycle Details current settings** — PL `GET /admin/settings`.
- **Cycle Add FeeSetting (Update)** — BLL insert new row with ranges validator · PL `PUT /admin/settings` · Test: old orders keep snapshot · out-of-range → 400.
- **Cycle RecommendationSettings** — PL `GET/PUT /admin/recommendation-settings` (insert new row, ranges per AI limits) · Test: out-of-range → 400.

### F23 Earnings & automatic payouts — FR-18, FR-22.2, BR-21 · needs: F14 (owner decision 2026-12-10: Paymob Payouts replaces manual settlements)
- **Cycle Details earnings (Provider)** — PL `GET /providers/me/earnings` (includes payouts from restaurant delivery funds).
- **Cycle Payouts** — DAL `IPayoutGateway` + `PaymobPayoutGateway` · BLL `PayoutService` (restaurant at pickup, provider on accepted photo; one per key) + `PayoutWorker` · PL wallet in `PUT /restaurants/me`, `PUT /providers/me` · Test: pickup creates the restaurant payout once · rejected photo pays the provider nothing.
- **Cycle List payouts** — PL `GET /providers/me/payouts`, `GET /restaurants/me/payouts`, `GET /admin/payouts?status=`, `POST /admin/payouts/{id}/retry`.

### F24 Notifications extras — FR-20.1 (email + push), FR-20.2, FR-20.3 · needs: F17
- **Cycle Edit Notification (Mark read)** — PL `PUT /notifications/{id}/read`, `PUT /notifications/read-all`.
- **Cycle Add DeviceToken** — DAL `IPushSender` + `FcmPushSender` · PL `POST /devices`, `DELETE /devices/{token}`.
- **Cycle Send email + push** — BLL send after save; failure logged, never rolls back · Test: sender failure does not fail the order action.

---

## Phase 4 — Donation and fund model

### F25 Multi-restaurant donation — FR-29, FR-30 · BR-02b, BR-05, BR-08, BR-15 · NFR-06 · needs: F10, F18
- **Cycle Optimize** — DAL `IAiOptimizationClient` (`POST /donations/optimize`, 3 s) · BLL `DonationService.PlanAsync` (re-price the plan with BR-02 / BR-02b; no plan or timeout → single-restaurant recommendations) · PL `POST /donations/plan` · Test: fee split adds up exactly to the gateway fee · AI down → fallback.
- **Cycle Add Donation** — BLL create Donation + child Orders, reserve all meals in one transaction, one Payment · PL `POST /donations`, `POST /donations/{id}/pay` · Test: one child out of stock → nothing reserved · webhook marks all children Paid.
- **Cycle Donation status** — BLL status from the children; failed child → partial refund · Test: Completed / PartiallyRefunded / Refunded paths.

### F26 Donate to a restaurant — FR-32 · BR-16 · needs: F10
- **Cycle Add RestaurantDonation** — BLL `RestaurantDonationService` (`Split(feeSetting)`, MealsAmount > 0) · PL `POST /restaurants/{id}/donations` → payment URL; after the webhook: two ledger entries + DonationThanks notification · Test: split adds up to the amount · amount too small → 400 · duplicate webhook adds entries once.

### F27 Delivery fund and meal credit — FR-33 · BR-17 · needs: F26
- **Cycle Ledger** — DAL `ILedgerRepository` (balances = Σ entries) · BLL `LedgerService` (payout from the fund, advance when empty, reimbursement from the next fund entry) · PL `GET /restaurants/me/ledger` · Test: entries never edited · advance reimbursed first.

### F28 Restaurant-sent orders — FR-34 · BR-18 · needs: F27, F14
- **Cycle Send meals** — BLL `OrderService.PlaceForRestaurantAsync` (Source RestaurantCredit / RestaurantSurplus, starts Paid, T22; credit taken from MealCredit) · PL `POST /restaurants/me/orders` · Test: credit too low → 409 · failed credit order returns the credit · failed surplus order ends Failed · provider paid from the fund on Accepted photo.

---

## Phase 5 — AI parts

### F29 Model versions — FR-31 · NFR-13 · needs: S2
- **Cycle ModelVersions** — BLL `ModelVersionService` (activate one per ModelType; learned model only after it beats the baseline) · PL `GET/POST /admin/models`, `PUT /admin/models/{id}/activate`, AI failure and fallback counts · Test: one active version per type.

### F30 Handover photo check — FR-17.2, FR-27 · BR-14 · NFR-04 · needs: F14, F29
- **Cycle Verify photo** — DAL `IAiProofClient` (`POST /proof/verify`, 5 s), ProofChecks · BLL `ProofReviewService` (accept → Accepted, order Delivered; retake → Retake, new attempt; third doubtful attempt or no AI reply → NeedsReview, order Delivered) · Test: each path · AI down → saved hidden · donor cannot see a hidden photo.
- **Cycle Admin photo review** — PL `GET /admin/proofs?status=NeedsReview`, `PUT /admin/proofs/{id}/review` · Test: ApprovedByAdmin becomes visible and the 24 h report window starts · RejectedByAdmin → order Failed → BR-08.

### F31 Delivery risk — FR-26 · BR-06, BR-19 · needs: F14, F29
- **Cycle Assess risk** — DAL `IAiDeliveryRiskClient` (`POST /delivery-risk`, 3 s), DeliveryRiskAssessments · BLL `DeliveryRiskService.AssessAsync` before every offer (T3, T5); offer lower risk first, a new provider gets at least 1 offer in every 5; no reply → deadline and workload rules · Test: order of offers · AI down → rules.

### F32 Surplus forecast — FR-25 · BR-19 · needs: F7, F29
- **Cycle Daily stats** — PL `POST /restaurants/me/daily-stats` · Test: SoldQty ≤ PreparedQty.
- **Cycle Forecast** — DAL `IAiForecastClient` (`POST /forecast/surplus`, 3 s), Forecasts · BLL `ForecastService` (per restaurant, no category; no reply → same-weekday baseline) · PL `GET /restaurants/me/forecast`, `GET /restaurants/by-surplus` (donor) · Test: forecast never changes stock · baseline marked.

### F33 Learning from outcomes — FR-28 · BR-13 · needs: F18, F29
- **Cycle Outcome events** — BLL add Paid / Delivered / Refunded events from order changes; export the training data without personal data · Test: every offer has a Shown event · FeatureSnapshot has no personal data.

### F35 Donor chatbot — FR-35 · BR-20 · NFR-04 · needs: recommendations, order tracking, F29
- **Cycle FAQ** — DAL `IFaqRepository` · BLL `FaqService` + validator · PL `GET/POST/PUT /admin/faq` · Test: only active entries reach the AI · Arabic / English only.
- **Cycle Chat** — DAL `IAiChatClient` (`POST /chat`, 3 s), `IChatRepository` · BLL `ChatService` (save message; send message + last 10 + areas + FAQ; run the action after validation and ownership check; never pay / cancel / refund) · PL `POST /chat`, `PUT /chat/messages/{id}/feedback` (donor only, 20 messages a minute) · Test: another donor's order is never shown · chat cannot pay or cancel · AI down → "not available" message · 21st message in a minute → 429.

### F34 Hardening — NFR-05, NFR-10, NFR-12
- **Cycle Indexes & performance check** — DAL indexes from CLASSES_SPECS · Test: list endpoints paged; AI calls p95 < 500 ms with seeded data, fallback right after the timeout.

---
Next: `ElwakeelBuild` → `plan Cycle 1 Foundations & accounts` (S1 skeleton done 2026-12-09)
