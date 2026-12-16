import { useEffect, useState } from "react";
import { Check, X } from "lucide-react";
import { adminApi } from "../services/api";

const PAGE_SIZE = 12;

// FR-27.2: handover photos waiting for the administrator. Image links are temporary, so each is loaded on demand.
export default function AdminProofs() {
  const [proofs, setProofs] = useState([]);
  const [total, setTotal] = useState(0);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(null);
  const [error, setError] = useState("");

  async function load() {
    try {
      const page = await adminApi.proofs({ Status: "NeedsReview", Page: 1, PageSize: PAGE_SIZE });
      const details = await Promise.all((page?.items || []).map(p => adminApi.proof(p.id)));
      setProofs(details); setTotal(page?.totalCount || 0);
    } catch (e) { setError(e.message); }
    finally { setLoading(false); }
  }
  useEffect(() => { load(); }, []);

  async function review(proof, status) {
    if (status === "RejectedByAdmin" && !window.confirm(`Reject the photo of order #${proof.orderId}? The order fails and the donor is refunded. This cannot be undone.`)) return;
    setBusy(proof.id); setError("");
    try { await adminApi.reviewProof(proof.id, status); await load(); }
    catch (e) { setError(e.message); }
    finally { setBusy(null); }
  }

  return <div className="page-stack">
    <div className="welcome-row"><div><span className="eyebrow">PLATFORM CONTROL CENTER</span><h1>Handover photos</h1><p className="muted">The donor sees a photo, and the delivery partner is paid, only after you approve it.</p></div><span className="type-pill">{total} waiting</span></div>
    {error && <div className="form-error" dir="auto">{error}</div>}
    {loading ? <p className="muted">Loading photos...</p> : <div className="delivery-order-grid">
      {proofs.map(p => <article className="panel delivery-order" key={p.id}>
        <div className="order-card-top"><span className="order-id">Order #{p.orderId}</span><span className="type-pill">Attempt {p.attemptNo}</span></div>
        {p.imageUrl ? <a href={p.imageUrl} target="_blank" rel="noreferrer"><img className="proof-photo" src={p.imageUrl} alt={`Handover of order ${p.orderId}`}/></a> : <p className="muted">The photo is not available right now.</p>}
        <h3>{p.providerName}</h3><p className="muted">{new Date(p.takenAt).toLocaleString()}</p>
        <div className="form-actions">
          <button className="button button-outline" disabled={busy === p.id} onClick={() => review(p, "RejectedByAdmin")}><X size={14}/> Reject</button>
          <button className="button button-primary" disabled={busy === p.id || !p.imageUrl} onClick={() => review(p, "ApprovedByAdmin")}><Check size={14}/> Approve</button>
        </div>
      </article>)}
      {!proofs.length && !error && <div className="panel empty-state">No photos are waiting for review.</div>}
    </div>}
  </div>;
}
