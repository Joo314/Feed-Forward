import { useEffect, useState } from "react";
import { Check, Package, Truck, Camera, HandHeart } from "lucide-react";
import StatusBadge from "../components/StatusBadge";
import { donationsApi, ordersApi } from "../services/api";
import Feedback from "../components/Feedback";
import { useAction } from "../utils/useAction";
import { money, words } from "../utils/format";
import { payOrder, paySplitDonation } from "../utils/payment";

export default function Tracking() {
  const [orders,setOrders]=useState([]); const [selected,setSelected]=useState(0); const [loading,setLoading]=useState(true); const [error,setError]=useState("");
  const load=()=>ordersApi.mine({Page:1,PageSize:50}).then(r=>setOrders(r?.items||[])).catch(e=>setError(e.message)).finally(()=>setLoading(false));
  useEffect(()=>{load();},[]);
  const cancelling=useAction();
  async function cancel(){if(!window.confirm(donationId?"Cancel this split donation? All of its orders are cancelled.":`Cancel order #${currentId}?`))return;await cancelling.run(()=>donationId?donationsApi.cancel(donationId):ordersApi.cancel(currentId));await load();}
  const current=orders[selected]; const [paying,setPaying]=useState(false); const [actionError,setActionError]=useState(""); const [proof,setProof]=useState(null);
  const currentId=current?.id; const donationId=current?.donationId; const delivered=current?.status==="Delivered";
  useEffect(()=>{setActionError("");setProof(null);if(!delivered)return undefined;let alive=true;ordersApi.proof(currentId).then(p=>{if(alive)setProof(p);}).catch(e=>{if(!alive)return;if(e.status===404)setProof(false);else setActionError(e.message);});return()=>{alive=false;};},[currentId,delivered]);
  async function pay(){setPaying(true);setActionError("");try{await (donationId?paySplitDonation(donationId):payOrder(currentId));}catch(e){setActionError(e.message);setPaying(false);}}
  const steps=[{title:"Order placed",desc:"Your order was received.",icon:Check,states:["PendingPayment","Paid","ReadyForPickup","Assigned","PickedUp","UnderReview","Delivered"]},{title:"Restaurant preparing",desc:"The restaurant is preparing your meals.",icon:Package,states:["Paid","ReadyForPickup","Assigned","PickedUp","UnderReview","Delivered"]},{title:"Picked up by delivery partner",desc:"Your order is with the delivery partner.",icon:Truck,states:["PickedUp","UnderReview","Delivered"]},{title:"Handed over",desc:"The delivery has been completed.",icon:Camera,states:["Delivered"]}];
  return <div className="page-stack"><div className="page-intro"><span className="eyebrow">YOUR DONATIONS</span><h1>Every step, in the know.</h1><p className="muted">Follow your donation from the restaurant to the community.</p></div>{loading?<p className="muted">Loading your orders...</p>:error?<div className="form-error" dir="auto">{error}</div>:!current?<div className="panel empty-state">No orders yet. Your donations will appear here after checkout.</div>:<div className="tracking-grid"><section className="panel"><div className="panel-heading between"><div><h2>Order timeline</h2><p>Order #{current.id} · {current.restaurantName}</p></div><StatusBadge>{current.status}</StatusBadge></div>{current.trackDelivery?<div className="timeline">{steps.map((s)=>{const done=s.states.some(x=>String(current.status).toLowerCase()===x.toLowerCase());return <div className={`timeline-step ${done?"done":""}`} key={s.title}><div className="timeline-icon"><s.icon size={17}/></div><div className="timeline-copy"><b>{s.title}</b><p>{s.desc}</p></div><small>{done?"Complete":"Waiting"}</small></div>;})}</div>:<p className="muted">You chose not to track this donation, so you only hear the final result.</p>}{current.keptByPlatformAt&&<div className="privacy-card"><HandHeart size={20}/><div><b>Your donation goes on.</b><p>The meals did not arrive. As you chose, the money is kept for another donation.</p></div></div>}{actionError&&<div className="form-error" dir="auto">{actionError}</div>}{donationId&&<p className="muted">Part of split donation #{donationId}: its orders are paid or cancelled together.</p>}{current.status==="PendingPayment"&&<button className="button button-primary button-full" disabled={paying} onClick={pay}>{paying?"Opening payment...":donationId?"Pay the whole donation":"Pay now"}</button>}{current.status==="PendingPayment"&&<button className="button button-outline button-full cancel-order" disabled={paying||cancelling.busy} onClick={cancel}>{cancelling.busy?"Cancelling...":"Cancel order"}</button>}<Feedback error={cancelling.error}/>{proof===false&&<p className="inline-success">The meals were handed over. You see the photo here after the platform team approves it.</p>}{proof&&<img className="proof-photo" src={proof.imageUrl} alt="Handover"/>}{delivered&&<ReportForm key={currentId} orderId={currentId} onSent={load}/>}{current.status==="UnderReview"&&<p className="inline-success">The admin is checking this order. You get a notification with the answer.</p>}<div className="privacy-card"><Camera size={20}/><div><b>Your proof respects privacy.</b><p>Handover proof is shared only when it has been approved for visibility.</p></div></div></section><aside className="panel order-list-panel"><h2>Recent donations</h2>{orders.map((o,i)=><button key={o.id} className={`order-select ${selected===i?"chosen":""}`} onClick={()=>setSelected(i)}><span><b>Order #{o.id}</b><small>{o.restaurantName}</small></span><span><b>{money(o.breakdown.totalAmount)}</b><small>{words(o.status)}</small></span></button>)}</aside></div>}</div>;
}

// FR-23: only for a delivered order, within 24 hours of the photo, once. The API checks all of it.
function ReportForm({ orderId, onSent }) {
  const [open, setOpen] = useState(false);
  const [reason, setReason] = useState("");
  const action = useAction();
  if (!open) return <button className="text-button" onClick={() => setOpen(true)}>Report a problem with this delivery</button>;
  async function send(e) {
    e.preventDefault();
    if (await action.run(() => ordersApi.report(orderId, reason))) onSent();
  }
  return <form className="form-stack report-form" onSubmit={send}>
    <label>What is wrong?<textarea dir="auto" required minLength={10} maxLength={500} placeholder="At least 10 characters" value={reason} onChange={e => setReason(e.target.value)}/></label>
    <Feedback {...action}/>
    <div className="form-actions"><button type="button" className="button button-outline" onClick={() => setOpen(false)}>Close</button><button className="button button-primary" disabled={action.busy}>{action.busy ? "Sending..." : "Send report"}</button></div>
  </form>;
}
