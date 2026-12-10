# Feed Forward — Class Specs (v0.4)

> v0.4 (2026-11-30): AI team requirements applied: `DeliveryRiskAssessments.ReasonCodes` · `RecommendationSettings.MaxRestaurantsPerDonation` and `OptimizerTimeLimitMs` · `ProofChecks.Reasons`, `HandsCount`, `PerceptualHash`, `QualityOk` · `RestaurantDailyStats.PreparedQty` / `SoldQty` nullable (zero stored as 0, missing as NULL) · donor chatbot added (owner decision): ChatSessions, ChatMessages, FaqEntries → 32 tables.

> v0.3 (2026-11-26): rebuilt from the same data model as the report (Chen ERD, mapping, class diagram and Data Dictionary in Appendix A), so every name, type and length here equals the report. Owner decisions applied: one role per account (`Users.Role`, no Donor / Admin entities) · all five AI parts in scope, chatbot removed · multi-restaurant donations, "Donate to a restaurant", delivery fund and meal credit, restaurant-sent orders · every handover photo attempt kept, one accepted · forecast per restaurant (no category) · provider location optional, read at offer time with consent.

Source: docs/SRS.md v1.3. Every entity here = one table in the report's ERD (same names, same columns), plus the 3 chatbot tables. 32 tables.

## 0. Conventions
- `Id`: `int` identity PK. FKs: `<Entity>Id`, `int`; an administrator or donor FK points to `Users.Id` and is named by its role (`DonorId`, `AdminId`, `CreatedByAdminId`, `ReviewedByAdminId`).
- Money: `decimal(10,2)` EGP, always `decimal` in C#. Percent: `decimal(5,2)` (10.00 = 10%), except `GatewayPercent` `decimal(6,4)` (e.g. 2.7500). Coordinates: `decimal(9,6)`. AI probabilities and photo scores: `decimal(5,4)` (0..1).
- Rounding: `Math.Round(x, 2, MidpointRounding.AwayFromZero)`; the total is rounded **up** to the piastre (SRS BR-02).
- Names: entity singular PascalCase (`Meal`); table plural PascalCase, no underscores (`Meals`, `FeeSettings`, `RestaurantLedgerEntries`); columns PascalCase; booleans `Is…`; instants `…At`; windows `…From` / `…Until`.
- Constraint names (EF Core default style): `PK_<Table>`, `FK_<Table>_<RefTable>_<Column>`, `IX_<Table>_<Col1>_<Col2>`, unique index `UX_<Table>_<Cols>`, check `CK_<Table>_<Rule>`.
- Times: `DateTimeOffset` in C#, `datetimeoffset` in SQL, set with `DateTimeOffset.UtcNow`; JSON ISO 8601 with offset. `date` → `DateOnly`.
- Enums: stored as `nvarchar(30)` PascalCase strings (Fluent `HasConversion<string>()`); the Type column below names the C# enum. AI-contract UPPER_SNAKE / lower-case values are mapped only inside the AI clients.
- Config: one `IEntityTypeConfiguration<T>` per entity (Fluent API only, no attributes on entities).
- Delete: `Restrict` everywhere except owned children (OrderItems, RefreshTokens, EmailOtps, DeviceTokens, ChatMessages → `Cascade`). Money and AI history tables are insert-only.
- `RowVersion` (`rowversion`) on **Meal** and **Order** for concurrency (NFR-07).
- Validation = FluentValidation on request DTOs (NFR-08). "Validation" under an entity = rules for its DTOs.

## 1. Enums
| Enum | Values | Used by |
|---|---|---|
| UserRole | Donor, Restaurant, DeliveryProvider, Admin | User.Role |
| ApprovalStatus | Pending, Approved, Rejected, Suspended | DeliveryProvider.ApprovalStatus, Restaurant.ApprovalStatus |
| VehicleType | OnFoot, Bicycle, Motorcycle, Car | DeliveryProvider.VehicleType |
| MealStatus | Available, SoldOut, Withdrawn, Expired | Meal.Status |
| OrderStatus | PendingPayment, Paid, Cancelled, ReadyForPickup, Assigned, Reassigned, PickedUp, Delivered, UnderReview, Failed, Refunded | Order.Status |
| OrderSource | DonorPurchase, RestaurantCredit, RestaurantSurplus | Order.Source |
| DonationStatus | Pending, Active, Completed, PartiallyRefunded, Failed, Refunded | Donation.Status |
| PaymentStatus | Pending, Succeeded, Failed, Refunded, PartiallyRefunded | Payment.Status, RestaurantDonation.Status |
| DeliveryStatus | Active, Expired, Completed, Failed | Delivery.Status |
| ProofStatus | Pending, Accepted, Retake, NeedsReview, ApprovedByAdmin, RejectedByAdmin | HandoverProof.Status |
| LedgerAccount | DeliveryFund, MealCredit, Advance | RestaurantLedgerEntry.Account |
| ReportStatus | Pending, Confirmed, Rejected | Report.Status |
| PayeeType | Restaurant, DeliveryProvider | Payout.PayeeType |
| PayoutStatus | Pending, Sent, Failed, Cancelled | Payout.Status |
| WalletIssuer | Vodafone, Etisalat, Orange, BankWallet | Restaurant.PayoutIssuer, DeliveryProvider.PayoutIssuer |
| OtpPurpose | VerifyEmail, ResetPassword | EmailOtp.Purpose |
| ModelType | Forecast, DeliveryRisk, ProofCheck, Ranking, Optimization, Chat | ModelVersion.ModelType |
| ChatSessionStatus | Active, Closed | ChatSession.Status |
| ChatSender | Donor, Assistant | ChatMessage.Sender |
| ChatIntent | StartDonation, TrackOrder, ViewHistory, Faq, ReportProblem, HumanSupport, SmallTalk, OutOfScope | ChatMessage.Intent |
| ChatFeedback | Helpful, NotHelpful | ChatMessage.Feedback |
| RefundStatus | Pending, Succeeded, Failed | Refund.Status |
| ProofCheckStatus | Accept, Retake, Review | ProofCheck.Status |
| ForecastSource | Model, Baseline | Forecast.Status |
| ForecastHorizon | SameDay, NextDay | Forecast.Horizon |
| RecommendationEventType | Shown, Clicked, Selected, Paid, Delivered, Refunded | RecommendationEvent.EventType |
| NotificationType | OrderPaid, OrderReady, OrderAssigned, OrderPickedUp, OrderDelivered, OrderReassigned, OrderFailed, OrderRefunded, DonationThanks, PhotoNeedsReview, AccountApproved, AccountRejected, ReportDecided, PayoutSent, PayoutFailed | Notification.Type |

