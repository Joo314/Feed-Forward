import { Fragment, useEffect, useState } from "react";
import { HandHeart, X } from "lucide-react";
import OrderDetails from "../components/OrderDetails";
import Pager from "../components/Pager";
import StatCard from "../components/StatCard";
import StatusBadge from "../components/StatusBadge";
import { adminApi } from "../services/api";
import { money, time, words } from "../utils/format";

const PAGE_SIZE = 20;
const STATUSES = ["PendingPayment", "Paid", "ReadyForPickup", "Assigned", "Reassigned", "PickedUp", "Delivered", "UnderReview", "Failed", "Refunded", "Cancelled"];
const NO_FILTERS = { status: "", from: "", to: "", restaurant: null };

// The date inputs are local days; the API reads "from <= created < to", so "to" is the start of the next day.
function dayStart(day, plusDays = 0) {
  if (!day) return undefined;
  const [y, m, d] = day.split("-").map(Number);
  return new Date(y, m - 1, d + plusDays).toISOString();
}

// FR-22.1: every order, with its delivery attempts and handover photos.
export default function AdminOrders() {
  const [filters, setFilters] = useState(NO_FILTERS);
  const [page, setPage] = useState(1);
  const [result, setResult] = useState({ items: [], totalCount: 0 });
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [openId, setOpenId] = useState(null);
  const [fund, setFund] = useState(null);

  useEffect(() => { adminApi.platformFund().then(setFund).catch(e => setError(e.message)); }, []);

  const badRange = filters.from && filters.to && filters.from > filters.to;

  useEffect(() => {
    if (badRange) return;
    let current = true;
    setLoading(true); setError(""); setOpenId(null);
    adminApi.orders({
      Status: filters.status, RestaurantId: filters.restaurant?.id,
      From: dayStart(filters.from), To: dayStart(filters.to, 1), Page: page, PageSize: PAGE_SIZE
    })
      .then(r => { if (current) setResult(r); })
      .catch(e => { if (current) { setError(e.message); setResult({ items: [], totalCount: 0 }); } })
      .finally(() => { if (current) setLoading(false); });
    return () => { current = false; };
  }, [filters, page, badRange]);

  function change(values) { setFilters(f => ({ ...f, ...values })); setPage(1); }
  const pages = Math.max(1, Math.ceil(result.totalCount / PAGE_SIZE));
  const filtered = filters.status || filters.from || filters.to || filters.restaurant;

  return <div className="page-stack">
    <div className="welcome-row"><div><span className="eyebrow">PLATFORM CONTROL CENTER</span><h1>Orders</h1><p className="muted">Follow every order. Open one to see its price, delivery attempts and handover photos.</p></div><span className="type-pill">{result.totalCount} orders</span></div>
    {fund && <div className="stats-grid platform-fund"><StatCard icon={HandHeart} label="Kept for new donations" value={money(fund.amount)} change={`From ${fund.orders} failed ${fund.orders === 1 ? "order" : "orders"} the donors did not track`}/></div>}
    <section className="panel">
      <div className="form-grid admin-filters">
        <label>Status<select value={filters.status} onChange={e => change({ status: e.target.value })}><option value="">All statuses</option>{STATUSES.map(s => <option key={s} value={s}>{words(s)}</option>)}</select></label>
        <label>From<input type="date" value={filters.from} onChange={e => change({ from: e.target.value })}/></label>
        <label>To<input type="date" value={filters.to} onChange={e => change({ to: e.target.value })}/></label>
      </div>
      {filtered && <div className="filter-row admin-active-filters">
        {filters.restaurant && <button className="filter-chip selected" onClick={() => change({ restaurant: null })}>{filters.restaurant.name} <X size={11}/></button>}
        <button className="filter-chip" onClick={() => change(NO_FILTERS)}>Clear filters</button>
      </div>}
      {badRange && <div className="form-error">The start date must not be after the end date.</div>}
      {error && <div className="form-error" dir="auto">{error}</div>}
      {loading && !badRange ? <p className="muted">Loading orders...</p> : <div className="table-wrap"><table>
        <thead><tr><th>Order</th><th>Restaurant</th><th>Status</th><th>Total</th><th>Created</th><th></th></tr></thead>
        <tbody>{result.items.map(o => <Fragment key={o.id}>
          <tr>
            <td><b>#{o.id}</b><small>{words(o.source)}</small></td>
            <td><button className="link-button" title="Show only this restaurant" onClick={() => change({ restaurant: { id: o.restaurantId, name: o.restaurantName } })}>{o.restaurantName}</button></td>
            <td><StatusBadge>{words(o.status)}</StatusBadge></td>
            <td><b>{money(o.breakdown.totalAmount)}</b></td>
            <td>{time(o.createdAt)}</td>
            <td><button className="button button-outline button-small" aria-expanded={openId === o.id} onClick={() => setOpenId(openId === o.id ? null : o.id)}>{openId === o.id ? "Close" : "Details"}</button></td>
          </tr>
          {openId === o.id && <tr><td colSpan="6"><OrderDetails id={o.id}/></td></tr>}
        </Fragment>)}{!result.items.length && !error && <tr><td colSpan="6">{filtered ? "No orders match these filters." : "No orders yet."}</td></tr>}</tbody>
      </table></div>}
      <Pager page={page} pages={pages} disabled={loading} onChange={setPage}/>
    </section>
  </div>;
}
