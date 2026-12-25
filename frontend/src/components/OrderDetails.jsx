import { useEffect, useState } from "react";
import { Image } from "lucide-react";
import { adminApi } from "../services/api";
import { money, time, words } from "../utils/format";

// One order as the administrator sees it: price, timeline, delivery attempts and handover photos.
export default function OrderDetails({ id }) {
  const [order, setOrder] = useState(null);
  const [error, setError] = useState("");
  const [refundBusy, setRefundBusy] = useState(false);
  const [refundMessage, setRefundMessage] = useState("");
  useEffect(() => {
    let current = true;
    adminApi.order(id).then(o => { if (current) setOrder(o); }).catch(e => { if (current) setError(e.message); });
    return () => { current = false; };
  }, [id]);

  // BR-08: after fixing why Paymob refused, the administrator retries the refund (same key, never refunded twice).
  async function retryRefund() {
    if (!window.confirm(`Send the refund of order #${id} to Paymob again?`)) return;
    setRefundBusy(true); setRefundMessage("");
    try { await adminApi.retryRefund(id); setRefundMessage("Refund done."); setOrder(await adminApi.order(id)); }
    catch (e) { setRefundMessage(e.message); }
    finally { setRefundBusy(false); }
  }

  if (error) return <div className="form-error" dir="auto">{error}</div>;
  if (!order) return <p className="muted">Loading order #{id}...</p>;
  const refunds = order.refunds || [];
  const canRetryRefund = order.status === "Failed" && refunds.some(r => r.status === "NeedsAdmin" || r.status === "Failed");
  const b = order.breakdown;
  return <div className="order-details">
    <div>
      <h3>Meals</h3>
      {order.items.map(i => <Row key={i.mealId} label={<>{i.quantity} × <bdi>{i.mealName}</bdi></>} value={money(i.quantity * i.unitPrice)}/>)}
      <Row label="Meals total" value={money(b.mealsTotal)}/>
      <Row label={`Delivery · ${b.deliveryPoints} points${b.distanceKm != null ? ` · ${b.distanceKm} km` : ""}`} value={money(b.deliveryShare)}/>
      {b.platformShare > 0 && <Row label="Platform (older orders)" value={money(b.platformShare)}/>}
      <Row label="Payment gateway" value={money(b.gatewayFee)}/>
      <Row label="Total" value={money(b.totalAmount)}/>
    </div>
    <div>
      <h3>Timeline</h3>
      <Row label="Donor" value={order.donorName || "—"}/>
      <Row label="Donor tracks it" value={order.trackDelivery ? "Yes" : "No"}/>
      {order.keptByPlatformAt && <Row label="Money kept for another donation" value={time(order.keptByPlatformAt)}/>}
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
        <Row label={<>{d.attemptNo}. <bdi>{d.providerName}</bdi> · {d.providerPhone}</>} value={words(d.status)}/>
        <small>Accepted {time(d.assignedAt)} · Picked up {time(d.pickedUpAt)} · Delivered {time(d.deliveredAt)}</small>
        {d.failureReason && <small dir="auto">Reason: {d.failureReason}</small>}
        {d.proofs.map(p => <ProofLink key={p.id} proof={p}/>)}
      </div>)}
      {!order.deliveries.length && <p className="muted">No delivery partner yet.</p>}
      {refunds.length > 0 && <h3>Refund</h3>}
      {refunds.map(r => <div className="delivery-attempt" key={r.id}>
        <Row label={`${money(r.amount)} · refused ${r.attempts} time(s)`} value={words(r.status)}/>
        {r.status === "NeedsAdmin" && <small>Paymob refused it {r.attempts} times, so it is no longer retried automatically. Fix the cause in Paymob, then retry.</small>}
        {r.status === "Failed" && r.nextAttemptAt && <small>No answer from Paymob. Next automatic try {time(r.nextAttemptAt)}.</small>}
      </div>)}
      {canRetryRefund && <button className="button button-primary button-small" disabled={refundBusy} onClick={retryRefund}>{refundBusy ? "Retrying..." : "Retry refund"}</button>}
      {refundMessage && <small dir="auto">{refundMessage}</small>}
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
