import { useEffect, useState } from "react";
import { Save } from "lucide-react";
import Feedback from "../components/Feedback";
import StatusBadge from "../components/StatusBadge";
import { authApi, deliveryApi, restaurantApi } from "../services/api";
import { useAuth } from "../context/AuthContext";
import { useAction } from "../utils/useAction";

const ISSUERS = { Vodafone: "Vodafone Cash", Etisalat: "Etisalat Cash", Orange: "Orange Cash", BankWallet: "Bank wallet" };
const VEHICLES = { OnFoot: "On foot", Bicycle: "Bicycle", Motorcycle: "Motorcycle", Car: "Car" };

export default function Account() {
  const { user } = useAuth();
  const api = { restaurant: restaurantApi, delivery: deliveryApi }[user.role];
  return <div className="page-stack">
    <div className="page-intro"><span className="eyebrow">YOUR DETAILS</span><h1>My account</h1><p className="muted"><bdi>{user.name}</bdi> · {user.email} · {user.phone}</p></div>
    {api && <Loaded load={api.wallet}>{wallet => <WalletForm wallet={wallet} save={api.saveWallet}/>}</Loaded>}
    {user.role === "restaurant" && <Loaded load={restaurantApi.me}>{profile => <RestaurantForm profile={profile}/>}</Loaded>}
    {user.role === "delivery" && <Loaded load={deliveryApi.me}>{profile => <DeliveryForm profile={profile}/>}</Loaded>}
    <PasswordForm/>
  </div>;
}

// Shows a form only once its current values are here, so it never saves blanks over them.
function Loaded({ load, children }) {
  const [data, setData] = useState(null);
  const [error, setError] = useState("");
  useEffect(() => {
    let current = true;
    load().then(d => { if (current) setData(d); }).catch(e => { if (current) setError(e.message); });
    return () => { current = false; };
  }, []);
  if (error) return <div className="form-error" dir="auto">{error}</div>;
  return data ? children(data) : <p className="muted">Loading...</p>;
}

function Section({ title, hint, badge, action, onSubmit, children }) {
  return <form className="panel" onSubmit={e => { e.preventDefault(); onSubmit(); }}>
    <div className="section-heading"><h2>{title}</h2>{badge && <StatusBadge>{badge}</StatusBadge>}</div>
    <p className="muted settings-hint">{hint}</p>
    <div className="form-grid">{children}</div>
    <Feedback {...action}/>
    <div className="form-actions"><button className="button button-primary" disabled={action.busy}><Save size={14}/> {action.busy ? "Saving..." : "Save"}</button></div>
  </form>;
}

function WalletForm({ wallet, save }) {
  const [form, setForm] = useState({ walletNumber: wallet.walletNumber || "", issuer: wallet.issuer || "Vodafone" });
  const action = useAction();
  return <Section title="Payout wallet" hint={wallet.walletNumber || action.done ? "The admin sends your money to this mobile wallet." : "Add your mobile wallet so the admin can send you your money."} action={action} onSubmit={() => action.run(() => save(form), "Wallet saved.")}>
    <label>Wallet number<input type="tel" required pattern="01[0-9]{9}" title="11 digits starting with 01" maxLength={11} placeholder="01xxxxxxxxx" value={form.walletNumber} onChange={e => setForm({ ...form, walletNumber: e.target.value })}/></label>
    <label>Wallet type<select value={form.issuer} onChange={e => setForm({ ...form, issuer: e.target.value })}>{Object.entries(ISSUERS).map(([value, label]) => <option key={value} value={value}>{label}</option>)}</select></label>
  </Section>;
}

function RestaurantForm({ profile }) {
  const [form, setForm] = useState({ name: profile.name, address: profile.address, latitude: profile.latitude, longitude: profile.longitude });
  const action = useAction();
  const change = e => setForm({ ...form, [e.target.name]: e.target.value });
  return <Section title="Restaurant details" badge={profile.approvalStatus} hint={profile.reviewNote ? `Note from the admin: ${profile.reviewNote}` : "Donors see the name and address. The location sets the delivery distance."} action={action}
    onSubmit={() => action.run(() => restaurantApi.update({ ...form, latitude: Number(form.latitude), longitude: Number(form.longitude) }), "Restaurant details saved.")}>
    <label>Restaurant name<input name="name" required minLength={2} maxLength={150} value={form.name} onChange={change}/></label>
    <label>Address<input name="address" required minLength={5} maxLength={255} value={form.address} onChange={change}/></label>
    <label>Latitude<input name="latitude" type="number" step="any" min={-90} max={90} required value={form.latitude} onChange={change}/></label>
    <label>Longitude<input name="longitude" type="number" step="any" min={-180} max={180} required value={form.longitude} onChange={change}/></label>
  </Section>;
}

function DeliveryForm({ profile }) {
  const [form, setForm] = useState({ vehicleType: profile.vehicleType, locationConsent: profile.locationConsent });
  const action = useAction();
  return <Section title="Delivery details" badge={profile.approvalStatus} hint={profile.reviewNote ? `Note from the admin: ${profile.reviewNote}` : "How you deliver the orders."} action={action} onSubmit={() => action.run(() => deliveryApi.update(form), "Delivery details saved.")}>
    <label>Vehicle<select value={form.vehicleType} onChange={e => setForm({ ...form, vehicleType: e.target.value })}>{Object.entries(VEHICLES).map(([value, label]) => <option key={value} value={value}>{label}</option>)}</select></label>
    <label>Location<span className="check-row"><input type="checkbox" checked={form.locationConsent} onChange={e => setForm({ ...form, locationConsent: e.target.checked })}/> Use my location when I accept an order</span></label>
  </Section>;
}

const NO_PASSWORDS = { currentPassword: "", newPassword: "" };
function PasswordForm() {
  const { user, login } = useAuth();
  const [form, setForm] = useState(NO_PASSWORDS);
  const action = useAction();
  const change = e => setForm({ ...form, [e.target.name]: e.target.value });
  // A new password ends every session, this one included, so sign in again with it.
  async function save() {
    await authApi.changePassword(form);
    await login(user.email, form.newPassword);
    setForm(NO_PASSWORDS);
  }
  return <Section title="Password" hint="Changing it signs you out on your other devices." action={action} onSubmit={() => action.run(save, "Password changed.")}>
    <label>Current password<input name="currentPassword" type="password" autoComplete="current-password" required value={form.currentPassword} onChange={change}/></label>
    <label>New password<input name="newPassword" type="password" autoComplete="new-password" required minLength={8} maxLength={100} placeholder="At least 8 characters, with a letter and a number" value={form.newPassword} onChange={change}/></label>
  </Section>;
}
