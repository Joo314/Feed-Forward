import { useEffect, useRef, useState } from "react";
import { Check, X } from "lucide-react";
import Pager from "../components/Pager";
import { adminApi } from "../services/api";

const PAGE_SIZE = 12;

// FR-27.2: handover photos waiting for the administrator. Image links are temporary, so each is loaded on demand.
export default function AdminProofs() {
  const [proofs, setProofs] = useState([]);
  const [total, setTotal] = useState(0);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(null);
  const [error, setError] = useState("");
  const [status, setStatus] = useState("NeedsReview");
  // The tab open now: a review that ends after the admin switched tabs reloads that tab, not the old one.
  const [page, setPage] = useState(1);
  const shown = useRef();
  shown.current = { status, page };

  async function load() {
    try {
      const wanted = shown.current;
      const result = await adminApi.proofs({ Status: wanted.status, Page: wanted.page, PageSize: PAGE_SIZE });
      const details = await Promise.all(result.items.map(p => adminApi.proof(p.id)));
      if (shown.current.status !== wanted.status || shown.current.page !== wanted.page) return;
      if (!details.length && wanted.page > 1) { setPage(wanted.page - 1); return; }
      setProofs(details); setTotal(result.totalCount);
    } catch (e) { setError(e.message); }
    finally { setLoading(false); }
  }
  useEffect(() => { setLoading(true); load(); }, [status, page]);

  function open(tab) { setStatus(tab); setPage(1); }

  async function review(proof, status) {
    if (status === "RejectedByAdmin" && !window.confirm(`Reject the photo of order #${proof.orderId}? The donor is refunded and the delivery partner owes the meals' value until they pay it back or you overturn this.`)) return;
    setBusy(proof.id); setError("");
    try { await adminApi.reviewProof(proof.id, status); await load(); }
    catch (e) { setError(e.message); }
    finally { setBusy(null); }
  }

  async function overturn(proof) {
    if (!window.confirm(`Overturn the rejection of order #${proof.orderId}? The delivery partner's debt is cancelled and they earn the delivery points.`)) return;
    setBusy(proof.id); setError("");
    try { await adminApi.overturnProof(proof.id); await load(); }
    catch (e) { setError(e.message); }
    finally { setBusy(null); }
  }

  return <div className="page-stack">
    <div className="welcome-row"><div><span className="eyebrow">PLATFORM CONTROL CENTER</span><h1>Handover photos</h1><p className="muted">The donor sees a photo, and the delivery partner is paid, only after you approve it. The automatic check only gives its opinion.</p></div><div className="form-actions"><button className={`button ${status === "NeedsReview" ? "button-primary" : "button-outline"}`} onClick={() => open("NeedsReview")}>Waiting</button><button className={`button ${status === "RejectedByAdmin" ? "button-primary" : "button-outline"}`} onClick={() => open("RejectedByAdmin")}>Rejected (appeals)</button><span className="type-pill">{total} {status === "NeedsReview" ? "waiting" : "rejected"}</span></div></div>
    {error && <div className="form-error" dir="auto">{error}</div>}
    {loading ? <p className="muted">Loading photos...</p> : <div className="delivery-order-grid">
      {proofs.map(p => <article className="panel delivery-order" key={p.id}>
        <div className="order-card-top"><span className="order-id">Order #{p.orderId}</span><span className="type-pill">Attempt {p.attemptNo}</span></div>
        {p.imageUrl ? <a href={p.imageUrl} target="_blank" rel="noreferrer"><img className="proof-photo" src={p.imageUrl} alt={`Handover of order ${p.orderId}`}/></a> : <p className="muted">The photo is not available right now.</p>}
        <h3>{p.providerName}</h3><p className="muted">{new Date(p.takenAt).toLocaleString()}</p>
        <AiOpinion decision={p.aiDecision} reasons={p.aiReasons}/>
        {status === "NeedsReview" ? <div className="form-actions">
          <button className="button button-outline" disabled={busy === p.id} onClick={() => review(p, "RejectedByAdmin")}><X size={14}/> Reject</button>
          <button className="button button-primary" disabled={busy === p.id || !p.imageUrl} onClick={() => review(p, "ApprovedByAdmin")}><Check size={14}/> Approve</button>
        </div> : <div className="form-actions">
          <button className="button button-primary" disabled={busy === p.id} onClick={() => overturn(p)}><Check size={14}/> Photo is genuine: overturn</button>
        </div>}
      </article>)}
      {!proofs.length && !error && <div className="panel empty-state">{status === "NeedsReview" ? "No photos are waiting for review." : "No rejected photos."}</div>}
    </div>}
    <Pager page={page} pages={Math.ceil(total / PAGE_SIZE)} disabled={loading} onChange={setPage}/>
  </div>;
}

const REASONS = {
  FACE: "a face is visible", POSSIBLE_FACE: "maybe a face", NO_HAND: "no hand", NO_PACKAGE: "no box", NOT_HELD: "the hand does not hold the box",
  NOT_OURS: "not our box", DOUBTFUL_BRAND: "not sure it is our box", LOW_QUALITY: "not clear", DUPLICATE: "sent before"
};

// FR-20: what the automatic check thought. The administrator decides.
function AiOpinion({ decision, reasons = [] }) {
  if (!decision) return <p className="tiny-muted">Automatic check: no answer.</p>;
  const label = { Accept: "looks right", Retake: "looks wrong", Review: "not sure" }[decision] || decision;
  return <p className="tiny-muted">Automatic check: {label}{reasons?.length ? ` (${reasons.map(r => REASONS[r] || r).join(", ")})` : ""}</p>;
}