AI-only values (in the AI JSON, not stored as their own column): recommendation `isFallback`, risk `failureProbability`, proof `status` accept / retake / review → ProofCheckStatus, optimizer `status` OPTIMAL / FEASIBLE / INFEASIBLE.

---

## 2. Accounts and settings

### User (table `Users`)
Every account; one role per account.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| Name | nvarchar(100) | Full name |
| Email | nvarchar(150) | UQ; Login e-mail, unique; stored lower-case |
| PasswordHash | nvarchar(255) | PasswordHasher<T> hash |
| Phone | nvarchar(20) | UQ; Egyptian mobile, 11 digits starting 01; `^01[0-9]{9}$`; login by phone (not verified by a code) |
| Role | UserRole | Donor, Restaurant, DeliveryProvider, Admin |
| IsEmailVerified | bit | Set after the email OTP is confirmed; default false |
| IsActive | bit | False when suspended by an administrator; default true |
| CreatedAt | datetimeoffset | Registration time |

Relations: 1–1 Restaurant (UserId, owns) · 1–1 DeliveryProvider (UserId, owns) · 1–n RefreshToken (UserId, holds) · 1–n EmailOtp (UserId, verifies) · 1–n DeviceToken (UserId, registers) · 1–n Notification (UserId, receives) · 1–n FeeSetting (CreatedByAdminId, sets) · 1–n RecommendationSetting (CreatedByAdminId, sets) · 1–n Donation (DonorId, makes) · 1–n RestaurantDonation (DonorId, gives) · 1–n Order (DonorId, places) · 1–n HandoverProof (ReviewedByAdminId, reviews) · 1–n Report (DonorId, files) · 1–n Report (ReviewedByAdminId, reviews) · 1–n RecommendationRequest (DonorId, asks).
Validation: Register: Name 2-100 · Email valid, <= 150, unique · Password BR-12 · Phone `^01[0-9]{9}$`, unique · Role in UserRole; Role = Admin needs a valid admin registration code (`ADMIN_CODE_INVALID`) · Restaurant sends Name, Address, Latitude, Longitude · DeliveryProvider sends VehicleType and LocationConsent. Login: email or phone + password required.
Rules: FR-01, FR-03 · one role per account: a donor or an administrator is a Users row with that Role (no Donors / Admins tables) · login refused if `!IsEmailVerified` or `!IsActive` (ApprovalStatus is not checked at login) · ChangePassword revokes all refresh tokens (FR-01.5).

### Restaurant (table `Restaurants`)
Restaurant profile of a user with Role = Restaurant.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| UserId | int | FK User; UQ; Owner account (Users.Id) |
| Name | nvarchar(150) | Restaurant name |
| Address | nvarchar(255) | Pickup address |
| Latitude | decimal(9,6) | Pickup latitude; -90..90 |
| Longitude | decimal(9,6) | Pickup longitude; -180..180 |
| ApprovalStatus | ApprovalStatus | Pending, Approved, Rejected, Suspended; default Pending |
| ReviewNote | nvarchar(500) NULL | Administrator note |
| PayoutWallet | nvarchar(11) NULL | Mobile wallet number for automatic payouts (BR-21); 01xxxxxxxxx |
| PayoutIssuer | WalletIssuer NULL | Wallet provider; set together with PayoutWallet |

Relations: 1–n Meal (RestaurantId, lists) · 1–n RestaurantDonation (RestaurantId, receives) · 1–n Order (RestaurantId, fulfils) · 1–n RestaurantLedgerEntry (RestaurantId, has) · 1–n Payout (RestaurantId, paid) · 1–n RecommendationEvent (RestaurantId, shown in) · 1–n RestaurantDailyStat (RestaurantId, records) · 1–n Forecast (RestaurantId, forecast for).
Validation: Name 2-150 · Address 5-255 · latitude / longitude ranges.
Rules: FR-02, FR-04.1 · only Approved restaurants with an active user can list meals or appear in recommendations (BR-13) · the delivery fund, meal credit and advance balances are computed from RestaurantLedgerEntries (BR-17), never stored.

### DeliveryProvider (table `DeliveryProviders`)
Provider profile of a user with Role = DeliveryProvider.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| UserId | int | FK User; UQ; Owner account (Users.Id) |
| VehicleType | VehicleType | OnFoot, Bicycle, Motorcycle, Car |
| LocationConsent | bit | Provider allows location capture at offer time; default false |
| ApprovalStatus | ApprovalStatus | Pending, Approved, Rejected, Suspended; default Pending |
| ReviewNote | nvarchar(500) NULL | Administrator note |
| IsFlagged | bit | Flagged for administrator review; default false; set by the BR-07 delivery timeout or a confirmed report |
| FlagReason | nvarchar(255) NULL | Why the provider was flagged |
| PayoutWallet | nvarchar(11) NULL | Mobile wallet number for automatic payouts (BR-21); 01xxxxxxxxx |
| PayoutIssuer | WalletIssuer NULL | Wallet provider; set together with PayoutWallet |

Relations: 1–n Payout (ProviderId, paid) · 1–n Delivery (ProviderId, accepts) · 1–n DeliveryRiskAssessment (ProviderId, assessed).
Rules: FR-02, FR-04.2, FR-22.3 · only Approved, active providers get offers and can accept (BR-06) · the location is optional: only when LocationConsent = true it is read at offer time (input to delivery risk) and stored on the Delivery when the provider accepts.

### RefreshToken (table `RefreshTokens`)
Rotated refresh tokens (7 days), stored hashed.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| UserId | int | FK User |
| TokenHash | nvarchar(255) | UQ; SHA-256 of the token |
| ExpiresAt | datetimeoffset | Expiry time; CreatedAt + 7 days |
| CreatedAt | datetimeoffset | Issue time |
| RevokedAt | datetimeoffset NULL | Set on rotation, logout or password change |

