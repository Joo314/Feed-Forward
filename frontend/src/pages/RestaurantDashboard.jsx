import { useEffect, useState } from "react";
import { useNavigate, useOutletContext } from "react-router-dom";
import { ArrowRight, Plus, Utensils, ShoppingBag, Wallet, TrendingUp } from "lucide-react";
import Pager from "../components/Pager";
import StatCard from "../components/StatCard";
import StatusBadge from "../components/StatusBadge";
import { restaurantApi, ordersApi } from "../services/api";
import { useAuth } from "../context/AuthContext";
import { money, time } from "../utils/format";

const ORDERS_PER_PAGE = 10;
const MEALS_SHOWN = 6;

export default function RestaurantDashboard() {
  const navigate = useNavigate();
  const { user } = useAuth();
  const { unread } = useOutletContext();
  const [page, setPage] = useState(1);
  const [version, setVersion] = useState(0);
  const [data, setData] = useState(null);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(null);

  // Also reloads when the bell finds something new, such as a paid order.
  useEffect(() => {
    let current = true;
    Promise.all([restaurantApi.me(), restaurantApi.meals({ PageSize: MEALS_SHOWN }), restaurantApi.orders({ Page: page, PageSize: ORDERS_PER_PAGE }), restaurantApi.ledger({ PageSize: 1 }), restaurantApi.payouts({ PageSize: 1 })])
      .then(([restaurant, meals, orders, ledger, earnings]) => { if (current) setData({ restaurant, meals, orders, ledger, earnings }); })
      .catch(e => { if (current) setError(e.message); });
    return () => { current = false; };
  }, [page, version, unread]);

  async function run(id, action) {
    setBusy(id); setError("");
    try { await action(id); setVersion(v => v + 1); }
    catch (e) { setError(e.message); }
    finally { setBusy(null); }
  }
  function handOver(id) {
    if (window.confirm(`Confirm you handed order #${id} to the delivery partner? Its money becomes available to you.`)) run(id, ordersApi.handover);
  }
  function actionFor(o) {
    if (o.status === "Paid") return <button className="button button-outline button-small" disabled={busy === o.id} onClick={() => run(o.id, ordersApi.markReady)}>{busy === o.id ? "Updating..." : "Mark ready"}</button>;
    if (o.status === "Assigned") return <button className="button button-primary button-small" disabled={busy === o.id} onClick={() => handOver(o.id)}>{busy === o.id ? "Confirming..." : "Handed to driver"}</button>;
    return "—";
  }

  return <div className="page-stack">
    <div className="welcome-row"><div><span className="eyebrow">RESTAURANT WORKSPACE</span><h1>Welcome, {data?.restaurant.name || user.name}.</h1><p className="muted">Your meals, orders and money.</p></div><button className="button button-primary" onClick={() => navigate("/restaurant/add-meal")}><Plus size={17}/> Add surplus meal</button></div>
    {error && <div className="form-error" dir="auto">{error}</div>}
    {!data && !error && <p className="muted">Loading your dashboard...</p>}
    {data && <>
      <section className="stats-grid">
        <StatCard icon={Utensils} label="Meals listed" value={String(data.meals.totalCount)} change="Since you joined" tone="green"/>
        <StatCard icon={ShoppingBag} label="Orders received" value={String(data.orders.totalCount)} change="Since you joined" tone="orange"/>
        <StatCard icon={Wallet} label="Meal credit" value={money(data.ledger.mealCredit)} change="From donations, for meals" tone="purple"/>
        <StatCard icon={TrendingUp} label="Delivery fund" value={money(data.ledger.deliveryFund)} change="From donations, for delivery" tone="pink"/>
        <StatCard icon={Wallet} label="Money on hold" value={money(data.earnings.onHoldTotal)} change="Paid by donors, until handover" tone="orange"/>
        <StatCard icon={Wallet} label="Available to withdraw" value={money(data.earnings.pendingTotal)} change="Ready for the admin to transfer" tone="green"/>
      </section>
      <div className="dashboard-columns">
        <section className="panel">
          <div className="section-heading compact-heading"><div><h2>Recent orders</h2><p className="muted">Orders received by your restaurant.</p></div></div>
          <div className="table-wrap"><table>
            <thead><tr><th>Order</th><th>Items</th><th>Amount</th><th>Status</th><th>Action</th></tr></thead>
            <tbody>{data.orders.items.map(o => <tr key={o.id}><td><b>#{o.id}</b><small>{time(o.createdAt)}</small></td><td>{o.items.map(i => `${i.quantity} × ${i.mealName}`).join(", ")}</td><td>{money(o.breakdown.totalAmount)}</td><td><StatusBadge>{o.status}</StatusBadge></td><td>{actionFor(o)}</td></tr>)}
              {!data.orders.items.length && <tr><td colSpan="5">No orders yet.</td></tr>}</tbody>
          </table></div>
          <Pager page={page} pages={Math.ceil(data.orders.totalCount / ORDERS_PER_PAGE)} onChange={setPage}/>
        </section>
        <aside className="panel">
          <div className="section-heading"><div><h2>Your meal listings</h2><p className="muted">Latest meals published.</p></div></div>
          {data.meals.items.map(m => <div className="approval-row" key={m.id}><div className="approval-info"><b>{m.name}</b><small>{m.quantityAvailable} available · {money(m.discountedPrice)}</small></div><StatusBadge>{m.status}</StatusBadge></div>)}
          {!data.meals.items.length && <p className="muted">No meals listed yet.</p>}
          <button className="text-button" onClick={() => navigate("/restaurant/meals")}>See and edit all meals <ArrowRight size={15}/></button>
        </aside>
      </div>
    </>}
  </div>;
}
