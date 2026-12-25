import { useEffect, useState } from "react";
import { Save } from "lucide-react";
import { adminApi } from "../services/api";

// [key, label, min, max, step]: the ranges and decimals the API accepts and stores.
const FEE_GROUPS = [
  ["Order fees", "Added to the meals' price on every new order.", [
    ["platformPercent", "Platform (%)", 0, 20, 0.01],
    ["gatewayPercent", "Payment gateway (%)", 0, 2.75, 0.0001],
    ["gatewayFixed", "Payment gateway fixed (EGP)", 0, 3, 0.01],
    ["deliveryPercent", "Delivery share of restaurant donations (%)", 0, 50, 0.01]]],
  ["Delivery points", "Points = base + points per km, kept between the minimum and the maximum.", [
    ["deliveryBasePoints", "Base points", 0, 500, 1],
    ["deliveryPointsPerKm", "Points per km", 0, 100, 0.01],
    ["deliveryMinPoints", "Minimum points", 0, 1000, 1],
    ["deliveryMaxPoints", "Maximum points", 1, 1000, 1],
    ["pointValue", "Value of one point (EGP)", 0.01, 100, 0.01]]],
  ["Time limits", "How long each step may take, in minutes. These also apply to orders already in progress.", [
    ["paymentTimeoutMin", "Donor pays within", 5, 60, 1],
    ["acceptTimeoutMin", "Delivery partner accepts within", 5, 120, 1],
    ["pickupTimeoutMin", "Pickup within", 5, 180, 1],
    ["deliveryTimeoutMin", "Delivery within", 10, 240, 1],
    ["maxReassignAttempts", "Delivery attempts per order", 1, 10, 1]]]
];
const RECOMMENDATION_GROUPS = [
  ["Meal and order rules", "Used now when donors browse and order meals.", [
    ["minLeadMinutes", "Minutes left before pickup ends, at least", 15, 240, 1],
    ["minOverlapMinutes", "Shared pickup time of the meals in an order (min), at least", 5, 120, 1]]],
  ["Ranking weights", "What matters more when meals are recommended. The three must add up to 1.", [
    ["swingCost", "Cost", 0, 1, 0.001],
    ["swingArea", "Distance", 0, 1, 0.001],
    ["swingUrgency", "Urgency", 0, 1, 0.001]]],
  ["Recommendation limits", "Saved for the AI recommendations. They have no effect until the AI service is connected.", [
    ["areaRadiusKm", "Search radius (km)", 0.01, 99.99, 0.01],
    ["savingsRange", "Savings range (0 to 1)", 0.001, 0.999, 0.001],
    ["urgencyHorizonMinutes", "Urgency horizon (min)", 30, 1440, 1],
    ["tieEpsilon", "Tie margin", 0, 0.2, 0.001],
    ["topK", "Number of recommendations", 1, 50, 1],
    ["maxRestaurantsPerDonation", "Restaurants per donation, at most", 1, 10, 1],
    ["optimizerTimeLimitMs", "Optimizer time limit (ms)", 100, 2500, 1]]]
];

const checkFees = v => v.deliveryMinPoints > v.deliveryMaxPoints ? "Minimum points must not be more than maximum points." : "";
// Whole thousandths, because 0.1 + 0.2 is not exactly 0.3 in JavaScript.
const checkWeights = v => Math.round((v.swingCost + v.swingArea + v.swingUrgency) * 1000) !== 1000 ? "The three ranking weights must add up to 1." : "";

// FR-21: every save is a new version, effective now (BR-04). Orders already placed keep the price they were made with.
export default function AdminSettings() {
  const [tab, setTab] = useState("fees");
  return <div className="page-stack">
    <div className="welcome-row"><div><span className="eyebrow">PLATFORM CONTROL CENTER</span><h1>Settings</h1><p className="muted">A change applies from the moment you save it. Orders already placed keep their price.</p></div><div className="form-actions">
      <button className={`button ${tab === "fees" ? "button-primary" : "button-outline"}`} onClick={() => setTab("fees")}>Fees and times</button>
      <button className={`button ${tab === "recommendation" ? "button-primary" : "button-outline"}`} onClick={() => setTab("recommendation")}>Recommendations</button>
    </div></div>
    {tab === "fees"
      ? <SettingsForm key="fees" groups={FEE_GROUPS} load={adminApi.fees} save={adminApi.saveFees} check={checkFees}/>
      : <SettingsForm key="recommendation" groups={RECOMMENDATION_GROUPS} load={adminApi.recommendationSettings} save={adminApi.saveRecommendationSettings} check={checkWeights}/>}
  </div>;
}

function SettingsForm({ groups, load, save, check }) {
  const fields = groups.flatMap(g => g[2]);
  const [saved, setSaved] = useState(null);
  const [values, setValues] = useState({});
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [done, setDone] = useState(false);

  function show(settings) {
    setSaved(settings);
    setValues(Object.fromEntries(fields.map(([key]) => [key, String(settings[key])])));
  }
  useEffect(() => {
    let current = true;
    load().then(s => { if (current) show(s); }).catch(e => { if (current) setError(e.message); });
    return () => { current = false; };
  }, []);

  const changed = saved ? fields.filter(([key]) => values[key] === "" || Number(values[key]) !== saved[key]) : [];

  async function submit(event) {
    event.preventDefault();
    const payload = Object.fromEntries(fields.map(([key]) => [key, Number(values[key])]));
    setDone(false);
    const problem = check(payload);
    setError(problem);
    if (problem) return;
    if (!window.confirm(`Save these changes?\n\n${changed.map(([key, label]) => `${label}: ${saved[key]} → ${payload[key]}`).join("\n")}`)) return;
    setBusy(true);
    try { show(await save(payload)); setDone(true); }
    catch (e) { setError(e.message); }
    finally { setBusy(false); }
  }

  if (!saved) return error ? <div className="form-error" dir="auto">{error}</div> : <p className="muted">Loading settings...</p>;
  return <form className="page-stack" onSubmit={submit}>
    {groups.map(([title, hint, items]) => <section className="panel" key={title}>
      <h2>{title}</h2><p className="muted settings-hint">{hint}</p>
      <div className="form-grid">{items.map(([key, label, min, max, step]) => <label key={key}>{label}
        <input type="number" required min={min} max={max} step={step} value={values[key]} onChange={e => { setValues(v => ({ ...v, [key]: e.target.value })); setDone(false); }}/>
      </label>)}</div>
    </section>)}
    {error && <div className="form-error" dir="auto">{error}</div>}
    {done && <p className="inline-success">Settings saved.</p>}
    <div className="form-actions settings-actions">
      <span className="type-pill">In effect since {new Date(saved.effectiveFrom).toLocaleString()}</span>
      <button type="button" className="button button-outline" disabled={busy || !changed.length} onClick={() => { show(saved); setError(""); }}>Undo changes</button>
      <button className="button button-primary" disabled={busy || !changed.length}><Save size={14}/> {busy ? "Saving..." : "Save"}</button>
    </div>
  </form>;
}