Rules: FR-01.3 · valid = `RevokedAt == null && ExpiresAt > now` · reuse of a revoked token revokes all tokens of that user.

### EmailOtp (table `EmailOtps`)
6-digit email codes for email verification and password reset.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| UserId | int | FK User |
| Purpose | OtpPurpose | VerifyPhone, ResetPassword |
| CodeHash | nvarchar(255) | Hash of the code |
| ExpiresAt | datetimeoffset | 10 minutes after creation |
| Attempts | int | Wrong attempts so far; max 5, then invalid |
| UsedAt | datetimeoffset NULL | Set when the code is used |
| CreatedAt | datetimeoffset | Send time |

Validation: Code `^[0-9]{6}$`.
Rules: FR-01.2, FR-01.4 · a new OTP invalidates older unused ones of the same Purpose · resend at most once per 60 s · sent through `IEmailSender` (Gmail SMTP; Development without SMTP settings: written to the log).

### DeviceToken (table `DeviceTokens`)
Push notification tokens of a user's devices.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| UserId | int | FK User |
| Token | nvarchar(500) | UQ; FCM device token |
| CreatedAt | datetimeoffset | Registration time |

Rules: FR-20.3 · a token registered again moves to the current user.

### Notification (table `Notifications`)
In-app notifications (e-mail and push for key events).

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| UserId | int | FK User; Receiver (Users.Id) |
| OrderId | int NULL | FK Order; Related order (Orders.Id) |
| Type | NotificationType | OrderPaid, OrderDelivered, DonationThanks, ... |
| Title | nvarchar(100) | Short title |
| Message | nvarchar(500) | Text shown to the user |
| IsRead | bit | Read flag; default false |
| CreatedAt | datetimeoffset | Send time |

Rules: FR-20 · always saved; email and push are sent after the save, and a send failure is logged and never rolls back the order change.

### FeeSetting (table `FeeSettings`)
Fee and timer settings; a new row per change (BR-04).

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| DeliveryPercent | decimal(5,2) | Delivery share of the meals total; 0-50 (seed 10) |
| PlatformPercent | decimal(5,2) | Platform share (1%); 0-20 (seed 1) |
| GatewayPercent | decimal(6,4) | Gateway percent incl. tax; 0 to the Paymob rate (seed 2.7500), BR-02a |
| GatewayFixed | decimal(10,2) | Gateway fixed fee incl. tax; 0 to the Paymob fixed fee (seed 3.00), BR-02a |
| MaxReassignAttempts | int | Attempts before an order fails; 1-10 (seed 3) |
| PaymentTimeoutMin | int | Unpaid order cancelled after (10); 5-60, also the stock hold (BR-05) |
| AcceptTimeoutMin | int | No provider accepted after (15); 5-120 |
| PickupTimeoutMin | int | Not picked up after (30); 5-180 |
| DeliveryTimeoutMin | int | Not delivered after (60); 10-240 |
| EffectiveFrom | datetimeoffset | Row applies from this time |
| CreatedByAdminId | int NULL | FK User; Administrator who saved it (Users.Id); null for the seed row |

Rules: BR-02a, BR-04, FR-21.1 · insert only (never update); current = latest EffectiveFrom <= now · seed 10 / 1 / 2.75 / 3.00 / 3 / 10 / 15 / 30 / 60 (Delivery% / Platform% / Gateway% / GatewayFixed / MaxAttempts / the four timeouts) · Gateway values include any tax and are never above Paymob's real rate.

### RecommendationSetting (table `RecommendationSettings`)
Recommendation parameters; a new row per change (BR-13).

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| SwingCost | decimal(4,3) | AHP weight: cost; 0-1 (seed 0.5) |
| SwingArea | decimal(4,3) | AHP weight: area; 0-1 (seed 0.3) |
| SwingUrgency | decimal(4,3) | AHP weight: urgency; 0-1 (seed 0.2); the three weights sum to 1 |
| SavingsRange | decimal(4,3) | Savings normalisation; seed 0.30 |
| AreaRadiusKm | decimal(5,2) | Area preference radius; > 0 (seed 10) |
| MinLeadMinutes | int | Minimum lead before pickup (45) |
| MinOverlapMinutes | int | Minimum common pickup window (15) |
| UrgencyHorizonMinutes | int | Urgency horizon; seed 240 |
| TieEpsilon | decimal(4,3) | Tie threshold; seed 0.02 |
| TopK | int | Results returned; >= 1 (seed 5) |
| MaxRestaurantsPerDonation | int | Most restaurants in one multi-restaurant donation; >= 1 (seed 3) |
| OptimizerTimeLimitMs | int | Optimizer time limit sent to `/donations/optimize`; > 0 (seed 2000) |
| EffectiveFrom | datetimeoffset | Row applies from this time |
| CreatedByAdminId | int NULL | FK User; Administrator who saved it (Users.Id); null for the seed row |

Rules: BR-04, BR-13, FR-21.2 · insert only, current = latest EffectiveFrom <= now · `Validate()` checks every range and that the three weights sum to 1; the AI service applies the same limits (`ai_service/README.md`) · the stored weights are the raw AHP weights; the AI divides SwingCost by SavingsRange and then normalises the three to sum 1 (effective 0.769 / 0.138 / 0.092; no area → 0.893 / 0.107), see SRS BR-13.

## 3. Meals, donations, orders and payments

### Meal (table `Meals`)
Discounted surplus meals listed by a restaurant.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| RestaurantId | int | FK Restaurant |
| Name | nvarchar(100) | 3-100 characters |
| Description | nvarchar(500) NULL | Optional |
| ImageUrl | nvarchar(255) NULL | Optional image |
| OriginalPrice | decimal(10,2) | Price before discount; > 0 |
| DiscountedPrice | decimal(10,2) | 0 < price < OriginalPrice |
| QuantityListed | int | Quantity at listing, never changes |
| QuantityAvailable | int | Reserved atomically (BR-05); >= 0 |
| PickupFrom | datetimeoffset | Pickup window start |
| PickupUntil | datetimeoffset | Pickup window end; > PickupFrom, <= PickupFrom + 24 h |
| Status | MealStatus | Available, SoldOut, Withdrawn, Expired; default Available |
| CreatedAt | datetimeoffset | Listing time |
| RowVersion | rowversion | Optimistic concurrency |

