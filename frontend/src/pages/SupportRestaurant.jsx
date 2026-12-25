import { useEffect, useState } from "react";
import { ArrowRight, HeartHandshake, Search } from "lucide-react";
import Feedback from "../components/Feedback";
import { restaurantsApi } from "../services/api";
import { money } from "../utils/format";
import { openDonationPayment } from "../utils/payment";
import { useAction } from "../utils/useAction";

// FR-32: money for a restaurant, which turns it into free meals and their delivery.
export default function SupportRestaurant() {
  const [search, setSearch] = useState("");
  const [result, setResult] = useState(null);
  const [error, setError] = useState("");
  const [restaurant, setRestaurant] = useState(null);
  const [amount, setAmount] = useState("100");
  const [donation, setDonation] = useState(null);
  const action = useAction();

  useEffect(() => {
    let current = true;
    const timer = setTimeout(() => restaurantsApi.list({ Search: search.trim() })
      .then(r => { if (current) { setResult(r); setError(""); } }).catch(e => { if (current) setError(e.message); }), 250);
    return () => { current = false; clearTimeout(timer); };
  }, [search]);

  const choose = r => { setRestaurant(r); setDonation(null); };
  const start = e => { e.preventDefault(); action.run(async () => setDonation(await restaurantsApi.donate(restaurant.id, { amount: Number(amount) }))); };

  return <div className="page-stack">
    <div className="page-intro"><span className="eyebrow">GIVE MONEY, SHARE MEALS</span><h1>Support a restaurant</h1><p className="muted">The restaurant uses your money to send free meals to people in need.</p></div>
    <div className="dashboard-columns">
      <section className="panel">
        <div className="search-field"><Search size={16}/><input aria-label="Search restaurants" placeholder="Search by restaurant name..." value={search} onChange={e => setSearch(e.target.value)}/></div>
        {error && <div className="form-error" dir="auto">{error}</div>}
        {!result && !error && <p className="muted">Loading restaurants...</p>}
        {result?.items.map(r => <button type="button" className={`order-select ${restaurant?.id === r.id ? "chosen" : ""}`} key={r.id} onClick={() => choose(r)}><span><b>{r.name}</b><small>{r.address}</small></span></button>)}
        {result && !result.items.length && <p className="muted">No restaurants found.</p>}
        {result && result.totalCount > result.items.length && <p className="muted">Showing {result.items.length} of {result.totalCount}. Search by name to find the others.</p>}
      </section>
      <aside className="panel">
        <h2>Your donation</h2>
        {!restaurant ? <p className="muted">Choose a restaurant first.</p> : <form className="form-stack" onSubmit={start}>
          <p className="muted">To <b>{restaurant.name}</b></p>
          <label>Amount (EGP)<input type="number" required min={1} max={100000} step={0.01} value={amount} onChange={e => { setAmount(e.target.value); setDonation(null); }}/></label>
          <Feedback {...action}/>
          {!donation ? <button className="button button-primary button-full" disabled={action.busy}><HeartHandshake size={16}/> {action.busy ? "Please wait..." : "Continue"}</button> : <>
            <Line label="Meals" value={donation.mealsAmount}/><Line label="Delivery" value={donation.deliveryAmount}/><Line label="Platform" value={donation.platformAmount}/><Line label="Payment gateway" value={donation.gatewayFee}/><Line label="You pay" value={donation.amount}/>
            <button type="button" className="button button-primary button-full" onClick={() => openDonationPayment(donation)}>Pay {money(donation.amount)} <ArrowRight size={16}/></button>
          </>}
        </form>}
      </aside>
    </div>
  </div>;
}

function Line({ label, value }) {
  return <div className="health-row"><span>{label}</span><b>{money(value)}</b></div>;
}
