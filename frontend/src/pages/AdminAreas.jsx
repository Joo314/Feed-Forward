import { useEffect, useState } from "react";
import { Pencil, Plus, Save } from "lucide-react";
import StatusBadge from "../components/StatusBadge";
import { adminApi } from "../services/api";
import { loadAll } from "../utils/paging";

const EMPTY = { nameAr: "", nameEn: "", latitude: "", longitude: "", isActive: true };

// FR-22.4: the drop-off areas donors and restaurants choose from. An area is switched off, never deleted, because old orders keep it.
export default function AdminAreas() {
  const [areas, setAreas] = useState([]);
  const [form, setForm] = useState(null); // null = closed; form.id is set while editing
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [done, setDone] = useState("");

  async function load() {
    try { setAreas(await loadAll(adminApi.areas)); }
    catch (e) { setError(e.message); }
    finally { setLoading(false); }
  }
  useEffect(() => { load(); }, []);

  function open(values) { setForm(values); setError(""); setDone(""); }
  const change = event => setForm(f => ({ ...f, [event.target.name]: event.target.value }));

  async function save(area, message) {
    const { id, ...values } = area;
    const payload = { ...values, latitude: Number(area.latitude), longitude: Number(area.longitude) };
    setBusy(true); setError(""); setDone("");
    try {
      await (id ? adminApi.updateArea(id, payload) : adminApi.addArea(payload));
      setForm(null); setDone(message); await load();
    } catch (e) { setError(e.message); }
    finally { setBusy(false); }
  }

  function toggle(area) {
    if (area.isActive && !window.confirm(`Turn off ${area.nameEn}? Donors and restaurants can no longer choose it for new orders.`)) return;
    save({ ...area, isActive: !area.isActive }, `${area.nameEn} is ${area.isActive ? "off" : "on"}.`);
  }

  return <div className="page-stack">
    <div className="welcome-row"><div><span className="eyebrow">PLATFORM CONTROL CENTER</span><h1>Areas</h1><p className="muted">Where meals can be delivered. The distance from the restaurant to the area sets the delivery points.</p></div><button className="button button-primary" disabled={busy} onClick={() => open(EMPTY)}><Plus size={14}/> Add area</button></div>
    {error && <div className="form-error" dir="auto">{error}</div>}
    {done && <p className="inline-success">{done}</p>}
    {form && <form className="panel" onSubmit={e => { e.preventDefault(); save(form, `${form.nameEn} saved.`); }}>
      <h2>{form.id ? "Edit area" : "New area"}</h2>
      <p className="muted settings-hint">To get the coordinates, right-click the middle of the area in Google Maps. The first number is the latitude.</p>
      <div className="form-grid">
        <label>Arabic name<input name="nameAr" dir="rtl" required minLength={2} maxLength={100} value={form.nameAr} onChange={change}/></label>
        <label>English name<input name="nameEn" required minLength={2} maxLength={100} value={form.nameEn} onChange={change}/></label>
        <label>Latitude<input name="latitude" type="number" required min={-90} max={90} step="any" value={form.latitude} onChange={change}/></label>
        <label>Longitude<input name="longitude" type="number" required min={-180} max={180} step="any" value={form.longitude} onChange={change}/></label>
      </div>
      <div className="form-actions"><button type="button" className="button button-outline" disabled={busy} onClick={() => setForm(null)}>Cancel</button><button className="button button-primary" disabled={busy}><Save size={14}/> {busy ? "Saving..." : "Save"}</button></div>
    </form>}
    {loading ? <p className="muted">Loading areas...</p> : <section className="panel"><div className="table-wrap"><table>
      <thead><tr><th>Area</th><th>Location</th><th>Status</th><th></th></tr></thead>
      <tbody>{areas.map(a => <tr key={a.id}>
        <td><b>{a.nameEn}</b><small>{a.nameAr}</small></td>
        <td>{a.latitude}, {a.longitude}</td>
        <td><StatusBadge>{a.isActive ? "Active" : "Off"}</StatusBadge></td>
        <td><div className="filter-row"><button className="button button-outline button-small" disabled={busy} onClick={() => open(a)}><Pencil size={12}/> Edit</button><button className="button button-outline button-small" disabled={busy} onClick={() => toggle(a)}>{a.isActive ? "Turn off" : "Turn on"}</button></div></td>
      </tr>)}{!areas.length && !error && <tr><td colSpan="4">No areas yet.</td></tr>}</tbody>
    </table></div></section>}
  </div>;
}