Relations: 1–n OrderItem (MealId, ordered as).
Validation (Create / Edit): BR-12 · Name 3-100 · Description <= 500 · quantity 1-500 · PickupUntil > now · image JPEG/PNG <= 5 MB.
Index `IX_Meals_Status_PickupUntil`. DB checks `CK_Meals_DiscountedPriceBelowOriginal`, `CK_Meals_QuantityAvailableNotNegative`.
Rules: FR-05, FR-06 · QuantityListed = QuantityAvailable on create · edit / withdraw only if no OrderItem references the meal · QuantityAvailable = 0 → SoldOut · PickupUntil passed → Expired · window < 45 min → saved with a warning (not recommendable).

### Donation (table `Donations`)
Parent of a multi-restaurant donation: one payment, many child orders.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| DonorId | int | FK User; Donor (Users.Id) |
| RequestedQty | int | Meals the donor asked for |
| Budget | decimal(10,2) | Donor budget |
| Total | decimal(10,2) | Sum of the child order totals |
| GatewayFee | decimal(10,2) | Charged once, split across child orders |
| Status | DonationStatus | Pending, Active, Completed, PartiallyRefunded, Failed, Refunded; default Pending |
| CreatedAt | datetimeoffset | Creation time |

Relations: 1–n Order (DonationId, groups) · 1–n Payment (DonationId, paid by).
Rules: BR-02b, BR-05, BR-15, FR-29, FR-30 · created with all its child Orders in one transaction (all meals reserved or none) · one Payment for the whole donation · GatewayFee is charged once and split across the children in proportion to their subtotals (the last child takes the remainder) · Status follows the children: Completed (all delivered), PartiallyRefunded (some refunded), Refunded (all refunded), Failed (payment failed) · unpaid after PaymentTimeoutMin → Cancelled children, meals released.

### Order (table `Orders`)
One order = one restaurant (BR-01); a child of a Donation when multi-restaurant.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| DonorId | int NULL | FK User; Donor (Users.Id); null for restaurant orders |
| DonationId | int NULL | FK Donation; Parent donation (Donations.Id) |
| RestaurantId | int | FK Restaurant |
| Source | OrderSource | DonorPurchase, RestaurantCredit, RestaurantSurplus |
| Status | OrderStatus | One of the 11 OrderStatus values; default PendingPayment (Paid for restaurant-sent orders, T22) |
| MealsTotal | decimal(10,2) | Sum of UnitPrice x Quantity |
| DeliveryPercent | decimal(5,2) | Snapshot (BR-03) |
| PlatformPercent | decimal(5,2) | Snapshot (BR-03) |
| GatewayPercent | decimal(6,4) | Snapshot (BR-03) |
| GatewayFixed | decimal(10,2) | Snapshot (BR-03) |
| DeliveryShare | decimal(10,2) | Delivery amount |
| PlatformShare | decimal(10,2) | Platform amount |
| GatewayFee | decimal(10,2) | This order's gateway fee (its share when it is part of a donation) |
| TotalAmount | decimal(10,2) | Amount the donor pays for this order |
| AttemptCount | int | Delivery attempts so far; default 0 (BR-07) |
| StatusChangedAt | datetimeoffset | Last status change (timers) |
| CreatedAt | datetimeoffset | Creation time |
| PaidAt | datetimeoffset NULL | Payment time |
| ReadyAt | datetimeoffset NULL | Ready for pickup |
| DeliveredAt | datetimeoffset NULL | Delivery time |
| RowVersion | rowversion | Optimistic concurrency |

Relations: 1–n Notification (OrderId, about) · 1–n OrderItem (OrderId, contains) · 1–n Payment (OrderId, paid by) · 1–n Refund (OrderId, refund of) · 1–n RestaurantLedgerEntry (OrderId, uses credit) · 1–n Delivery (OrderId, delivered by) · 1–1 Report (OrderId, reported in) · 1–n RecommendationEvent (OrderId, results from) · 1–n DeliveryRiskAssessment (OrderId, assessed).
Validation (PlaceOrder): RestaurantId > 0 · Items 1..n, each MealId > 0, Quantity 1-100 · total meals 1-100 · all meals from RestaurantId · optional `ExpectedTotal` (different → 409 `TOTAL_CHANGED` with the new breakdown, FR-11) · optional `RecommendationEventId` (an offer shown to this donor for the same restaurant) · every meal's PickupUntil >= now + MinLeadMinutes (45) · the meals share >= MinOverlapMinutes (15) of pickup window.
Validation (PlaceForRestaurant, FR-34): Source in {RestaurantCredit, RestaurantSurplus} · meals of the calling restaurant · for RestaurantCredit the meal value <= the meal credit balance.
Index `IX_Orders_RestaurantId_CreatedAt`, `IX_Orders_Status_StatusChangedAt` (timers). DB check `CK_Orders_DonorRequiredForPurchase` (Source = DonorPurchase requires DonorId).
Rules: BR-01 to BR-08, BR-18 · state changes only through `OrderService`, following the SRS section 4 table (T0-T22); an invalid transition → 409 · every status change updates StatusChangedAt · restaurant-sent orders start as Paid (T22), have no donor and no report window.

### OrderItem (table `OrderItems`)
Meals inside an order.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| OrderId | int | FK Order |
| MealId | int | FK Meal |
| Quantity | int | 1-100 |
| UnitPrice | decimal(10,2) | Price copied at order time; = Meal.DiscountedPrice |

UQ (OrderId, MealId). Rules: BR-05 · reserve on create, release on Cancelled.

### Payment (table `Payments`)
A gateway payment; exactly one owner (order, donation or restaurant donation).

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| OrderId | int NULL | FK Order; Single-restaurant order |
| DonationId | int NULL | FK Donation; Multi-restaurant donation |
| RestaurantDonationId | int NULL | FK RestaurantDonation; Donation to a restaurant |
| Amount | decimal(10,2) | Amount charged |
| GatewayFee | decimal(10,2) | Fee charged once per payment |
| Status | PaymentStatus | Pending, Succeeded, Failed, Refunded, PartiallyRefunded; default Pending |
| GatewayOrderId | nvarchar(50) | Paymob order id |
| TransactionRef | nvarchar(100) NULL | Paymob transaction id; UQ (filtered, not null) |
| IdempotencyKey | nvarchar(64) | UQ; Stops a double payment |
| CreatedAt | datetimeoffset | Creation time |
| PaidAt | datetimeoffset NULL | Webhook confirmation time |

