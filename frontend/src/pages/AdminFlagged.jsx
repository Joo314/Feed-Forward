import { useEffect, useState } from "react";
import Feedback from "../components/Feedback";
import StatusBadge from "../components/StatusBadge";
import { adminApi } from "../services/api";
import { loadAll } from "../utils/paging";
import { useAction } from "../utils/useAction";

// FR-22.3: delivery partners marked after a problem, such as an order that was picked up and not delivered in time.
export default function AdminFlagged() {
  const [rows, setRows] = useState(null);
  const [error, setError] = useState("");
  const action = useAction();
  const load = () => loadAll(adminApi.flaggedProviders).then(setRows).catch(e => setError(e.message));
  useEffect(() => { load(); }, []);

  async function clear(p) {
    if (!window.confirm(`Remove the mark from ${p.name}?`)) return;
    if (await action.run(() => adminApi.flagProvider(p.providerId, { isFlagged: false }), `${p.name} is no longer marked.`)) load();
  }

  return <div className="page-stack">
    <div className="page-intro"><span className="eyebrow">PLATFORM CONTROL CENTER</span><h1>Marked delivery partners</h1><p className="muted">Partners marked because of a problem in a delivery. To stop one from working, suspend the account from Accounts.</p></div>
    <Feedback error={error || action.error} done={action.done}/>
    {rows ? <section className="panel"><div className="table-wrap"><table>
      <thead><tr><th>Partner</th><th>Reason</th><th>Account</th><th></th></tr></thead>
      <tbody>{rows.map(p => <tr key={p.providerId}><td><b>{p.name}</b><small>{p.phone}</small></td><td className="wrap-cell" dir="auto">{p.flagReason || "—"}</td><td><StatusBadge>{p.approvalStatus}</StatusBadge></td><td><button className="button button-outline button-small" disabled={action.busy} onClick={() => clear(p)}>Remove mark</button></td></tr>)}
        {!rows.length && <tr><td colSpan="4">No marked partners.</td></tr>}</tbody>
    </table></div></section> : !error && <p className="muted">Loading partners...</p>}
  </div>;
}
