import { useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import { Send } from "lucide-react";
import Feedback from "../components/Feedback";
import { areasApi, mealsApi, restaurantApi } from "../services/api";
import { money, time } from "../utils/format";
import { loadAll } from "../utils/paging";
import { useAction } from "../utils/useAction";

// FR-34: the restaurant sends its own listed meals, paid from the meal credit donors gave it or as a gift.
export default function SendMeals() {
  const navigate = useNavigate();
  const [data, setData] = useState(null);
  const [error, setError] = useState("");
  const [source, setSource] = useState("RestaurantCredit");
  const [areaId, setAreaId] = useState("");
  const [quantities, setQuantities] = useState({});
  const action = useAction();

  useEffect(() => {
    let current = true;
    Promise.all([loadAll(mealsApi.mine), areasApi.list(), restaurantApi.ledger({ PageSize: 1 })])
      .then(([meals, areas, ledger]) => { if (current) setData({ meals: meals.filter(m => m.status === "Available" && m.quantityAvailable > 0 && new Date(m.pickupUntil) > new Date()), areas: areas.items, ledger }); })
      .catch(e => { if (current) setError(e.message); });
    return () => { current = false; };
  }, []);

  if (error) return <div className="form-error" dir="auto">{error}</div>;
  if (!data) return <p className="muted">Loading your meals...</p>;

  const chosen = data.meals.filter(m => Number(quantities[m.id]) > 0);
  const total = chosen.reduce((sum, m) => sum + m.discountedPrice * Number(quantities[m.id]), 0);
  const short = source === "RestaurantCredit" && total > data.ledger.mealCredit;

  async function submit(e) {
    e.preventDefault();
    if (!window.confirm(`Send ${chosen.map(m => `${quantities[m.id]} × ${m.name}`).join(", ")}?`)) return;
    const items = chosen.map(m => ({ mealId: m.id, quantity: Number(quantities[m.id]) }));
    if (await action.run(() => restaurantApi.sendMeals({ source, areaId: Number(areaId), items }))) navigate("/restaurant");
  }

  return <form className="page-stack" onSubmit={submit}>
    <div className="page-intro"><span className="eyebrow">GIVE FROM YOUR KITCHEN</span><h1>Send meals</h1><p className="muted">Send your listed meals to people in need. When the food is packed, mark the order ready from the dashboard. The delivery fee comes from your delivery fund; if the fund is not enough, the rest is recorded as an advance.</p></div>
    <section className="panel">
      <div className="form-grid">
        <label>Paid from<select value={source} onChange={e => setSource(e.target.value)}><option value="RestaurantCredit">Meal credit from donors ({money(data.ledger.mealCredit)})</option><option value="RestaurantSurplus">A gift from the restaurant</option></select></label>
        <label>Where should the meals go?<select required value={areaId} onChange={e => setAreaId(e.target.value)}><option value="">Choose an area</option>{data.areas.map(a => <option key={a.id} value={a.id}>{a.nameEn} · {a.nameAr}</option>)}</select></label>
      </div>
      <div className="table-wrap"><table>
        <thead><tr><th>Meal</th><th>Price</th><th>Pickup until</th><th>How many</th></tr></thead>
        <tbody>{data.meals.map(m => <tr key={m.id}><td><b>{m.name}</b><small>{m.quantityAvailable} available</small></td><td>{money(m.discountedPrice)}</td><td>{time(m.pickupUntil)}</td><td><input className="quantity-input" type="number" min={0} max={Math.min(100, m.quantityAvailable)} step={1} aria-label={`How many ${m.name}`} value={quantities[m.id] ?? ""} placeholder="0" onChange={e => setQuantities({ ...quantities, [m.id]: e.target.value })}/></td></tr>)}
          {!data.meals.length && <tr><td colSpan="4">You have no available meals. List a meal first.</td></tr>}</tbody>
      </table></div>
      {short && <div className="form-error">These meals cost more than your meal credit. Send fewer, or send them as a gift.</div>}
      <Feedback {...action}/>
      <div className="form-actions settings-actions"><span className="type-pill">Meals total {money(total)}</span><button className="button button-primary" disabled={action.busy || !chosen.length || short}><Send size={14}/> {action.busy ? "Sending..." : "Send meals"}</button></div>
    </section>
  </form>;
}
