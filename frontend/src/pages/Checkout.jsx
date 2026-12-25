import { useEffect, useState } from "react";
import { useLocation, useNavigate } from "react-router-dom";
import { ArrowLeft, ArrowRight, Bell, CreditCard, HandHeart, ShieldCheck } from "lucide-react";
import { areasApi, ordersApi } from "../services/api";
import { money } from "../utils/format";
import { payOrder } from "../utils/payment";

const MAX_MEALS = 100;

export default function Checkout() {
  const { state } = useLocation();
  const navigate = useNavigate();
  const meal = state?.meal;
  const maxMeals = Math.min(Number(meal?.quantityAvailable || 20), MAX_MEALS);

  // "amount": the donor gives a sum and delivery and fees come out of it. "meals": the donor picks a number of meals.
  const [mode, setMode] = useState(state?.amount ? "amount" : "meals");
  const [amount, setAmount] = useState(String(state?.amount || 500));
  const [qty, setQty] = useState(state?.quantity || 1);
  const [areas, setAreas] = useState([]);
  const [areaId, setAreaId] = useState("");
  const [track, setTrack] = useState(true);
  const [quote, setQuote] = useState(null);
  const [order, setOrder] = useState(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");
  const [refresh, setRefresh] = useState(0);

  useEffect(() => { areasApi.list().then(r => setAreas(r?.items || [])).catch(e => setError(e.message)); }, []);

  // The API prices everything. A short pause while the donor types keeps it to one request.
  const mealId = meal?.id;
  // Smart donate asks for a number of meals within a budget; a new amount buys as many meals as it can.
  const wantedMeals = amount === String(state?.amount) ? state.quantity : undefined;
  useEffect(() => {
    setQuote(null);
    if (!mealId || !areaId || (mode === "amount" && !(Number(amount) >= 1))) return undefined;
    let live = true;
    const params = mode === "amount" ? { mealId, areaId, amount, quantity: wantedMeals } : { mealId, areaId, quantity: qty };
    const timer = setTimeout(() => {
      ordersApi.priceQuote(params).then(q => { if (live) setQuote(q); }).catch(e => { if (live) setError(e.message); });
    }, 300);
    return () => { live = false; clearTimeout(timer); };
  }, [mealId, areaId, mode, amount, qty, wantedMeals, refresh]);

  if (!mealId || !meal.restaurantId) return <div className="page-stack"><div className="form-error" dir="auto">Choose a meal from the available meals page before checkout.</div><button className="button button-primary" onClick={() => navigate("/donor")}>Browse meals</button></div>;

  const tooSmall = quote?.quantity === 0;
  const breakdown = order?.breakdown || quote?.breakdown;
  const locked = Boolean(order);

  function edit(change) { setError(""); change(); }

  async function confirm() {
    setLoading(true); setError("");
    try {
      // A retry pays the order already created instead of placing (and reserving) a second one.
      let current = order;
      if (!current) {
        current = await ordersApi.place({
          restaurantId: meal.restaurantId, areaId: Number(areaId), trackDelivery: track,
          expectedTotal: quote.breakdown.totalAmount, items: [{ mealId, quantity: quote.quantity }]
        });
        setOrder(current);
      }
      await payOrder(current.id);
    } catch (e) {
      if (e.data?.code === "PAYMENT_WINDOW_CLOSED") setOrder(null);
      if (e.data?.code === "TOTAL_CHANGED") setRefresh(r => r + 1);
      setError(e.message || "Could not create the order.");
    } finally { setLoading(false); }
  }

  return <div className="page-stack">
    <button className="back-button" onClick={() => navigate(-1)}><ArrowLeft size={16}/> Back</button>
    <div className="page-intro"><span className="eyebrow">ALMOST THERE</span><h1>Complete your donation.</h1><p className="muted">Delivery and fees come out of the amount you give. You see every part before you pay.</p></div>
    <div className="checkout-grid">
      <section className="panel">
        <h2>Donation details</h2>
        <div className="checkout-meal">{meal.image && <img src={meal.image} alt=""/>}<div><b>{meal.name}</b><small>{meal.restaurant}</small><strong>{money(meal.price)}</strong></div></div>

        <label className="field-label">How do you want to give?</label>
        <div className="filter-row checkout-mode">
          <button className={`filter-chip ${mode === "amount" ? "selected" : ""}`} aria-pressed={mode === "amount"} disabled={locked} onClick={() => edit(() => setMode("amount"))}>An amount of money</button>
          <button className={`filter-chip ${mode === "meals" ? "selected" : ""}`} aria-pressed={mode === "meals"} disabled={locked} onClick={() => edit(() => setMode("meals"))}>A number of meals</button>
        </div>
        {mode === "amount"
          ? <div className="form-stack"><label>Your amount (EGP)<input type="number" min="1" max="100000" step="1" value={amount} disabled={locked} onChange={e => edit(() => setAmount(e.target.value))}/></label></div>
          : <div className="counter compact"><button aria-label="Fewer meals" disabled={locked} onClick={() => edit(() => setQty(Math.max(1, qty - 1)))}>−</button><b>{qty}</b><button aria-label="More meals" disabled={locked} onClick={() => edit(() => setQty(Math.min(maxMeals, qty + 1)))}>+</button></div>}

        <div className="form-stack checkout-area"><label>Where should the meals go?<select value={areaId} disabled={locked} onChange={e => edit(() => setAreaId(e.target.value))}><option value="">Choose a distribution area</option>{areas.map(a => <option key={a.id} value={a.id}>{a.nameAr || a.nameEn}</option>)}</select></label></div>
        <p className="tiny-muted">The delivery fee depends on the distance from the restaurant to this area.</p>

        <div className="divider"/>
        <h3>Do you want to track this donation?</h3>
        <div className="choice-list" role="radiogroup" aria-label="Track this donation">
          <TrackChoice icon={Bell} checked={track} disabled={locked} onChange={() => setTrack(true)} title="Yes, keep me posted" text="You get a notification at every delivery step. If the meals do not arrive, your money is refunded."/>
          <TrackChoice icon={HandHeart} checked={!track} disabled={locked} onChange={() => setTrack(false)} title="No, I trust you with it" text="You only hear the final result. If the meals do not arrive, your money is not refunded: the platform uses it for another donation."/>
        </div>

        <div className="divider"/>
        <h3>Payment method</h3>
        <div className="payment-choice"><CreditCard size={20}/><span><b>Card payment</b><small>Secure payment through Paymob</small></span><i/></div>
        <div className="secure-caption"><ShieldCheck size={16}/> Payment details are handled by the payment gateway.</div>
      </section>

      <section className="panel price-panel">
        <h2>Where your money goes</h2>
        {!breakdown ? <p className="muted">{areaId ? "Calculating..." : "Choose a distribution area to see the price."}</p> : tooSmall && !order
          ? <div className="form-error">This amount does not cover one meal with its delivery. The smallest donation here is {money(breakdown.totalAmount)}.</div>
          : <>
            <PriceLine label={`Meals (${order ? order.items[0].quantity : quote.quantity})`} value={breakdown.mealsTotal}/>
            <PriceLine label={`Delivery${breakdown.distanceKm != null ? ` (${Number(breakdown.distanceKm).toFixed(1)} km)` : ""}`} value={breakdown.deliveryShare}/>
            <PriceLine label="Platform" value={breakdown.platformShare}/>
            <PriceLine label="Payment gateway" value={breakdown.gatewayFee}/>
            <div className="divider"/>
            <PriceLine total label="You pay" value={breakdown.totalAmount}/>
            {!order && mode === "amount" && quote.unspent > 0 && <p className="tiny-muted">{money(quote.unspent)} of your {money(amount)} is left over and is not charged.</p>}
          </>}
        {error && <div className="form-error" dir="auto">{error}</div>}
        {order && <p className="inline-success">Order #{order.id} was created. You can also pay it later from Order tracking.</p>}
        <button className="button button-primary button-full" disabled={loading || (!order && (!quote || tooSmall))} onClick={confirm}>{loading ? "Connecting to payment..." : "Continue to secure payment"} <ArrowRight size={16}/></button>
      </section>
    </div>
  </div>;
}

function TrackChoice({ icon: Icon, title, text, ...input }) {
  return <label className={`choice-card ${input.checked ? "selected" : ""}`}><input type="radio" name="track" {...input}/><Icon size={18}/><span><b>{title}</b><small>{text}</small></span></label>;
}

function PriceLine({ label, value, total }) {
  return <div className={`price-line ${total ? "total" : ""}`}><span>{label}</span><b>{money(value)}</b></div>;
}
