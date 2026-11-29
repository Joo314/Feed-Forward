# AI service contract

Only the ASP.NET Core API calls these endpoints, with the header `X-API-Key`.
JSON uses camelCase, times are ISO 8601 with a time-zone offset, money has two decimals.
Timeout: 3 s for every endpoint, 5 s for `/proof/verify`. On any error or timeout the API uses
the fallback of Table 5.1 in the report; the user never sees an AI error.

| Endpoint | Owner | Status | Files |
|---|---|---|---|
| `POST /recommendations` | AI 2 | Implemented (reference) | `recommendations_request.json`, `recommendations_response.json`, `price_test_vectors.json` |
| `POST /proof/verify` | Mario | Implemented: quality, face, hand, hash. Package check: phase 4. Duplicate threshold: phase 5 | `proof_verify_response.json` |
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
| `reasons` | Every problem found: `FACE`, `POSSIBLE_FACE`, `LOW_QUALITY`, `DUPLICATE`, `NO_HAND`, `NO_PACKAGE` |
| `faceScore`, `handScore`, `packageScore` | 0 to 1; `packageScore` is null until the package detector exists |
| `facePlaces`, `handsCount` | Distinct places with a sure face; hands found |
| `perceptualHash` | Store it in `ProofChecks.PerceptualHash` and send it later in `priorHashes` |
| `nearestHashDistance` | Smallest Hamming distance to `priorHashes` (0 = same photo), null without hashes |
| `checks` | Which checks ran; a check that did not run never blocks a photo |
| `modelVersion` | Store it through `ModelVersions` |

Decision rules: a possible copy goes to review; a sure face or a poor photo asks for a retake;
a possible face in a good photo goes to review; a missing hand or package asks for a retake;
otherwise accept. **The API counts the attempts**: the third doubtful attempt, or no answer
within 5 s, is saved hidden as `NeedsReview` (Table 4.4, T3). Map `accept` / `retake` / `review`
to `HandoverProofs.Status` `Accepted` / `Retake` / `NeedsReview`, and store
`Accept` / `Retake` / `Review` in `ProofChecks.Status`.

## Prices

- One order: `price_test_vectors.json` (200 cases).
- Multi-restaurant plan: `plan_price_test_vectors.json` (200 cases). The gateway fee is charged
  once on the sum of the child subtotals and split in proportion to the subtotals, rounded to the
  piastre; the rounding difference goes to the largest child (lowest restaurant id on a tie).
  A failed child order is refunded its `total` (subtotal + its gateway fee share).
- Rounding: delivery and platform shares half away from zero
  (`MidpointRounding.AwayFromZero` in C#), total rounded up to the piastre.
