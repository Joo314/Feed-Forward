import { createContext, useContext, useEffect, useState } from "react";
import { authApi, SESSION_EXPIRED_EVENT } from "../services/api";

const AuthContext = createContext(null);
function normalizeRole(role) {
  if (typeof role === "number" || /^\d+$/.test(String(role ?? ""))) return ({ 0: "donor", 1: "restaurant", 2: "delivery", 3: "admin" })[Number(role)] || "donor";
  const value = String(role || "").toLowerCase();
  if (value.includes("donor")) return "donor";
  if (value.includes("restaurant")) return "restaurant";
  if (value.includes("delivery") || value.includes("provider")) return "delivery";
  if (value.includes("admin")) return "admin";
  return value;
}
const mapUser = u => ({ id: u.id, name: u.name, email: u.email, phone: u.phone, role: normalizeRole(u.role), isEmailVerified: u.isEmailVerified, isActive: u.isActive, approvalStatus: u.approvalStatus });

export function AuthProvider({ children }) {
  const [user, setUser] = useState(null);
  const [authReady, setAuthReady] = useState(false);

  useEffect(() => {
    let alive = true;
    async function restore() {
      const token = localStorage.getItem("ff_access_token");
      if (token) {
        try { const me = await authApi.me(); if (alive) setUser(mapUser(me)); }
        catch (error) { if (error.status === 401) localStorage.removeItem("ff_access_token"); }
      }
      if (alive) setAuthReady(true);
    }
    restore();
    return () => { alive = false; };
  }, []);

  useEffect(() => {
    const expire = () => setUser(null);
    window.addEventListener(SESSION_EXPIRED_EVENT, expire);
    return () => window.removeEventListener(SESSION_EXPIRED_EVENT, expire);
  }, []);

  useEffect(() => { if (user) localStorage.setItem("ff_user", JSON.stringify(user)); else localStorage.removeItem("ff_user"); }, [user]);

  async function login(email, password) {
    try {
      const response = await authApi.login({ login: email, password });
      if (!response?.accessToken || !response?.user) throw new Error("The API returned an incomplete login response.");
      localStorage.setItem("ff_access_token", response.accessToken);
      const loggedUser = mapUser(response.user); setUser(loggedUser);
      return { ok: true, user: loggedUser };
    } catch (error) { return { ok: false, message: error.message || "Login failed." }; }
  }

  async function register(form) {
    try {
      const payload = { name: form.name, email: form.email, password: form.password, phone: form.phone, role: form.role };
      if (form.role === "Restaurant") Object.assign(payload, { restaurantName: form.restaurantName, address: form.address, latitude: Number(form.latitude), longitude: Number(form.longitude) });
      if (form.role === "DeliveryProvider") Object.assign(payload, { vehicleType: form.vehicleType || "Motorcycle", locationConsent: Boolean(form.locationConsent) });
      await authApi.register(payload); return { ok: true };
    } catch (error) { return { ok: false, message: error.message || "Registration failed." }; }
  }
  async function verifyEmail(email, code) { try { await authApi.verifyEmail({ email, code }); return { ok: true }; } catch (error) { return { ok: false, message: error.message }; } }
  async function resendOtp(email) { try { await authApi.resendOtp({ email }); return { ok: true }; } catch (error) { return { ok: false, message: error.message }; } }
  async function logout() { try { await authApi.logout(); } catch (e) { console.warn("Logout API request failed", e); } finally { localStorage.removeItem("ff_access_token"); setUser(null); } }

  return <AuthContext.Provider value={{ user, authReady, login, register, verifyEmail, resendOtp, logout }}>{children}</AuthContext.Provider>;
}
export const useAuth = () => useContext(AuthContext);
