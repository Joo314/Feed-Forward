import { useEffect, useState } from "react";
import { ArrowDownToLine, Wallet, TrendingUp, HeartHandshake } from "lucide-react";
import Pager from "../components/Pager";
import PayoutTable, { PAYOUTS_PER_PAGE } from "../components/PayoutTable";
import StatCard from "../components/StatCard";
import { restaurantApi } from "../services/api";
import { money, time, words } from "../utils/format";

const ENTRIES_PER_PAGE = 20;

export default function Ledger() {
  const [ledger, setLedger] = useState(null);
  const [page, setPage] = useState(1);
  const [earnings, setEarnings] = useState(null);
  const [payoutPage, setPayoutPage] = useState(1);
  const [error, setError] = useState("");
  useEffect(() => {
    let current = true;
    restaurantApi.ledger({ Page: page, PageSize: ENTRIES_PER_PAGE }).then(d => { if (current) setLedger(d); }).catch(e => { if (current) setError(e.message); });
    return () => { current = false; };
  }, [page]);
  useEffect(() => {
    let current = true;
    restaurantApi.payouts({ Page: payoutPage, PageSize: PAYOUTS_PER_PAGE }).then(d => { if (current) setEarnings(d); }).catch(e => { if (current) setError(e.message); });
    return () => { current = false; };
  }, [payoutPage]);

  return <div className="page-stack">
    <div className="welcome-row"><div><span className="eyebrow">MONEY IN. IMPACT OUT.</span><h1>Financial ledger</h1><p className="muted">What donors gave your restaurant, and what the platform sent you.</p></div><button className="button button-outline" onClick={() => window.print()}><ArrowDownToLine size={16}/> Print statement</button></div>
    {error && <div className="form-error" dir="auto">{error}</div>}
    {(!ledger || !earnings) && !error && <p className="muted">Loading your ledger...</p>}
    {ledger && <>
      <div className="stats-grid">
        <StatCard icon={Wallet} label="Delivery fund" value={money(ledger.deliveryFund)} change="From donations, for delivery" tone="green"/>
        <StatCard icon={TrendingUp} label="Meal credit" value={money(ledger.mealCredit)} change="From donations, for meals" tone="purple"/>
        <StatCard icon={HeartHandshake} label="Advance" value={money(ledger.advance)} change="Delivery paid ahead for you" tone="orange"/>
      </div>
      <section className="panel">
        <div className="section-heading"><div><h2>Donation money</h2><p className="muted">Every donation to your restaurant and how it was used.</p></div></div>
        <div className="table-wrap"><table>
          <thead><tr><th>Date</th><th>Description</th><th>Reference</th><th>Amount</th><th>Account</th></tr></thead>
          <tbody>{ledger.entries.items.map(r => <tr key={r.id}><td>{time(r.createdAt)}</td><td><b>{r.reason}</b></td><td>{r.orderId ? `Order #${r.orderId}` : r.restaurantDonationId ? `Donation #${r.restaurantDonationId}` : "—"}</td><td>{money(r.amount)}</td><td>{words(r.account)}</td></tr>)}
            {!ledger.entries.items.length && <tr><td colSpan="5">No donations yet.</td></tr>}</tbody>
        </table></div>
        <Pager page={page} pages={Math.ceil(ledger.entries.totalCount / ENTRIES_PER_PAGE)} onChange={setPage}/>
      </section>
    </>}
    {earnings && <section className="panel"><div className="section-heading"><div><h2>Payouts for your meals</h2><p className="muted">{money(earnings.sentTotal)} sent · {money(earnings.pendingTotal)} ready to be sent · {money(earnings.onHoldTotal)} on hold until handover</p></div></div><PayoutTable payouts={earnings.payouts} page={payoutPage} onPage={setPayoutPage}/></section>}
  </div>;
}