Relations: 1–n Refund (PaymentId, refunded by).
DB check `CK_Payments_OneOwner`: exactly one of OrderId, DonationId, RestaurantDonationId is set.
Rules: FR-10.2, NFR-03 · confirmed only by the Paymob webhook (HMAC verified) · a webhook with a known TransactionRef is ignored (idempotent) · at most one Succeeded payment per owner · the payment page expires with the stock reservation (BR-05).

### Refund (table `Refunds`)
Full or partial refund of a payment for one failed order.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| PaymentId | int | FK Payment |
| OrderId | int | FK Order; Failed order (Orders.Id) |
| Amount | decimal(10,2) | Never more than the amount captured; > 0 |
| Reason | nvarchar(200) | Why the refund was made |
| Status | RefundStatus | Pending, Succeeded, Failed; default Pending |
| RefundRef | nvarchar(100) NULL | Paymob refund id |
| IdempotencyKey | nvarchar(64) | UQ; Stops a double refund |
| CreatedAt | datetimeoffset | Creation time |

Rules: BR-08, FR-19, FR-30 · one Refund per failed order paid by a donor · Amount = everything the donor paid for that order, gateway fee included (the platform bears the fee; any fee the gateway keeps is a platform cost); for a child of a donation it is a partial refund of the parent payment · the sum of refunds of a payment never exceeds the amount captured · success → order Refunded (T19), Payment Refunded or PartiallyRefunded.

## 4. Funds, delivery and reports

### RestaurantDonation (table `RestaurantDonations`)
"Donate to a restaurant": money split into fund, platform, gateway fee and meal credit.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| DonorId | int | FK User; Donor (Users.Id) |
| RestaurantId | int | FK Restaurant |
| Amount | decimal(10,2) | Amount paid; > 0, must leave MealsAmount > 0 (BR-16) |
| DeliveryAmount | decimal(10,2) | DeliveryPercent to the delivery fund |
| PlatformAmount | decimal(10,2) | PlatformPercent (1%) to the platform |
| GatewayFee | decimal(10,2) | Gateway fee |
| MealsAmount | decimal(10,2) | Remainder to the restaurant meal credit |
| Status | PaymentStatus | Pending, Succeeded, Failed; default Pending |
| CreatedAt | datetimeoffset | Creation time |

Relations: 1–n Payment (RestaurantDonationId, paid by) · 1–n RestaurantLedgerEntry (RestaurantDonationId, funds).
Validation: RestaurantId of an Approved restaurant · Amount > 0 and large enough that MealsAmount > 0.
Rules: BR-16, FR-32 · `Split(feeSetting)`: DeliveryAmount = round(A·d, 2), PlatformAmount = round(A·f, 2), GatewayFee with the same p / c as BR-02, MealsAmount = the remainder · on a Succeeded payment two ledger entries are added (DeliveryFund +DeliveryAmount, MealCredit +MealsAmount) and the donor gets a thank-you notification (DonationThanks) · the donor tracks nothing after payment.

### RestaurantLedgerEntry (table `RestaurantLedgerEntries`)
Movements of a restaurant's delivery fund, meal credit and advances.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| RestaurantId | int | FK Restaurant |
| Account | LedgerAccount | DeliveryFund, MealCredit, Advance |
| Amount | decimal(10,2) | Positive = in, negative = out; <> 0 |
| Reason | nvarchar(200) | Donation, delivery payout, advance, reimbursement |
| RestaurantDonationId | int NULL | FK RestaurantDonation; Source donation |
| OrderId | int NULL | FK Order; Order that used the credit |
| DeliveryId | int NULL | FK Delivery; Delivery paid from the fund |
| CreatedAt | datetimeoffset | Entry time |

Rules: BR-17, FR-33 · insert only (never edited or deleted) · balance of an account = Σ Amount of its entries · entries: RestaurantDonation (+fund, +credit) · order from credit (−credit) · failed credit order (+credit back) · provider payout for a restaurant-sent order (−fund) · fund short → the platform still pays the provider (BR-21) and the shortfall is an Advance (+) owed by the restaurant, repaid (−Advance) first from the next donation's DeliveryAmount · failed credit order gets the credit back only if it failed before pickup.

### Payout (table `Payouts`)
Automatic money transfer from the platform to a restaurant or a provider wallet (Paymob Payouts, BR-21). Replaces the manual Settlements (owner decision 2026-12-10).

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| PayeeType | PayeeType | Restaurant, DeliveryProvider |
| RestaurantId | int NULL | FK Restaurant; Payee restaurant |
| ProviderId | int NULL | FK DeliveryProvider; Payee provider |
| OrderId | int | FK Order; Order the money is for |
| DeliveryId | int NULL | FK Delivery; Delivery paid (provider payouts) |
| Amount | decimal(10,2) | > 0 |
| Status | PayoutStatus | Pending, Sent, Failed, Cancelled (confirmed report); default Pending |
| IdempotencyKey | nvarchar(100) | UQ; `payout-restaurant-order-{orderId}` or `payout-provider-delivery-{deliveryId}`; sent as client_reference_id |
| WalletNumber | nvarchar(11) NULL | Wallet used when sent |
| GatewayRef | nvarchar(100) NULL | Paymob transaction_id |
| Attempts | int | Send attempts; default 0 |
| LastError | nvarchar(200) NULL | Short reason of the last failure (NO_WALLET, gateway status), never shown to users |
| CreatedAt | datetimeoffset | Creation time |
| DueAt | datetimeoffset | Not sent before; provider payouts of donor purchases wait the 24 h report window (BR-09) |
| SentAt | datetimeoffset NULL | Time Paymob confirmed |

