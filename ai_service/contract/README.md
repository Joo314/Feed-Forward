# AI service contract

Only the ASP.NET Core API calls these endpoints, with the header `X-API-Key`.
JSON uses camelCase, times are ISO 8601 with a time-zone offset, money has two decimals.
Timeout: 3 s for every endpoint, 5 s for `/proof/verify`. On any error or timeout the API uses
the fallback of Table 5.1 in the report; the user never sees an AI error.

| Endpoint | Owner | Status | Files |
|---|---|---|---|
| `POST /recommendations` | AI 2 | Implemented (reference) | `recommendations_request.json`, `recommendations_response.json`, `price_test_vectors.json` |
| `POST /proof/verify` | Mario | Implemented: quality, face, hand, Feed Forward box held by the hand, hash. Duplicate threshold: phase 5 | `proof_verify_response.json` |
| `POST /donations/optimize` | Mario | **Draft** (phase 7) | `optimize_request.json`, `optimize_response.json`, `plan_price_test_vectors.json` |
| `POST /forecast/surplus` | AI 1 | Not started | - |
| `POST /delivery-risk` | AI 1 | Not started | - |
| `POST /chat` | AI 2 | **Draft**, needs supervisor approval | `chat_request.json`, `chat_response.json` |
| `GET /health` | Mario | Implemented, no key | - |

## `POST /proof/verify`

Request: `multipart/form-data`

| Field | Type | Rule |
|---|---|---|
| `photo` | file | JPEG or PNG, at most 10 MB and 60 million pixels |
| `priorHashes` | text, optional | Comma-separated `perceptualHash` values (16 hex characters, at most 5000) of earlier proofs: the same provider's proofs and all accepted proofs of the last 30 days |

Response: see `proof_verify_response.json`.

| Field | Meaning |
|---|---|
| `decision` | `accept`, `retake` or `review` (Section 5.14) |
| `reasons` | Every problem found: `FACE`, `POSSIBLE_FACE`, `LOW_QUALITY`, `DUPLICATE`, `NO_HAND`, `NO_PACKAGE`, `NOT_OURS` (a package, but not a Feed Forward box), `NOT_HELD` (no hand touches our box), `DOUBTFUL_BRAND` (probably our box; a person checks) |
| `faceScore`, `handScore`, `packageScore` | 0 to 1 |
| `brandScore` | 0 to 1, how sure the AI is that the package is a Feed Forward box; null when no package was found |
| `facePlaces`, `handsCount` | Distinct places with a sure face; hands found |
| `perceptualHash` | Store it in `ProofChecks.PerceptualHash` and send it later in `priorHashes` |
| `nearestHashDistance` | Smallest Hamming distance to `priorHashes` (0 = same photo), null without hashes |
| `checks` | Which checks ran; a check that did not run never blocks a photo |
| `modelVersion` | Store it through `ModelVersions` |

Decision rules: a possible copy goes to review; a sure face or a poor photo asks for a retake;
a possible face in a good photo goes to review; a missing hand or package, a package that is not
our box, or a box no hand touches asks for a retake; a doubtful box in an otherwise good photo goes
to review; otherwise accept. **The API counts the attempts**: the third doubtful attempt, or no answer
within 5 s, is saved hidden as `NeedsReview` (Table 4.4, T3). Map `accept` / `retake` / `review`
to `HandoverProofs.Status` `Accepted` / `Retake` / `NeedsReview`, and store
`Accept` / `Retake` / `Review` in `ProofChecks.Status`.

### Handover photo security (agreed by the team, 2026-12-05)

| # | Rule | Owner |
|---|---|---|
| 1 | **In-app camera only, rear camera.** No gallery or file picker on the handover screen. | Mobile |
| 2 | **Preview before sending.** After capture the courier sees the photo and the AI result, then taps *Confirm* or *Retake*. Only a confirmed photo counts as an attempt. | Mobile + API |
| 3 | **Live check during preview.** The app sends the photo to `POST /proof/verify` right after capture and shows the reasons in plain words (face visible, no hand, no meal, too dark, already used). The AI answers within 5 s; target 2 s. | Mobile + API |
| 4 | **Photo size.** The app resizes so the long side is 1280 px, JPEG quality 85, before upload. | Mobile |
| 5 | **One-time capture token.** When the courier opens the handover screen, the API issues a random token bound to the order and the courier, valid 10 minutes and usable once. An upload without a valid token, or with a used one, is refused before the AI is called. | API |
| 6 | **Capture place.** The app sends the device location at capture time. The API accepts it only within 300 m of the delivery address, then discards the location; it is never stored. | Mobile + API |
| 7 | **Capture time from the server.** The API records the time it received the photo; the phone clock and EXIF times are ignored. | API |
| 8 | **Faces are never stored.** A photo with `FACE` or `POSSIBLE_FACE` is answered and then deleted at once; only its `ProofChecks` row is kept. If such a photo is the third attempt and goes to review, the admin sees only a copy with every face area blurred (the response will list face boxes for this; phase 6). An accepted photo is stored with all metadata (EXIF, GPS) removed. | API |
| 9 | **Three attempts.** After the third confirmed attempt that is not accepted, the order goes to `NeedsReview` for an admin (Table 4.4, T3). | API |
| 10 | **Copies and screen photos.** `priorHashes` catches reused photos; a screen-recapture check is added in phase 5. | AI |

## Prices

- One order: `price_test_vectors.json` (200 cases).
- Multi-restaurant plan: `plan_price_test_vectors.json` (200 cases). The gateway fee is charged
  once on the sum of the child subtotals and split in proportion to the subtotals, rounded to the
  piastre; the rounding difference goes to the largest child (lowest restaurant id on a tie).
  A failed child order is refunded its `total` (subtotal + its gateway fee share).
- Rounding: delivery and platform shares half away from zero
  (`MidpointRounding.AwayFromZero` in C#), total rounded up to the piastre.
