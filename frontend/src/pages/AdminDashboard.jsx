import { useEffect, useState } from "react";
import { Users, Search, Check, X, Ban, Flag } from "lucide-react";
import Feedback from "../components/Feedback";
import Pager from "../components/Pager";
import StatCard from "../components/StatCard";
import StatusBadge from "../components/StatusBadge";
import { adminApi } from "../services/api";
import { useAuth } from "../context/AuthContext";
import { useAction } from "../utils/useAction";
import { words } from "../utils/format";

const PAGE_SIZE = 20;
const ROLES = ["Donor", "Restaurant", "DeliveryProvider", "Admin"];
const STATUSES = ["Pending", "Approved", "Rejected", "Suspended"];
const NO_FILTERS = { search: "", role: "", status: "" };
const statusOf = account => account.approvalStatus ?? (account.isActive ? "Active" : "Suspended");

// Only the changes the API allows from the current state (FR-02.2), and the mark of a delivery partner (FR-22.3).
function actionsFor(account, me) {
  if (account.userId === me.id) return [];
  const status = statusOf(account);
  const actions = {
    Pending: [["Approve", "Approved", Check], ["Reject", "Rejected", X]],
    Rejected: [["Approve", "Approved", Check]],
    Suspended: [["Reactivate", "Approved", Check]]
  }[status] || [["Suspend", "Suspended", Ban]];
  return account.providerId && !account.isFlagged ? [...actions, ["Mark", "Mark", Flag]] : actions;
}

export default function AdminDashboard() {
  const { user: me } = useAuth();
  const [filters, setFilters] = useState(NO_FILTERS);
  const [page, setPage] = useState(1);
  const [version, setVersion] = useState(0);
  const [result, setResult] = useState(null);
  const [pending, setPending] = useState(null);
  const [error, setError] = useState("");
  const [asking, setAsking] = useState(null); // the change that waits for its reason: { account, title, change }
  const action = useAction();

  useEffect(() => {
    let current = true;
    const timer = setTimeout(() => {
      Promise.all([
        adminApi.accounts({ Search: filters.search.trim(), Role: filters.role, Status: filters.status, Page: page, PageSize: PAGE_SIZE }),
        adminApi.accounts({ Status: "Pending", PageSize: 1 })
      ]).then(([accounts, waiting]) => { if (current) { setResult(accounts); setPending(waiting.totalCount); setError(""); } })
        .catch(e => { if (current) setError(e.message); });
    }, filters.search ? 250 : 0);
    return () => { current = false; clearTimeout(timer); };
  }, [filters, page, version]);

  function filter(values) { setFilters(f => ({ ...f, ...values })); setPage(1); }
  async function apply(account, title, change, reason) {
    const saved = await action.run(() => change === "Mark"
      ? adminApi.flagProvider(account.providerId, { isFlagged: true, reason })
      : adminApi.updateAccount(account.userId, { status: change, reviewNote: reason }), `${title}: ${account.name}. Saved.`);
    if (saved) { setAsking(null); setVersion(v => v + 1); }
  }

  return <div className="page-stack">
    <div className="welcome-row"><div><span className="eyebrow">PLATFORM CONTROL CENTER</span><h1>Accounts</h1><p className="muted">Approve new restaurants and delivery partners, and stop or mark an account with a problem.</p></div></div>
    <Feedback error={error || (!asking && action.error)} done={action.done}/>
    <div className="stats-grid">
      <StatCard icon={Users} label="Accounts found" value={result ? String(result.totalCount) : "—"} change="With these filters" tone="green"/>
      <StatCard icon={Users} label="Pending review" value={pending ?? "—"} change="Waiting for your decision" tone="orange"/>
    </div>
    {asking && <ReasonForm key={`${asking.account.userId}-${asking.change}`} {...asking} action={action} onCancel={() => setAsking(null)} onSave={reason => apply(asking.account, asking.title, asking.change, reason)}/>}
    <section className="panel">
      <div className="form-grid admin-filters">
        <label>Search<input aria-label="Search accounts" placeholder="Name or email..." value={filters.search} onChange={e => filter({ search: e.target.value })}/></label>
        <label>Role<select value={filters.role} onChange={e => filter({ role: e.target.value })}><option value="">All roles</option>{ROLES.map(r => <option key={r} value={r}>{words(r)}</option>)}</select></label>
        <label>Status<select value={filters.status} onChange={e => filter({ status: e.target.value })}><option value="">All statuses</option>{STATUSES.map(s => <option key={s}>{s}</option>)}</select></label>
      </div>
      {!result && !error && <p className="muted">Loading accounts...</p>}
      {result && <div className="approval-list">
        {result.items.map(u => <div className="approval-row" key={u.userId}>
          <div className="approval-avatar">{u.name[0]}</div>
          <div className="approval-info"><b><bdi>{u.restaurantName || u.name}</bdi></b><small>{words(u.role)} · {u.email} · {u.phone}</small></div>
          {u.isFlagged && <span className="type-pill">Marked</span>}
          <StatusBadge>{statusOf(u)}</StatusBadge>
          <div className="approval-actions">{actionsFor(u, me).map(([title, change, Icon]) => <button key={change} title={title} aria-label={`${title} ${u.name}`} disabled={action.busy} onClick={() => change === "Approved" ? apply(u, title, change) : setAsking({ account: u, title, change })}><Icon size={16}/></button>)}</div>
        </div>)}
        {!result.items.length && <p className="muted">No accounts found.</p>}
      </div>}
      {result && <Pager page={page} pages={Math.ceil(result.totalCount / PAGE_SIZE)} onChange={setPage}/>}
    </section>
  </div>;
}

function ReasonForm({ account, title, change, action, onSave, onCancel }) {
  const [reason, setReason] = useState("");
  const hint = change === "Mark"
    ? "A mark is for the admins only. The partner keeps working, and shows under Marked partners."
    : change === "Suspended" ? "The account is signed out and cannot be used until you reactivate it." : "They see your reason on their account page.";
  return <form className="panel" onSubmit={e => { e.preventDefault(); onSave(reason.trim()); }}>
    <h2>{title} <bdi>{account.name}</bdi></h2><p className="muted settings-hint">{hint}</p>
    <div className="form-grid"><label className="span-two">Reason<input autoFocus required dir="auto" maxLength={500} value={reason} onChange={e => setReason(e.target.value)}/></label></div>
    <Feedback error={action.error}/>
    <div className="form-actions"><button type="button" className="button button-outline" disabled={action.busy} onClick={onCancel}>Cancel</button><button className="button button-primary" disabled={action.busy}>{action.busy ? "Saving..." : title}</button></div>
  </form>;
}
