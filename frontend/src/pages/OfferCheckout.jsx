import { useState } from "react";
import { useLocation, useNavigate } from "react-router-dom";
import { ArrowLeft, ArrowRight, Bell, HandHeart, ShieldCheck } from "lucide-react";
import TrackChoice from "../components/TrackChoice";
import { donationsApi, ordersApi } from "../services/api";
import { money } from "../utils/format";
import { payOrder, paySplitDonation } from "../utils/payment";

// Confirms what the donor chose in Smart donate: one offer (an order) or a split plan (a donation with one order per restaurant).
export default function OfferCheckout() {
  const { state } = useLocation();
  const navigate = useNavigate();
  const [track, setTrack] = useState(true);
  const [created, setCreated] = useState(null);
  const [stale, setStale] = useState(false);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");

  if (!state?.orders?.length) return <div className="page-stack"><div className="form-error">Choose an offer first.</div><button className="button button-primary" onClick={() => navigate("/donor/smart-donate")}>Open Smart donate</button></div>;

  const { orders, split, budget, areaId, recommendationEventId } = state;
  const sum = key => orders.reduce((total, o) => total + Number(o.breakdown[key]), 0);
  const total = Math.round(sum("totalAmount") * 100) / 100;
  const items = o => o.items.map(i => ({ mealId: i.mealId, quantity: i.quantity }));

  function place() {
    const common = { areaId, trackDelivery: track, expectedTotal: total };
    return split
      ? donationsApi.place({ ...common, budget, orders: orders.map(o => ({ restaurantId: o.restaurantId, items: items(o) })) })
      : ordersApi.place({ ...common, restaurantId: orders[0].restaurantId, items: items(orders[0]), recommendationEventId });
  }

  async function confirm() {
    setLoading(true); setError("");
    let current = created;
    try {
      // A retry pays what was already created instead of reserving the meals twice.
      if (!current) { current = await place(); setCreated(current); }
      await (split ? paySplitDonation(current.id) : payOrder(current.id));
    } catch (e) {
      // The price or the stock moved, or the payment time is over: the donor needs a new offer.
      if ((!current && e.status === 409) || e.data?.code === "PAYMENT_WINDOW_CLOSED") setStale(true);
      setError(e.message);
    } finally { setLoading(false); }
  }

  return <div className="page-stack">
    <button className="back-button" onClick={() => navigate("/donor/smart-donate")}><ArrowLeft size={16}/> Back</button>
    <div className="page-intro"><span className="eyebrow">ALMOST THERE</span><h1>Complete your donation.</h1><p className="muted">{split && orders.length > 1 ? `One payment for ${orders.length} restaurants. If one of them cannot deliver, only its part is affected.` : "You see every part before you pay."}</p></div>
    <div className="checkout-grid">
      <section className="panel">
        {orders.map(o => <div key={o.restaurantId}><h3 dir="auto">{o.restaurantName}</h3>{o.items.map(i => <Line key={i.mealId} label={<>{i.quantity} × <bdi>{i.name}</bdi></>} value={i.quantity * i.unitPrice}/>)}</div>)}
        <div className="divider"/>
        <h3>Do you want to track this donation?</h3>
        <div className="choice-list" role="radiogroup" aria-label="Track this donation">
          <TrackChoice icon={Bell} checked={track} disabled={Boolean(created)} onChange={() => setTrack(true)} title="Yes, keep me posted" text="You get a notification at every delivery step. If the meals do not arrive, your money is refunded."/>
          <TrackChoice icon={HandHeart} checked={!track} disabled={Boolean(created)} onChange={() => setTrack(false)} title="No, I trust you with it" text="You only hear the final result. If the meals do not arrive, your money is not refunded: it is kept for another donation."/>
        </div>
        <div className="divider"/>
        <div className="secure-caption"><ShieldCheck size={16}/> Payment details are handled by the payment gateway.</div>
      </section>
      <section className="panel price-panel">
        <h2>Where your money goes</h2>
        <Line label="Meals" value={sum("mealsTotal")}/>
        <Line label="Delivery" value={sum("deliveryShare")}/>
        <Line label="Payment gateway" value={sum("gatewayFee")}/>
        <div className="divider"/>
        <Line total label="You pay" value={total}/>
        {error && <div className="form-error" dir="auto">{error}</div>}
        {created && !stale && <p className="inline-success">Your donation was created. You can also pay it later from Order tracking.</p>}
        {stale
          ? <button className="button button-primary button-full" onClick={() => navigate("/donor/smart-donate")}>Find new offers</button>
          : <button className="button button-primary button-full" disabled={loading} onClick={confirm}>{loading ? "Connecting to payment..." : "Continue to secure payment"} <ArrowRight size={16}/></button>}
      </section>
    </div>
  </div>;
}

function Line({ label, value, total }) {
  return <div className={`price-line ${total ? "total" : ""}`}><span>{label}</span><b>{money(value)}</b></div>;
}
