import { useEffect, useState } from "react";
import { useNavigate, useOutletContext } from "react-router-dom";
import { Bell, CheckCheck, ChevronLeft, ChevronRight } from "lucide-react";
import { notificationsApi } from "../services/api";
import { useAuth } from "../context/AuthContext";

const PAGE_SIZE = 20;

// The page where each role can act on a notification; without one, a click only marks it as read.
function targetFor(role, { type }) {
  if (role === "admin") return { PhotoNeedsReview: "/admin/proofs", PayoutFailed: "/admin/payouts" }[type];
  if (type === "AccountApproved") return `/${role}`;
  if (role === "delivery") return { OrderReady: "/delivery", OrderPickedUp: "/delivery/handover", PayoutSent: "/delivery/earnings" }[type];
  if (role === "restaurant") return type.startsWith("Order") || type === "PayoutSent" ? "/restaurant" : undefined;
  return type.startsWith("Order") || type === "ReportDecided" ? "/donor/tracking" : undefined;
}

// FR-20: in-app notifications. The API writes the text in Arabic.
export default function Notifications() {
  const { user } = useAuth();
  const { unread, refreshUnread } = useOutletContext();
  const navigate = useNavigate();
  const [page, setPage] = useState(1);
  const [result, setResult] = useState({ items: [], totalCount: 0 });
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  // Also reloads when the bell finds something new.
  useEffect(() => {
    let current = true;
    notificationsApi.list({ Page: page, PageSize: PAGE_SIZE })
      .then(r => { if (current) { setResult(r); setError(""); } })
      .catch(e => { if (current) setError(e.message); })
      .finally(() => { if (current) setLoading(false); });
    return () => { current = false; };
  }, [page, unread]);

  const markLocally = match => setResult(r => ({ ...r, items: r.items.map(n => match(n) ? { ...n, isRead: true } : n) }));

  async function open(item) {
    setError("");
    try {
      if (!item.isRead) { await notificationsApi.markRead(item.id); markLocally(n => n.id === item.id); refreshUnread(); }
      const target = targetFor(user.role, item);
      if (target) navigate(target);
    } catch (e) { setError(e.message); }
  }

  async function readAll() {
    setError("");
    try { await notificationsApi.markAllRead(); markLocally(() => true); refreshUnread(); }
    catch (e) { setError(e.message); }
  }

  const pages = Math.max(1, Math.ceil(result.totalCount / PAGE_SIZE));
  return <div className="page-stack">
    <div className="welcome-row"><div><span className="eyebrow">YOUR UPDATES</span><h1>Notifications</h1><p className="muted">Open one to go to the page it is about.</p></div><button className="button button-outline" disabled={!unread} onClick={readAll}><CheckCheck size={14}/> Mark all as read</button></div>
    {error && <div className="form-error" dir="auto">{error}</div>}
    {loading ? <p className="muted">Loading notifications...</p> : <section className="panel">
      {result.items.map(n => <button className={`notification-row ${n.isRead ? "" : "unread"}`} key={n.id} onClick={() => open(n)}>
        <span className="approval-avatar"><Bell size={15}/></span>
        <span className="approval-info"><b dir="auto">{n.title}</b><span dir="auto">{n.message}</span><small>{new Date(n.createdAt).toLocaleString()}</small></span>
        {!n.isRead && <span className="type-pill">New</span>}
      </button>)}
      {!result.items.length && !error && <div className="empty-state">No notifications yet.</div>}
      {pages > 1 && <div className="form-actions">
        <button className="button button-outline button-small" disabled={page <= 1} onClick={() => setPage(page - 1)}><ChevronLeft size={14}/> Previous</button>
        <span className="type-pill">Page {page} of {pages}</span>
        <button className="button button-outline button-small" disabled={page >= pages} onClick={() => setPage(page + 1)}>Next <ChevronRight size={14}/></button>
      </div>}
    </section>}
  </div>;
}
