import { useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import { Pencil, Plus, Trash2 } from "lucide-react";
import Feedback from "../components/Feedback";
import StatusBadge from "../components/StatusBadge";
import { mealsApi } from "../services/api";
import { money, time, words } from "../utils/format";
import { loadAll } from "../utils/paging";
import { useAction } from "../utils/useAction";

// FR-06: every meal of the restaurant. A meal that someone ordered can no longer change (the API answers MEAL_HAS_ORDERS).
export default function MyMeals() {
  const navigate = useNavigate();
  const [meals, setMeals] = useState(null);
  const [error, setError] = useState("");
  const action = useAction();
  const load = () => loadAll(mealsApi.mine).then(setMeals).catch(e => setError(e.message));
  useEffect(() => { load(); }, []);

  async function withdraw(meal) {
    if (!window.confirm(`Withdraw ${meal.name}? Donors will no longer see it, and it cannot be listed again.`)) return;
    if (await action.run(() => mealsApi.withdraw(meal.id), `${meal.name} withdrawn.`)) load();
  }

  return <div className="page-stack">
    <div className="welcome-row"><div><span className="eyebrow">RESTAURANT WORKSPACE</span><h1>My meals</h1><p className="muted">You can edit or withdraw a meal until someone orders it.</p></div><button className="button button-primary" onClick={() => navigate("/restaurant/add-meal")}><Plus size={14}/> Add a meal</button></div>
    <Feedback error={error || action.error} done={action.done}/>
    {meals ? <section className="panel"><div className="table-wrap"><table>
      <thead><tr><th>Meal</th><th>Price</th><th>Available</th><th>Pickup until</th><th>Status</th><th></th></tr></thead>
      <tbody>{meals.map(m => <tr key={m.id}>
        <td><b>{m.name}</b></td><td>{money(m.discountedPrice)}<small>Was {money(m.originalPrice)}</small></td><td>{m.quantityAvailable} of {m.quantityListed}</td><td>{time(m.pickupUntil)}</td><td><StatusBadge>{words(m.status)}</StatusBadge></td>
        <td>{m.status !== "Withdrawn" && <div className="filter-row">
          <button className="button button-outline button-small" disabled={action.busy} onClick={() => navigate("/restaurant/edit-meal", { state: { meal: m } })}><Pencil size={12}/> Edit</button>
          <button className="button button-outline button-small" disabled={action.busy} onClick={() => withdraw(m)}><Trash2 size={12}/> Withdraw</button>
        </div>}</td>
      </tr>)}{!meals.length && <tr><td colSpan="6">No meals listed yet.</td></tr>}</tbody>
    </table></div></section> : !error && <p className="muted">Loading meals...</p>}
  </div>;
}
