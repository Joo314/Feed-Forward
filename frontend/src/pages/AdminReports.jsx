import { useEffect, useState } from "react";
import { Check, X } from "lucide-react";
import Feedback from "../components/Feedback";
import OrderDetails from "../components/OrderDetails";
import Pager from "../components/Pager";
import { adminApi } from "../services/api";
import { time } from "../utils/format";
import { useAction } from "../utils/useAction";

const PAGE_SIZE = 20;
const TABS = { Pending: "Waiting", Confirmed: "Confirmed", Rejected: "Rejected" };

// FR-24: a donor says that a delivered order was not really handed over. The administrator decides.
export default function AdminReports() {
  const [status, setStatus] = useState("Pending");
  const [page, setPage] = useState(1);
  const [version, setVersion] = useState(0);
  const [result, setResult] = useState(null);
  const [error, setError] = useState("");
  const action = useAction();

  useEffect(() => {
    let current = true;
    setError(""); setResult(null);
    adminApi.reports({ Status: status, Page: page, PageSize: PAGE_SIZE })
      .then(r => { if (current) setResult(r); }).catch(e => { if (current) setError(e.message); });
    return () => { current = false; };
  }, [status, page, version]);

  async function decide(report, decision) {
    const question = decision.status === "Confirmed"
      ? `Confirm the report on order #${report.orderId}? The donor is refunded and the delivery partner is not paid${decision.suspendProvider ? ", and their account is suspended" : ""}.`
      : `Reject the report on order #${report.orderId}? The order goes back to Delivered.`;
    if (!window.confirm(question)) return;
    if (await action.run(() => adminApi.decideReport(report.id, decision), `Report on order #${report.orderId} decided.`)) { setPage(1); setVersion(v => v + 1); }
  }

  return <div className="page-stack">
    <div className="welcome-row"><div><span className="eyebrow">PLATFORM CONTROL CENTER</span><h1>Reports</h1><p className="muted">Donors who say that a delivered order has a problem. Check the photo, then decide.</p></div><div className="form-actions">{Object.entries(TABS).map(([value, label]) => <button key={value} className={`button ${status === value ? "button-primary" : "button-outline"}`} onClick={() => { setStatus(value); setPage(1); }}>{label}</button>)}</div></div>
    <Feedback error={error || action.error} done={action.done}/>
    {!result && !error && <p className="muted">Loading reports...</p>}
    {result?.items.map(r => <ReportCard key={r.id} report={r} busy={action.busy} onDecide={d => decide(r, d)}/>)}
    {result && !result.items.length && <div className="panel empty-state">{status === "Pending" ? "No reports are waiting for you." : "No reports here."}</div>}
    {result && <Pager page={page} pages={Math.ceil(result.totalCount / PAGE_SIZE)} onChange={setPage}/>}
  </div>;
}

function ReportCard({ report, busy, onDecide }) {
  const [open, setOpen] = useState(false);
  const [adminNote, setAdminNote] = useState("");
  const [suspendProvider, setSuspendProvider] = useState(false);
  return <section className="panel">
    <div className="section-heading"><div><h2>Order #{report.orderId}</h2><p className="muted"><bdi>{report.donorName}</bdi> · {time(report.createdAt)}</p></div><button className="button button-outline button-small" aria-expanded={open} onClick={() => setOpen(!open)}>{open ? "Hide order" : "Show order"}</button></div>
    <p className="report-reason" dir="auto">{report.reason}</p>
    {open && <OrderDetails id={report.orderId}/>}
    {report.status === "Pending" ? <>
      <div className="form-grid">
        <label>Note (optional)<input maxLength={500} value={adminNote} onChange={e => setAdminNote(e.target.value)}/></label>
        <label>If the report is true<span className="check-row"><input type="checkbox" checked={suspendProvider} onChange={e => setSuspendProvider(e.target.checked)}/> Suspend the delivery partner too</span></label>
      </div>
      <div className="form-actions">
        <button className="button button-outline" disabled={busy} onClick={() => onDecide({ status: "Rejected", adminNote, suspendProvider: false })}><X size={14}/> Reject report</button>
        <button className="button button-primary" disabled={busy} onClick={() => onDecide({ status: "Confirmed", adminNote, suspendProvider })}><Check size={14}/> Report is true</button>
      </div>
    </> : <p className="muted" dir="auto">Decided {time(report.reviewedAt)}{report.suspendProvider ? " · Delivery partner suspended" : ""}{report.adminNote ? ` · ${report.adminNote}` : ""}</p>}
  </section>;
}
