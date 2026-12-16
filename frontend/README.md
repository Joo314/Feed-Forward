# Feed Forward Frontend

React + Vite frontend for the Feed Forward ASP.NET Core backend. This folder is the frontend-only integration deliverable; the backend project is not included or modified.

## Run locally

1. Start the backend API from `backend/FeedForward.API` using the HTTP profile (`http://localhost:5031`).
2. Copy `.env.example` to `.env` in this frontend folder. Confirm `VITE_API_BASE_URL=http://localhost:5031/api/v1` matches the API URL.
3. Run:

```bash
npm install
npm run dev
```

Open `http://localhost:5173`.

## Connected frontend features

- Authentication: register, email OTP verification, login, logout and session restoration through `GET /users/me`.
- Donor: available meal listing, order history, order creation and Paymob payment redirect.
- Restaurant: profile, own meals, incoming orders, mark-paid-order-ready, multipart meal creation and ledger.
- Delivery: offered orders, accept order, delivery list, pickup/capture-token/proof upload and earnings.
- All requests use `src/services/api.js`, include the access-token bearer header, and send cookies for refresh-token workflows.

## Configuration and notes

- Do not call the Python AI service directly from the browser. The backend owns authorization and business rules.
- Payment requires the backend Paymob configuration and a working webhook. The frontend redirects to the payment URL returned by the API; it does not collect card details.
- Image upload uses multipart form-data field names expected by the API (`image` for meals, `photo` and `captureToken` for delivery proof).
- The backend must allow the frontend origin (`http://localhost:5173`) through its CORS policy. No backend files were changed in this frontend-only update.
- Admin dashboard metrics and chatbot/AI recommendation experiences remain presentation/demo areas unless their corresponding API contract is connected in a later frontend-only pass.

## Build

```bash
npm run build
```
