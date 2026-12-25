import { useEffect, useState } from "react";
import { Wallet, TrendingUp, Truck, ArrowDownToLine } from "lucide-react";
import PayoutTable, { PAYOUTS_PER_PAGE } from "../components/PayoutTable";
import StatCard from "../components/StatCard";
import { deliveryApi } from "../services/api";
import { money } from "../utils/format";

export default function Earnings() {
  const [data, setData] = useState(null);
  const [page, setPage] = useState(1);
  const [error, setError] = useState("");
  useEffect(() => {
    let current = true;
    deliveryApi.earnings({ Page: page, PageSize: PAYOUTS_PER_PAGE })
      .then(d => { if (current) { setData(d); setError(""); } }).catch(e => { if (current) setError(e.message); });
    return () => { current = false; };
  }, [page]);
  const debt = data?.pendingTotal < 0 ? -data.pendingTotal : 0;

  return <div className="page-stack">
    <div className="welcome-row"><div><span className="eyebrow">YOUR DELIVERY INCOME</span><h1>Your earnings</h1><p className="muted">Every delivery earns points by distance; the admin turns them into money.</p></div><button className="button button-outline" onClick={() => window.print()}><ArrowDownToLine size={16}/> Print report</button></div>
    {error && <div className="form-error" dir="auto">{error}</div>}
    {!data && !error && <p className="muted">Loading your earnings...</p>}
    {data && <>
      {debt > 0 && <div className="form-error" dir="auto">عليك {debt.toFixed(2)} جنيه للمنصة من توصيلة فشلت. سدّدهم للإدارة عشان تقدر تقبل طلبات تاني، ولو شايف إن الرفض غلط كلّم الإدارة.</div>}
      <div className="stats-grid">
        <StatCard icon={Wallet} label="Paid points" value={`${data.sentPoints} pts`} change={`${money(data.sentTotal)} sent`} tone="green"/>
        <StatCard icon={TrendingUp} label={debt ? "You owe the platform" : "Points waiting"} value={debt ? money(debt) : `${data.pendingPoints} pts`} change={debt ? "Pay it back to the admin" : `${money(data.pendingTotal)} waiting for the admin`} tone={debt ? "orange" : "purple"}/>
        <StatCard icon={Truck} label="Payouts" value={String(data.payouts.totalCount)} change="One for each delivery" tone="orange"/>
      </div>
      <section className="panel"><div className="section-heading"><div><h2>Payouts</h2><p className="muted">Newest first.</p></div></div><PayoutTable payouts={data.payouts} page={page} onPage={setPage} withPoints/></section>
    </>}
  </div>;
}
