import { useEffect, useState } from "react";
import { Wallet, Send } from "lucide-react";
import { adminApi } from "../services/api";

// Manual settlement: what each restaurant and delivery partner can be paid now. The admin sends the money by InstaPay
// or wallet, then records the transfer reference here. A negative amount is a delivery partner's debt to the platform.
export default function AdminPayouts() {
  const [rows, setRows] = useState([]);
  const [refs, setRefs] = useState({});
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(null);
  const [error, setError] = useState("");
  const [done, setDone] = useState("");

  async function load() {
    try { setRows(await adminApi.payoutBalances() || []); }
    catch (e) { setError(e.message); }
    finally { setLoading(false); }
  }
  useEffect(() => { load(); }, []);

  const key = r => `${r.payeeType}-${r.payeeId}`;
  async function settle(r) {
    const transferRef = (refs[key(r)] || "").trim();
    if (!transferRef) { setError("Write the InstaPay / wallet transfer reference first."); return; }
    const owes = Number(r.amount) < 0;
    if (!window.confirm(owes
      ? `Confirm you received EGP ${Math.abs(r.amount).toFixed(2)} from ${r.payeeName}?`
      : `Confirm you sent EGP ${Number(r.amount).toFixed(2)} to ${r.payeeName} (${r.walletNumber || "no wallet"})?`)) return;
    setBusy(key(r)); setError(""); setDone("");
    try {
      await adminApi.settlePayee({ payeeType: r.payeeType, payeeId: r.payeeId, transferRef });
      setDone(`${r.payeeName} settled.`); setRefs(v => ({ ...v, [key(r)]: "" })); await load();
    } catch (e) { setError(e.message); }
    finally { setBusy(null); }
  }

  return <div className="page-stack">
    <div className="welcome-row"><div><span className="eyebrow">PLATFORM CONTROL CENTER</span><h1>Payouts</h1><p className="muted">Send each balance by InstaPay or wallet, then record the transfer reference. Delivery points are already converted to EGP.</p></div><span className="type-pill">{rows.length} to settle</span></div>
    {error && <div className="form-error" dir="auto">{error}</div>}
    {done && <p className="inline-success">{done}</p>}
    {loading ? <p className="muted">Loading balances...</p> : <section className="panel"><div className="table-wrap"><table>
      <thead><tr><th>Payee</th><th>Wallet</th><th>Points</th><th>Amount</th><th>Transfer reference</th><th></th></tr></thead>
      <tbody>{rows.map(r => <tr key={key(r)}>
        <td><b>{r.payeeName}</b><small>{r.payeeType === "Restaurant" ? "Restaurant" : "Delivery partner"} · {r.payoutCount} item(s)</small></td>
        <td>{r.walletNumber ? `${r.walletNumber}${r.issuer ? ` · ${r.issuer}` : ""}` : "No wallet yet"}</td>
        <td>{r.payeeType === "Restaurant" ? "—" : r.points}</td>
        <td><b>EGP {Number(r.amount).toFixed(2)}</b>{Number(r.amount) < 0 && <small>Owes the platform</small>}</td>
        <td><input value={refs[key(r)] || ""} maxLength={80} placeholder="e.g. IPN-123456" onChange={e => setRefs(v => ({ ...v, [key(r)]: e.target.value }))}/></td>
        <td><button className="button button-primary" disabled={busy === key(r)} onClick={() => settle(r)}>{Number(r.amount) < 0 ? <><Wallet size={14}/> Received</> : <><Send size={14}/> Sent</>}</button></td>
      </tr>)}{!rows.length && <tr><td colSpan="6">Nothing to settle right now.</td></tr>}</tbody>
    </table></div></section>}
  </div>;
}
