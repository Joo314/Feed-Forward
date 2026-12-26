import { errorMessage, NETWORK_ERROR } from "../utils/errors";

const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL || "http://localhost:5031/api/v1").replace(/\/$/, "");

export class ApiError extends Error {
  constructor(message, status, data) { super(message); this.name = "ApiError"; this.status = status; this.data = data; }
}

const TOKEN_KEY = "ff_access_token";
export const SESSION_EXPIRED_EVENT = "ff:session-expired";

async function send(url, options) {
  try { return await fetch(url, options); }
  catch { throw new ApiError(NETWORK_ERROR, 0, null); }
}

// The access token lives 15 minutes. The refresh cookie is rotated and reusing an old one signs the user out everywhere,
// so only one refresh runs at a time, across tabs too. Returns false only when the session has really ended.
async function refreshSession(usedToken) {
  const run = async () => {
    const current = localStorage.getItem(TOKEN_KEY);
    if (current && current !== usedToken) return true;
    const response = await send(`${API_BASE_URL}/auth/refresh`, { method: "POST", credentials: "include", headers: { Accept: "application/json" } });
    const data = await response.json().catch(() => null);
    if (response.ok) { localStorage.setItem(TOKEN_KEY, data.accessToken); return true; }
    if (response.status !== 401) throw new ApiError(errorMessage(data, response.status), response.status, data);
    localStorage.removeItem(TOKEN_KEY);
    window.dispatchEvent(new Event(SESSION_EXPIRED_EVENT));
    return false;
  };
  return navigator.locks ? navigator.locks.request("ff-refresh", run) : run();
}

export async function apiRequest(path, options = {}, retried = false) {
  const token = localStorage.getItem(TOKEN_KEY);
  const isForm = options.body instanceof FormData;
  const headers = { Accept: "application/json", ...(token ? { Authorization: `Bearer ${token}` } : {}), ...options.headers };
  if (options.body && !isForm && typeof options.body !== "string") headers["Content-Type"] = "application/json";
  const response = await send(`${API_BASE_URL}${path.startsWith("/") ? path : `/${path}`}`, {
    ...options, credentials: "include", headers,
    body: options.body && !isForm && typeof options.body !== "string" ? JSON.stringify(options.body) : options.body
  });
  if (response.status === 401 && token && !retried && !path.startsWith("/auth/") && await refreshSession(token))
    return apiRequest(path, options, true);
  const raw = response.status === 204 ? "" : await response.text();
  let data = null;
  if (raw) { try { data = JSON.parse(raw); } catch { data = raw; } }
  if (!response.ok) {
    throw new ApiError(errorMessage(data, response.status), response.status, data);
  }
  return data;
}

const query = (values = {}) => {
  const params = new URLSearchParams();
  Object.entries(values).forEach(([key, value]) => { if (value !== undefined && value !== null && value !== "") params.set(key, value); });
  const text = params.toString(); return text ? `?${text}` : "";
};

export const authApi = {
  login: payload => apiRequest("/auth/login", { method: "POST", body: payload }),
  register: payload => apiRequest("/auth/register", { method: "POST", body: payload }),
  verifyEmail: payload => apiRequest("/auth/verify-email", { method: "POST", body: payload }),
  resendOtp: payload => apiRequest("/auth/resend-otp", { method: "POST", body: payload }),
  logout: () => apiRequest("/auth/logout", { method: "POST" }),
  me: () => apiRequest("/users/me"),
  forgotPassword: payload => apiRequest("/auth/forgot-password", { method: "POST", body: payload }),
  resetPassword: payload => apiRequest("/auth/reset-password", { method: "POST", body: payload }),
  changePassword: payload => apiRequest("/auth/change-password", { method: "POST", body: payload })
};

export const mealsApi = {
  list: params => apiRequest(`/meals${query({ Page: 1, PageSize: 24, ...params })}`),
  get: id => apiRequest(`/meals/${id}`),
  create: form => apiRequest("/meals", { method: "POST", body: form }),
  update: (id, form) => apiRequest(`/meals/${id}`, { method: "PUT", body: form }),
  withdraw: id => apiRequest(`/meals/${id}`, { method: "DELETE" }),
  mine: params => apiRequest(`/restaurants/me/meals${query({ Page: 1, PageSize: 50, ...params })}`)
};

export const ordersApi = {
  place: payload => apiRequest("/orders", { method: "POST", body: payload }),
  mine: params => apiRequest(`/orders${query({ Page: 1, PageSize: 30, ...params })}`),
  get: id => apiRequest(`/orders/${id}`),
  cancel: id => apiRequest(`/orders/${id}/cancel`, { method: "POST" }),
  payment: id => apiRequest(`/orders/${id}/payment`, { method: "POST" }),
  proof: id => apiRequest(`/orders/${id}/proof`),
  report: (id, reason) => apiRequest(`/orders/${id}/report`, { method: "POST", body: { reason } }),
  markReady: id => apiRequest(`/orders/${id}/ready`, { method: "POST" }),
  handover: id => apiRequest(`/orders/${id}/handover`, { method: "POST" }),
  deliveryQuote: (restaurantId, areaId) => apiRequest(`/orders/delivery-quote${query({ restaurantId, areaId })}`),
  priceQuote: params => apiRequest(`/orders/price-quote${query(params)}`),
  offered: () => apiRequest("/orders/offered"),
  accept: (id, payload = {}) => apiRequest(`/orders/${id}/accept`, { method: "POST", body: payload })
};