DB check `CK_Payouts_PayeeMatchesType`: exactly one of RestaurantId / ProviderId is set, matching PayeeType. Index `IX_Payouts_Status_DueAt`.
Rules: BR-21, FR-18, FR-22.2 · one payout per key (created once, never duplicated) · only Status, WalletNumber, GatewayRef, Attempts, LastError and SentAt change after insert · sent by the payout worker while Paymob Payouts is configured; a payee without a wallet stays Pending (NO_WALLET) · after 5 failed attempts the payout is Failed and the admin sees it.

### Delivery (table `Deliveries`)
One row per delivery attempt; AttemptNo grows on reassignment.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| OrderId | int | FK Order |
| ProviderId | int | FK DeliveryProvider |
| AttemptNo | int | 1, 2, ... up to MaxReassignAttempts; >= 1 |
| Status | DeliveryStatus | Active, Expired, Completed, Failed; default Active |
| OfferLatitude | decimal(9,6) NULL | Provider location read at offer time, with consent |
| OfferLongitude | decimal(9,6) NULL | Provider location read at offer time, with consent |
| AssignedAt | datetimeoffset | Accept time |
| PickedUpAt | datetimeoffset NULL | Pickup time |
| DeliveredAt | datetimeoffset NULL | Delivery time |
| FailureReason | nvarchar(255) NULL | Why the attempt ended |
| CaptureTokenHash | nvarchar(255) NULL | One-time photo capture token, hashed (BR-11) |
| CaptureTokenExpiresAt | datetimeoffset NULL | Capture token expiry |

Relations: 1–n RestaurantLedgerEntry (DeliveryId, paid from fund) · 1–n HandoverProof (DeliveryId, proved by).
UQ (OrderId, AttemptNo) · filtered UQ on OrderId where Status = Active (at most one active delivery per order).
Rules: BR-06, BR-07, FR-15 to FR-17 · created by the first Accept · the capture token is one-time and time-limited, stored hashed (BR-11).

### HandoverProof (table `HandoverProofs`)
Every handover photo attempt is kept; only one per delivery is accepted.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| DeliveryId | int | FK Delivery |
| AttemptNo | int | Photo attempt number; 1-3 per delivery |
| ImageUrl | nvarchar(255) | Private storage URL |
| StoragePublicId | nvarchar(150) | Storage key |
| Status | ProofStatus | Pending, Accepted, Retake, NeedsReview, ApprovedByAdmin, RejectedByAdmin; default Pending |
| TakenAt | datetimeoffset | In-app capture time |
| ReviewedByAdminId | int NULL | FK User; Administrator who reviewed a hidden photo (Users.Id) |
| ReviewedAt | datetimeoffset NULL | Review time |

Relations: 1–n ProofCheck (ProofId, checked by).
Validation: file required (field `photo`), JPEG/PNG, <= 10 MB, taken with the in-app camera with a valid capture token (BR-11).
Filtered UQ on DeliveryId where Status in {Accepted, ApprovedByAdmin} (one accepted photo per delivery).
Rules: BR-11, BR-14, FR-17, FR-27 · every attempt is kept · only the active delivery's provider, only when the order is PickedUp · up to 3 attempts; the third doubtful attempt or no AI reply within 5 s → NeedsReview (hidden) · visible to the donor (or the restaurant for restaurant-sent orders) only when Accepted or ApprovedByAdmin, through a temporary URL; other attempts are seen by the admin only.

### Report (table `Reports`)
Donor report of an undelivered order (one per order, within 24 h).

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| OrderId | int | FK Order; UQ |
| DonorId | int | FK User; Reporter (Users.Id) |
| Reason | nvarchar(500) | 10-500 characters |
| Status | ReportStatus | Pending, Confirmed, Rejected; default Pending |
| ReviewedByAdminId | int NULL | FK User; Administrator (Users.Id) |
| AdminNote | nvarchar(500) NULL | Decision note |
| SuspendProvider | bit | Suspend the provider on confirm; default false |
| CreatedAt | datetimeoffset | Report time |
| ReviewedAt | datetimeoffset NULL | Decision time |

Rules: BR-09, FR-23, FR-24 · only the order's donor, only Delivered orders placed by a donor, within 24 h of the photo becoming visible · Confirm → order Failed → BR-08, optional provider suspension · Reject → order Delivered.

## 5. AI and recommendations

### Area (table `Areas`)
Areas a donor may prefer in a recommendation (not a delivery address).

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| NameAr | nvarchar(100) | Arabic name |
| NameEn | nvarchar(100) | English name |
| Latitude | decimal(9,6) | Centre latitude; -90..90 |
| Longitude | decimal(9,6) | Centre longitude; -180..180 |
| IsActive | bit | Shown to donors; default true |

Relations: 1–n RecommendationRequest (AreaId, preferred in).
Unique: NameAr · NameEn.
Rules: FR-22.4 · donors see active areas only · an area is a preference, not an address (BR-10).

### ModelVersion (table `ModelVersions`)
Every trained or rule-based model in use (FR-31).

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| ModelType | ModelType | Forecast, DeliveryRisk, ProofCheck, Ranking, Optimization, Chat |
| Version | nvarchar(20) | Semantic version |
| ArtifactUri | nvarchar(500) | Where the artifact is stored |
| TrainingPeriod | nvarchar(50) | Data period used |
| Metrics | nvarchar(max) | JSON: MAE, PR-AUC, NDCG@5, ... |
| ActivatedAt | datetimeoffset | When it went live |

Relations: 1–n RecommendationRequest (ModelVersionId, ranks) · 1–n RecommendationEvent (ModelVersionId, scores) · 1–n Forecast (ModelVersionId, produces) · 1–n DeliveryRiskAssessment (ModelVersionId, scores) · 1–n ProofCheck (ModelVersionId, checks).
Rules: FR-31, NFR-13 · one active version per ModelType (the latest ActivatedAt) · a learned model is activated only after it beats the baseline on validation.

### RecommendationRequest (table `RecommendationRequests`)
A donor's recommendation request.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK; sent to the AI as `requestId` |
| DonorId | int | FK User; Donor (Users.Id) |
| AreaId | int NULL | FK Area; Preferred area |
| ModelVersionId | int NULL | FK ModelVersion; Ranker used; null when the fallback ran |
| Budget | decimal(10,2) | Budget > 0 |
| MealsCount | int | 1-100 |
| IsFallback | bit | Rule-based fallback used |
| CreatedAt | datetimeoffset | Request time |

