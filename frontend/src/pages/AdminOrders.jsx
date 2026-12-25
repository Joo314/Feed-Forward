import { Fragment, useEffect, useState } from "react";
import { ChevronLeft, ChevronRight, Image, X } from "lucide-react";
import StatusBadge from "../components/StatusBadge";
import { adminApi } from "../services/api";

const PAGE_SIZE = 20;
const STATUSES = ["PendingPayment", "Paid", "ReadyForPickup", "Assigned", "Reassigned", "PickedUp", "Delivered", "UnderReview", "Failed", "Refunded", "Cancelled"];
const NO_FILTERS = { status: "", from: "", to: "", restaurant: null };

const words = value => String(value).replace(/([a-z])([A-Z])/g, "$1 $2");
const money = value => `EGP ${Number(value).toFixed(2)}`;
const time = value => value ? new Date(value).toLocaleString() : "—";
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
      {pages > 1 && <div className="form-actions admin-pager">
        <button className="button button-outline button-small" disabled={page <= 1 || loading} onClick={() => setPage(page - 1)}><ChevronLeft size={14}/> Previous</button>
        <span className="type-pill">Page {page} of {pages}</span>
        <button className="button button-outline button-small" disabled={page >= pages || loading} onClick={() => setPage(page + 1)}>Next <ChevronRight size={14}/></button>
      </div>}
    </section>
  </div>;
}

function OrderDetails({ id }) {
  const [order, setOrder] = useState(null);
  const [error, setError] = useState("");
  useEffect(() => {
    let current = true;
    adminApi.order(id).then(o => { if (current) setOrder(o); }).catch(e => { if (current) setError(e.message); });
    return () => { current = false; };
  }, [id]);

  if (error) return <div className="form-error" dir="auto">{error}</div>;
  if (!order) return <p className="muted">Loading order #{id}...</p>;
  const b = order.breakdown;
  return <div className="order-details">
    <div>
      <h3>Meals</h3>
      {order.items.map(i => <Row key={i.mealId} label={`${i.quantity} × ${i.mealName}`} value={money(i.quantity * i.unitPrice)}/>)}
      <Row label="Meals total" value={money(b.mealsTotal)}/>
      <Row label={`Delivery · ${b.deliveryPoints} points${b.distanceKm != null ? ` · ${b.distanceKm} km` : ""}`} value={money(b.deliveryShare)}/>
      <Row label="Platform" value={money(b.platformShare)}/>
      <Row label="Payment gateway" value={money(b.gatewayFee)}/>
      <Row label="Total" value={money(b.totalAmount)}/>
    </div>
    <div>
      <h3>Timeline</h3>
      <Row label="Donor" value={order.donorName || "—"}/>
      <Row label="Created" value={time(order.createdAt)}/>
      <Row label="Paid" value={time(order.paidAt)}/>
      <Row label="Ready" value={time(order.readyAt)}/>
      <Row label="Pickup ends" value={time(order.pickupUntil)}/>
      <Row label="Delivered" value={time(order.deliveredAt)}/>
      <Row label="Last status change" value={time(order.statusChangedAt)}/>
    </div>
    <div>
      <h3>Delivery attempts</h3>
      {order.deliveries.map(d => <div className="delivery-attempt" key={d.id}>
        <Row label={`${d.attemptNo}. ${d.providerName} · ${d.providerPhone}`} value={words(d.status)}/>
        <small>Accepted {time(d.assignedAt)} · Picked up {time(d.pickedUpAt)} · Delivered {time(d.deliveredAt)}</small>
        {d.failureReason && <small dir="auto">Reason: {d.failureReason}</small>}
        {d.proofs.map(p => <ProofLink key={p.id} proof={p}/>)}
      </div>)}
      {!order.deliveries.length && <p className="muted">No delivery partner yet.</p>}
    </div>
  </div>;
}

// Photo links are temporary, so one is requested only when the administrator asks for the photo.
function ProofLink({ proof }) {
  const [url, setUrl] = useState("");
  const [message, setMessage] = useState("");
  const [busy, setBusy] = useState(false);
  async function show() {
    setBusy(true); setMessage("");
    try {
      const { imageUrl } = await adminApi.proof(proof.id);
      if (imageUrl) setUrl(imageUrl); else setMessage("The photo is not available right now.");
    } catch (e) { setMessage(e.message); }
    finally { setBusy(false); }
  }
  return <div>
    <Row label={`Photo ${proof.attemptNo} · ${words(proof.status)}`} value={!url && <button className="link-button" disabled={busy} onClick={show}><Image size={12}/> Show photo</button>}/>
    {message && <small dir="auto">{message}</small>}
    {url && <a href={url} target="_blank" rel="noreferrer"><img className="proof-photo" src={url} alt={`Handover photo ${proof.attemptNo} of order ${proof.orderId}`}/></a>}
  </div>;
}

function Row({ label, value }) {
  return <div className="health-row"><span>{label}</span><b>{value}</b></div>;
}
