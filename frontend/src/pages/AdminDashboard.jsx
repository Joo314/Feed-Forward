import { useEffect, useState } from "react";
import { Users, Search, Check, X, Ban } from "lucide-react";
import StatCard from "../components/StatCard";
import StatusBadge from "../components/StatusBadge";
import { adminApi } from "../services/api";
import { useAuth } from "../context/AuthContext";
const roles={0:"Donor",1:"Restaurant",2:"Delivery provider",3:"Admin"};
// Only the changes the API allows from the current state (FR-02.2).
function actionsFor(account, me) {
  if (account.userId === me.id) return [];
  const status = account.approvalStatus ?? (account.isActive ? "Approved" : "Suspended");
  const approve = [status === "Suspended" ? "Reactivate" : "Approve", "Approved", Check];
  return { Pending: [approve, ["Reject", "Rejected", X]], Approved: [["Suspend", "Suspended", Ban]], Rejected: [approve], Suspended: [approve] }[status] || [];
}
export default function AdminDashboard(){const {user:me}=useAuth();const [users,setUsers]=useState([]);const [query,setQuery]=useState("");const [loading,setLoading]=useState(true);const [error,setError]=useState("");const [busy,setBusy]=useState(null);
 async function load(){try{const r=await adminApi.accounts({Search:query||undefined,Page:1,PageSize:50});setUsers(r?.items||[]);}catch(e){setError(e.message||"Could not load accounts.");}finally{setLoading(false);}}
 useEffect(()=>{const timer=setTimeout(load,250);return()=>clearTimeout(timer);},[query]);
 async function update(id,status){setBusy(id);setError("");try{await adminApi.updateAccount(id,{status,reviewNote:status==="Approved"?"Approved through admin dashboard":"Updated through admin dashboard"});await load();}catch(e){setError(e.message||"Could not update account.");}finally{setBusy(null);}}
 const pending=users.filter(u=>String(u.approvalStatus).toLowerCase()==="pending"||u.approvalStatus===0).length;
 return <div className="page-stack"><div className="welcome-row"><div><span className="eyebrow">PLATFORM CONTROL CENTER</span><h1>Administrator dashboard</h1><p className="muted">Review real user accounts and approval requests.</p></div><span className="admin-live"><i/> Live account data</span></div>{error&&<div className="form-error" dir="auto">{error}</div>}<div className="stats-grid"><StatCard icon={Users} label="Accounts in results" value={String(users.length)} change="Current page" tone="green"/><StatCard icon={Users} label="Pending review" value={String(pending)} change="Needs attention" tone="orange"/></div><div className="admin-columns"><section className="panel"><div className="section-heading"><div><h2>Account approvals</h2><p className="muted">Approve, reject or suspend accounts.</p></div><span className="type-pill">{pending} pending</span></div><div className="search-field"><Search size={16}/><input placeholder="Search by name or email..." value={query} onChange={e=>setQuery(e.target.value)}/></div>{loading?<p className="muted">Loading accounts...</p>:<div className="approval-list">{users.map(u=><div className="approval-row" key={u.userId}><div className="approval-avatar">{u.name?.[0]||"?"}</div><div className="approval-info"><b>{u.restaurantName||u.name}</b><small>{roles[u.role]??u.role} · {u.email} · {u.approvalStatus??(u.isActive?"Active":"Inactive")}</small></div><StatusBadge>{u.approvalStatus??(u.isActive?"Active":"Inactive")}</StatusBadge><div className="approval-actions">{actionsFor(u,me).map(([title,status,Icon])=><button key={status} title={title} aria-label={title} className={status==="Approved"?"approve":""} disabled={busy===u.userId} onClick={()=>update(u.userId,status)}><Icon size={16}/></button>)}</div></div>)}{!users.length&&<p className="muted">No accounts found.</p>}</div>}</section><aside className="panel admin-health"><h2>Account service</h2><div className="health-row"><span>Admin API</span><b><i/> Connected</b></div><div className="health-row"><span>Search</span><b><i/> Live</b></div><p className="tiny-muted">Account state changes are saved through the backend.</p></aside></div></div>}