Relations: 1–n RecommendationEvent (RequestId, logs).
Validation (GetRecommendations DTO): Budget > 0 · MealsCount 1-100 · AreaId null or an active area.
Rules: FR-09, BR-13 · ModelVersionId null and IsFallback = true when the AI fails or times out (3 s).

### RecommendationEvent (table `RecommendationEvents`)
Shown / clicked / selected / paid events per candidate (Learning to Rank data).

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| RequestId | int | FK RecommendationRequest |
| RestaurantId | int | FK Restaurant; Candidate restaurant |
| OrderId | int NULL | FK Order; Order created from it |
| ModelVersionId | int NULL | FK ModelVersion |
| ShownPosition | int | Rank shown to the donor |
| Score | decimal(8,5) NULL | Ranker score |
| FeatureSnapshot | nvarchar(max) | JSON features at decision time |
| EventType | RecommendationEventType | Shown, Clicked, Selected, Paid, Delivered, Refunded |
| EventAt | datetimeoffset | Event time |

Rules: BR-13, FR-28 · one Shown row per offer returned to the donor, then Clicked / Selected / Paid / Delivered / Refunded rows as the outcome happens · FeatureSnapshot holds no personal data (BR-19) · an order placed from an offer stores the event's OrderId.

### RestaurantDailyStat (table `RestaurantDailyStats`)
Daily production and sales per restaurant (forecast training data, no category).

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| RestaurantId | int | FK Restaurant |
| BusinessDate | date | Business day |
| CutoffAt | datetimeoffset | Measurement time (avoids leakage) |
| PreparedQty | int NULL | Prepared until cutoff; 0 stored as 0, missing as NULL |
| SoldQty | int NULL | Sold until cutoff; 0 stored as 0, missing as NULL |
| SafeSurplusQty | int NULL | Target, recorded after closing |
| IsHoliday | bit | Public holiday |
| IsRamadan | bit | Ramadan day |
| TemperatureC | decimal(4,1) NULL | Weather from Open-Meteo (free, no key) |
| RecordedAt | datetimeoffset | Entry time |

Unique: (RestaurantId, BusinessDate, CutoffAt).
Validation: PreparedQty >= 0 when given · SoldQty between 0 and PreparedQty when both are given · CutoffAt on BusinessDate.
Rules: FR-25.1 · entered by the restaurant · SafeSurplusQty is recorded after closing (the training target).

### Forecast (table `Forecasts`)
Predicted safe surplus per restaurant and day; never added to stock.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| RestaurantId | int | FK Restaurant |
| ModelVersionId | int NULL | FK ModelVersion |
| TargetDate | date | Day predicted |
| Horizon | ForecastHorizon | SameDay, NextDay |
| PredictedQty | int | Predicted meals |
| LowerBound | int | Interval low |
| UpperBound | int | Interval high |
| Status | ForecastSource | Model, Baseline |
| CreatedAt | datetimeoffset | Prediction time |

Rules: FR-25, BR-19 · per restaurant, no meal category · LowerBound <= PredictedQty <= UpperBound · no AI reply → Status = Baseline (same weekday average) · advice only, never added to stock.

### DeliveryRiskAssessment (table `DeliveryRiskAssessments`)
Failure probability of an order / provider pair before assignment.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| OrderId | int | FK Order |
| ProviderId | int | FK DeliveryProvider |
| ModelVersionId | int NULL | FK ModelVersion |
| FailureProbability | decimal(5,4) | 0-1 |
| ReasonCodes | nvarchar(200) NULL | AI reason codes, comma-separated (e.g. LOW_TIME_LEFT) |
| AssessedAt | datetimeoffset | Assessment time |

Rules: FR-26, BR-06, BR-19 · one row per (order, eligible provider) before the offer, requested at T3 and T5 with history up to the decision time only · no AI reply → rules (deadline and workload), ModelVersionId null · a risk value never penalises a provider on its own · a new provider gets at least 1 offer in every 5, whatever the risk (BR-06).

### ProofCheck (table `ProofChecks`)
AI check of one handover photo attempt.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| ProofId | int | FK HandoverProof |
| ModelVersionId | int NULL | FK ModelVersion |
| Status | ProofCheckStatus | Accept, Retake, Review |
| FaceScore | decimal(5,4) | Face detected score; 0..1 |
| HandScore | decimal(5,4) | Hand score; 0..1 |
| PackageScore | decimal(5,4) | Meal package score; 0..1 |
| DuplicateFlag | bit | Near-duplicate of an earlier photo |
| Reasons | nvarchar(200) NULL | Comma-separated: FACE, NO_HAND, NO_PACKAGE, LOW_QUALITY, DUPLICATE |
| HandsCount | int | Hands found; >= 0 |
| PerceptualHash | char(16) | Photo fingerprint for duplicate checks |
| QualityOk | bit | Photo sharp and bright enough |
| CheckedAt | datetimeoffset | Check time |

Rules: FR-27, BR-14 · one row per checked photo attempt · Accept → attempt Accepted · Retake → attempt Retake (attempt < 3) · Review → attempt NeedsReview.

## 5a. Donor chatbot

### ChatSession (table `ChatSessions`)
One chat conversation of a signed-in donor.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| UserId | int | FK User; the donor (Users.Id, Role = Donor) |
| StartedAt | datetimeoffset | First message time |
| LastMessageAt | datetimeoffset | Latest message time |
| Status | ChatSessionStatus | Active, Closed; default Active |

Relations: 1–n ChatMessage (SessionId, contains).
Rules: FR-35, BR-20 · donors only · a donor sees only their own sessions.

### ChatMessage (table `ChatMessages`)
One message in a chat session (donor or assistant).

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| SessionId | int | FK ChatSession (Cascade) |
| Sender | ChatSender | Donor, Assistant |
| Text | nvarchar(500) | 1-500 chars |
| Intent | ChatIntent NULL | Intent returned by the AI for a donor message |
| Feedback | ChatFeedback NULL | Donor feedback on an assistant reply |
| CreatedAt | datetimeoffset | Message time |

