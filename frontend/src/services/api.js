const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL || "http://localhost:5031/api/v1").replace(/\/$/, "");

export class ApiError extends Error {
  constructor(message, status, data) { super(message); this.name = "ApiError"; this.status = status; this.data = data; }
}

export async function apiRequest(path, options = {}) {
  const token = localStorage.getItem("ff_access_token");
  const isForm = options.body instanceof FormData;
  const headers = { Accept: "application/json", ...(token ? { Authorization: `Bearer ${token}` } : {}), ...options.headers };
  if (options.body && !isForm && typeof options.body !== "string") headers["Content-Type"] = "application/json";
  const response = await fetch(`${API_BASE_URL}${path.startsWith("/") ? path : `/${path}`}`, {
    ...options, credentials: "include", headers,
    body: options.body && !isForm && typeof options.body !== "string" ? JSON.stringify(options.body) : options.body
  });
  const raw = response.status === 204 ? "" : await response.text();
  let data = null;
  if (raw) { try { data = JSON.parse(raw); } catch { data = raw; } }
  if (!response.ok) {
    const message = data?.detail || data?.title || data?.message || (typeof data === "string" ? data : `Request failed (${response.status})`);
    throw new ApiError(message, response.status, data);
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
  me: () => apiRequest("/users/me")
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
  markReady: id => apiRequest(`/orders/${id}/ready`, { method: "POST" }),
  offered: () => apiRequest("/orders/offered"),
  accept: (id, payload = {}) => apiRequest(`/orders/${id}/accept`, { method: "POST", body: payload })
};

export const restaurantApi = {
  me: () => apiRequest("/restaurants/me"),
  meals: params => apiRequest(`/restaurants/me/meals${query({ Page: 1, PageSize: 30, ...params })}`),
  orders: params => apiRequest(`/restaurants/me/orders${query({ Page: 1, PageSize: 30, ...params })}`),
  ledger: params => apiRequest(`/restaurants/me/ledger${query({ Page: 1, PageSize: 30, ...params })}`),
  payouts: params => apiRequest(`/restaurants/me/payouts${query({ Page: 1, PageSize: 30, ...params })}`)
};

export const deliveryApi = {
  list: params => apiRequest(`/providers/me/deliveries${query({ Page: 1, PageSize: 30, ...params })}`),
  pickup: id => apiRequest(`/deliveries/${id}/pickup`, { method: "POST" }),
  captureToken: id => apiRequest(`/deliveries/${id}/capture-token`, { method: "POST" }),
  uploadProof: (id, captureToken, photo) => { const form = new FormData(); form.append("captureToken", captureToken); form.append("photo", photo); return apiRequest(`/deliveries/${id}/proof`, { method: "POST", body: form }); },
  earnings: params => apiRequest(`/providers/me/earnings${query({ Page: 1, PageSize: 30, ...params })}`)
};

export const adminApi = {
  accounts: params => apiRequest(`/admin/accounts${query({ Page: 1, PageSize: 50, ...params })}`),
  updateAccount: (id, payload) => apiRequest(`/admin/accounts/${id}/status`, { method: "PUT", body: payload })
};
