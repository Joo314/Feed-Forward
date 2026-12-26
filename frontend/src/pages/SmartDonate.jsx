import { useEffect, useState } from "react";
import { CheckCircle2, Sparkles } from "lucide-react";
import { useNavigate } from "react-router-dom";
import { areasApi, donationsApi } from "../services/api";
import { money, time } from "../utils/format";

const MAX_COUNT = 100;

// FR-28 to FR-30: offers of one restaurant, and one donation split across restaurants. The API prices and checks everything.
export default function SmartDonate() {
  const navigate = useNavigate();
  const [budget, setBudget] = useState("500");
  const [count, setCount] = useState("4");
  const [areas, setAreas] = useState([]);
  const [areaId, setAreaId] = useState("");
  const [result, setResult] = useState(null);
  const [tab, setTab] = useState("offers");
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => { areasApi.list().then(r => setAreas(r?.items || [])).catch(e => setError(e.message)); }, []);

  async function find(e) {
    e.preventDefault();
    setLoading(true); setError(""); setResult(null);
    const wanted = { budget: Number(budget), mealsCount: Number(count), areaId: Number(areaId) };
    try {
      const [offers, plan] = await Promise.all([donationsApi.recommend(wanted), donationsApi.plan(wanted)]);
      setResult({ wanted, offers, plan });
    } catch (e) { setError(e.message); }
    finally { setLoading(false); }
  }

  const checkout = (orders, extra) => navigate("/donor/offer-checkout", { state: { orders, budget: result.wanted.budget, areaId: result.wanted.areaId, ...extra } });
  const offers = result?.offers.offers || [];
  const plan = result?.plan;

  return <div className="page-stack">
    <div className="page-intro"><span className="eyebrow">SMART DONATION</span><h1>Make your budget go further.</h1><p className="muted">Tell us what you'd like to give. We'll find the meals that fit it.</p></div>
    <div className="smart-layout">
      <form className="panel smart-form form-stack" onSubmit={find}>
        <div className="panel-heading"><div className="round-icon"><Sparkles size={20}/></div><div><h2>Your donation goals</h2><p>Delivery and fees are included in your budget.</p></div></div>
        <label>Your budget (EGP)<input type="number" required min="1" max="100000" step="0.01" value={budget} onChange={e => setBudget(e.target.value)}/></label>
        <label>Number of meals<input type="number" required min="1" max={MAX_COUNT} step="1" value={count} onChange={e => setCount(e.target.value)}/></label>
        <label>Where should the meals go?<select required value={areaId} onChange={e => setAreaId(e.target.value)}><option value="">Choose a distribution area</option>{areas.map(a => <option key={a.id} value={a.id}>{a.nameAr || a.nameEn}</option>)}</select></label>
        <button className="button button-primary button-full" disabled={loading}><Sparkles size={17}/> {loading ? "Finding..." : "Find my best matches"}</button>
        {error && <div className="form-error" dir="auto">{error}</div>}
        <div className="safe-note"><CheckCircle2 size={16}/> Nothing is reserved until you confirm the donation.</div>
      </form>

      <section className="smart-results">
        {!result ? <div className="recommendation-banner"><span className="hero-kicker"><Sparkles size={14}/> SMART MATCH</span><h2>A little goes a long way.</h2><p>We'll match available meals to your budget, meal count and area.</p></div> : <>
          <div className="filter-row">
            <button className={`filter-chip ${tab === "offers" ? "selected" : ""}`} aria-pressed={tab === "offers"} onClick={() => setTab("offers")}>One restaurant ({offers.length})</button>
            <button className={`filter-chip ${tab === "split" ? "selected" : ""}`} aria-pressed={tab === "split"} onClick={() => setTab("split")}>Split across restaurants</button>
          </div>
          {tab === "offers" ? <>
            {result.offers.isFallback && offers.length > 0 && <p className="tiny-muted">Smart ranking is not available right now, so these are sorted by price.</p>}
            {offers.map(o => <OfferCard key={o.recommendationEventId} orders={[o]} total={o.breakdown.totalAmount} note={o.isPartial ? `${o.mealsCount} of ${result.wanted.mealsCount} meals.${o.budgetForAllMeals ? ` All of them cost ${money(o.budgetForAllMeals)}.` : ""}` : ""}
              onChoose={() => checkout([o], { recommendationEventId: o.recommendationEventId })}/>)}
            {!offers.length && <NoOffers minimum={result.offers.minimumBudget}/>}
          </> : plan.orders.length
            ? <OfferCard orders={plan.orders} total={plan.totalAmount} note={plan.isPartial ? shortfall(plan) : ""} onChoose={() => checkout(plan.orders, { split: true })}/>
            : <NoOffers minimum={plan.recommendations?.minimumBudget} text="There is no split plan for these choices."/>}
        </>}
      </section>
    </div>
  </div>;
}

function shortfall(plan) {
  const start = `${plan.mealsCount} of ${plan.requestedMeals} meals.`;
  if (plan.shortfall !== "BUDGET") return `${start} There are not enough meals available now.`;
  return `${start}${plan.budgetNeeded ? ` All of them cost ${money(plan.budgetNeeded)}.` : " Your budget does not cover all of them."}`;
}

function OfferCard({ orders, total, note, onChoose }) {
  return <article className="panel">
    {orders.map(o => <div key={o.restaurantId}>
      <h3 dir="auto">{o.restaurantName}</h3>
      {o.items.map(i => <div className="price-line" key={i.mealId}><span>{i.quantity} × <bdi>{i.name}</bdi></span><b>{money(i.quantity * i.unitPrice)}</b></div>)}
      <div className="price-line"><span>Delivery</span><b>{money(o.breakdown.deliveryShare)}</b></div>
      <p className="tiny-muted">Pickup until {time(o.pickupUntil)}</p>
    </div>)}
    <div className="divider"/>
    <div className="price-line total"><span>Total with payment fees</span><b>{money(total)}</b></div>
    {note && <p className="tiny-muted">{note}</p>}
    <button className="button button-primary button-full" onClick={onChoose}>Choose this</button>
  </article>;
}

function NoOffers({ minimum, text = "No available meal fits these choices." }) {
  return <div className="panel empty-state">{text} {minimum ? `The smallest donation here is ${money(minimum)}.` : "Try again later or change your choices."}</div>;
}
