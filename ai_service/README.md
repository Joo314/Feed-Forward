# Feed Forward AI service

Python 3.13 + FastAPI. One service for the AI components of the report (Chapter 5).
Only the ASP.NET Core API calls it, with the header `X-API-Key`. The contract for the
backend is in [`contract/README.md`](contract/README.md).

| Folder | What is inside |
|---|---|
| `app/main.py` | Endpoints, API key, size limits |
| `app/photo.py` | Handover photo check (`POST /proof/verify`) |
| `app/optimizer.py` | Multi-restaurant donation optimizer, CP-SAT (`POST /donations/optimize`) |
| `app/pricing.py` | Price of a multi-restaurant plan (one gateway fee, delivery fee per child) |
| `app/registry.py` | Model versions in use (`GET /models`), checked against the model files at start-up |
| `app/engine.py` | Recommendation reference logic and single-order price (`POST /recommendations`) |
| `app/schemas.py` | Request and response models |
| `app/models/` | Model files, their sources and `model_versions.json` |
| `contract/` | JSON examples and shared price test cases for the backend |
| `tests/` | pytest suite |
| `evaluation/` | Measurement scripts and results (photos are not stored here) |
| `tools/` | Scripts that regenerate the contract files; `box_test.py` measures the photo check on a test set; `photo_live.py` opens a local page to try it with a camera |

## Run (PowerShell)

```powershell
python -m venv .venv
.venv\Scripts\python -m pip install -r requirements.txt
$env:FEEDFORWARD_API_KEY = "<at least 16 characters, the same value as in the API>"
.venv\Scripts\python -m uvicorn app.main:app --port 8000
```

Swagger: `http://localhost:8000/docs`. Health (no key): `GET /health`.

## Test

```powershell
.venv\Scripts\python -m pytest
```

GitHub Actions runs the same tests on every pull request that touches `ai_service/`.

## Rules for everyone who adds a module

- One module per component (`forecast`, `risk`, `recommend`, `chat`, `proof`, `optimize`).
- Every answer has `modelVersion`; the API stores it through `ModelVersions`.
- No personal data in requests, no photos or private data in the repository, no keys in code.
- A learned model goes live only after it beats its baseline on validation data.
- Never report an accuracy that was not measured; write the data size and source next to it.