// FR-28: ranked offers of one restaurant each. FR-29, FR-30: one donation split across restaurants with one payment.
export const donationsApi = {
  recommend: payload => apiRequest("/recommendations", { method: "POST", body: payload }),
  plan: payload => apiRequest("/donations/plan", { method: "POST", body: payload }),
  place: payload => apiRequest("/donations", { method: "POST", body: payload }),
  get: id => apiRequest(`/donations/${id}`),
  payment: id => apiRequest(`/donations/${id}/payment`, { method: "POST" }),
  cancel: id => apiRequest(`/donations/${id}/cancel`, { method: "POST" })
};

export const areasApi = {
  list: () => apiRequest(`/areas${query({ Page: 1, PageSize: 50 })}`)
};

// Restaurants a donor can give money to (FR-32).
export const restaurantsApi = {
  list: params => apiRequest(`/restaurants${query({ Page: 1, PageSize: 50, ...params })}`),
  donate: (id, payload) => apiRequest(`/restaurants/${id}/donations`, { method: "POST", body: payload })
};

export const restaurantApi = {
  me: () => apiRequest("/restaurants/me"),
  update: payload => apiRequest("/restaurants/me", { method: "PUT", body: payload }),
  wallet: () => apiRequest("/restaurants/me/payout-wallet"),
  saveWallet: payload => apiRequest("/restaurants/me/payout-wallet", { method: "PUT", body: payload }),
  sendMeals: payload => apiRequest("/restaurants/me/orders", { method: "POST", body: payload }),
  meals: params => apiRequest(`/restaurants/me/meals${query({ Page: 1, PageSize: 30, ...params })}`),
  orders: params => apiRequest(`/restaurants/me/orders${query({ Page: 1, PageSize: 30, ...params })}`),
  ledger: params => apiRequest(`/restaurants/me/ledger${query({ Page: 1, PageSize: 30, ...params })}`),
  payouts: params => apiRequest(`/restaurants/me/payouts${query({ Page: 1, PageSize: 30, ...params })}`)
};

export const deliveryApi = {
  me: () => apiRequest("/providers/me"),
  update: payload => apiRequest("/providers/me", { method: "PUT", body: payload }),
  wallet: () => apiRequest("/providers/me/payout-wallet"),
  saveWallet: payload => apiRequest("/providers/me/payout-wallet", { method: "PUT", body: payload }),
  list: params => apiRequest(`/providers/me/deliveries${query({ Page: 1, PageSize: 30, ...params })}`),
  captureToken: id => apiRequest(`/deliveries/${id}/capture-token`, { method: "POST" }),
  uploadProof: (id, captureToken, photo) => { const form = new FormData(); form.append("captureToken", captureToken); form.append("photo", photo); return apiRequest(`/deliveries/${id}/proof`, { method: "POST", body: form }); },
  earnings: params => apiRequest(`/providers/me/earnings${query({ Page: 1, PageSize: 30, ...params })}`)
};

export const notificationsApi = {
  list: params => apiRequest(`/notifications${query(params)}`),
  markRead: id => apiRequest(`/notifications/${id}/read`, { method: "PUT" }),
  markAllRead: () => apiRequest("/notifications/read", { method: "PUT" })
};

export const adminApi = {
  accounts: params => apiRequest(`/admin/accounts${query({ Page: 1, PageSize: 50, ...params })}`),
  updateAccount: (id, payload) => apiRequest(`/admin/accounts/${id}/status`, { method: "PUT", body: payload }),
  orders: params => apiRequest(`/admin/orders${query(params)}`),
  order: id => apiRequest(`/admin/orders/${id}`),
  retryRefund: id => apiRequest(`/admin/orders/${id}/refund`, { method: "POST" }),
  platformFund: () => apiRequest("/admin/orders/platform-fund"),
  areas: params => apiRequest(`/admin/areas${query(params)}`),
  addArea: payload => apiRequest("/admin/areas", { method: "POST", body: payload }),
  updateArea: (id, payload) => apiRequest(`/admin/areas/${id}`, { method: "PUT", body: payload }),
  fees: () => apiRequest("/admin/settings"),
  saveFees: payload => apiRequest("/admin/settings", { method: "PUT", body: payload }),
  recommendationSettings: () => apiRequest("/admin/recommendation-settings"),
  saveRecommendationSettings: payload => apiRequest("/admin/recommendation-settings", { method: "PUT", body: payload }),
  proofs: params => apiRequest(`/admin/proofs${query(params)}`),
  proof: id => apiRequest(`/admin/proofs/${id}`),
  reviewProof: (id, status) => apiRequest(`/admin/proofs/${id}/review`, { method: "PUT", body: { status } }),
  overturnProof: id => apiRequest(`/admin/proofs/${id}/overturn`, { method: "POST" }),
  reports: params => apiRequest(`/admin/reports${query(params)}`),
  decideReport: (id, payload) => apiRequest(`/admin/reports/${id}`, { method: "PUT", body: payload }),
  flaggedProviders: params => apiRequest(`/admin/providers/flagged${query(params)}`),
  flagProvider: (id, payload) => apiRequest(`/admin/providers/${id}/flag`, { method: "PUT", body: payload }),
  payoutBalances: () => apiRequest("/admin/payouts/balances"),
  settlePayee: payload => apiRequest("/admin/payouts/settle", { method: "POST", body: payload })
};