Index: IX_ChatMessages_SessionId_CreatedAt.
Validation (SendChatMessage): Text required, 1-500 chars.
Rules: FR-35, BR-20 · the last 10 messages of the session are sent to the AI with the new one · deleted after a retention period *(team decision pending)*.

### FaqEntry (table `FaqEntries`)
Approved questions and answers; the chatbot answers general questions only from here.

| Property | Type | Rules |
|---|---|---|
| Id | int | PK |
| QuestionAr | nvarchar(300) | Arabic question |
| AnswerAr | nvarchar(1000) | Arabic answer |
| QuestionEn | nvarchar(300) | English question |
| AnswerEn | nvarchar(1000) | English answer |
| Category | nvarchar(50) | Topic (e.g. Payment, Delivery) |
| IsActive | bit | Sent to the chatbot; default 1 |
| UpdatedByAdminId | int | FK User; Administrator who last changed it (Users.Id) |
| UpdatedAt | datetimeoffset | Last change |

Validation: all four texts required, Arabic / English only (BR-12).
Rules: FR-35 · managed by the admin · only active entries are sent to the AI.

---

## 6. DAL — Repositories (no Unit of Work)
- `IGenericRepository<T>`: `GetByIdAsync, GetAllAsync, Add, Update, Delete, SaveChangesAsync` (Add / Update / Delete only stage; SaveChangesAsync writes everything staged in the request). Paging: `PageData<T>` + `ToPageAsync`.
- Specific: `IUserRepository` (GetByEmail, GetByPhone) · `IMealRepository` (GetAvailable, paged search) · `IOrderRepository` (GetWithDetails, GetDueForTimers) · `IDonationRepository` (GetWithChildren) · `IDeliveryRepository` (GetActiveByOrder) · `IHandoverProofRepository` (GetAttempts, GetNeedsReview) · `ILedgerRepository` (GetBalances, GetEntries) · `IFeeSettingRepository` (GetCurrent) · `IRecommendationSettingRepository` (GetCurrent) · `IRestaurantRepository` (GetRecentOrders7d) · `IAreaRepository` (GetActive) · `IModelVersionRepository` (GetActive(type)) · `IForecastRepository` (GetLatest(restaurant), RankBySurplus) · `IChatRepository` (GetSession, GetLastMessages(session, 10)) · `IFaqRepository` (GetActive).
- No Unit of Work (owner decision 2026-12-09): all repositories share the scoped `AppDbContext`, so one `SaveChangesAsync()` is one transaction. Cycle 1 repositories: User, Restaurant, DeliveryProvider, RefreshToken, EmailOtp, Seed, Health.

## 7. BLL — Services
| Service | Uses | FRs |
|---|---|---|
| AuthService | `IEmailSender` (through OtpService) | FR-01, FR-03 |
| AccountReviewService (admin) | | FR-02, FR-22.3 |
| RestaurantService | | FR-04.1 |
| DeliveryProviderService | | FR-04.2 |
| MealService | `IFileStorage` | FR-05, FR-06, FR-08 |
| PricingCalculator (static, shared by orders, donations and the recommendation fallback) | | BR-02, BR-02b, FR-11 |
| RecommendationService | `IAiRecommendationClient` | FR-09, FR-28 |
| AreaService | | FR-22.4 |
| OrderService (pricing + state machine) | `PricingCalculator` | FR-07, FR-10.1, FR-10.3, FR-12 to FR-14, FR-34 |
| DonationService (multi-restaurant) | `IAiOptimizationClient`, `PricingCalculator` | FR-29, FR-30 |
| RestaurantDonationService | `PricingCalculator`, `LedgerService` | FR-32 |
| LedgerService | | FR-33, BR-17 |
| PaymentService | `IPaymentGateway` | FR-10.2, BR-08 |
| DeliveryService | `IFileStorage` | FR-15 to FR-18 |
| DeliveryRiskService | `IAiDeliveryRiskClient` | FR-26 |
| ProofReviewService | `IAiProofClient` | FR-17.2, FR-27 |
| ForecastService | `IAiForecastClient` | FR-25 |
| ModelVersionService | | FR-31 |
| ChatService (donor chatbot; runs the action itself after checking ownership) | `IAiChatClient`, `RecommendationService`, `OrderService` | FR-35 |
| FaqService (admin) | | FR-35 |
| ReportService | | FR-23, FR-24 |
| SettingsService | | FR-21 |
| PayoutService | `IPayoutGateway` | FR-18, FR-22.2, BR-21 |
| AdminService (monitoring queries) | | FR-22.1 |
| NotificationService | `IEmailSender`, `IPushSender` | FR-20 |
| OrderTimerWorker (BackgroundService, every 1 min) | `OrderService` | FR-19, BR-07 |

External services (inside `FeedForward.DAL/External`): `IPaymentGateway`→PaymobGateway · `IFileStorage`→CloudinaryStorage · `IEmailSender`→SmtpEmailSender (LogEmailSender in Development until SMTP is set) · `IPushSender`→FcmPushSender.

AI clients (one per AI part, timeout 3 s except the photo check 5 s; fallback in SRS BR-19):
| Interface → class | Endpoint | Fallback |
|---|---|---|
| `IAiRecommendationClient` → HttpAiRecommendationClient | `POST /recommendations` | list sorted by total price, `IsFallback = true` |
| `IAiForecastClient` → HttpAiForecastClient | `POST /forecast/surplus` | same-weekday average, Status = Baseline |
| `IAiDeliveryRiskClient` → HttpAiDeliveryRiskClient | `POST /delivery-risk` | deadline and workload rules |
| `IAiProofClient` → HttpAiProofClient | `POST /proof/verify` | attempt NeedsReview (hidden) |
| `IAiOptimizationClient` → HttpAiOptimizationClient | `POST /donations/optimize` | single-restaurant recommendations |
| `IAiChatClient` → HttpAiChatClient | `POST /chat` | "The assistant is not available now" message and the normal screen buttons |

All AI clients read `AI_BASE_URL` / `AI_API_KEY`, send camelCase JSON exactly as `api_contract` (no personal data), validate the reply, record the model version, and map UPPER_SNAKE / lower-case values to C# enums. AI errors are logged and never returned to the client.
