import { useEffect, useState } from "react";
import { useLocation, useNavigate } from "react-router-dom";
import { ArrowLeft, ArrowRight, ShieldCheck, CreditCard, CheckCircle2 } from "lucide-react";
import { areasApi, ordersApi } from "../services/api";
import { payOrder } from "../utils/payment";

export default function Checkout() {
  const location = useLocation(); const navigate = useNavigate(); const meal = location.state?.meal;
  const [qty,setQty]=useState(location.state?.quantity||1); const [loading,setLoading]=useState(false); const [error,setError]=useState(""); const [order,setOrder]=useState(null);
  const [areas,setAreas]=useState([]); const [areaId,setAreaId]=useState(""); const [quote,setQuote]=useState(null);
  useEffect(()=>{ areasApi.list().then(r=>setAreas(r?.items||[])).catch(e=>setError(e.message)); },[]);
  useEffect(()=>{ setQuote(null); if(!areaId||!meal?.restaurantId) return; let live=true; ordersApi.deliveryQuote(meal.restaurantId,areaId).then(q=>{if(live)setQuote(q);}).catch(e=>{if(live)setError(e.message);}); return ()=>{live=false;}; },[areaId,meal?.restaurantId]);
  if (!meal?.id || !meal?.restaurantId) return <div className="page-stack"><div className="form-error" dir="auto">Choose a meal from the available meals page before checkout.</div><button className="button button-primary" onClick={()=>navigate("/donor")}>Browse meals</button></div>;
  async function confirm() {
    setLoading(true); setError("");
    try {
      // A retry pays the order already created instead of placing (and reserving) a second one.
      let current = order;
      if (!current) { current = await ordersApi.place({ restaurantId: meal.restaurantId, areaId: Number(areaId), items: [{ mealId: meal.id, quantity: qty }] }); setOrder(current); }
      await payOrder(current.id);
    } catch(e) { if (e.data?.code === "PAYMENT_WINDOW_CLOSED") setOrder(null); setError(e.message || "Could not create the order."); }
    finally { setLoading(false); }
  }
  const price = Number(meal.price || 0) * qty;
  return <div className="page-stack"><button className="back-button" onClick={()=>navigate(-1)}><ArrowLeft size={16}/> Back</button><div className="page-intro"><span className="eyebrow">ALMOST THERE</span><h1>Complete your donation.</h1><p className="muted">The backend will calculate and confirm the final price before payment.</p></div><div className="checkout-grid"><section className="panel"><h2>Donation details</h2><div className="checkout-meal">{meal.image&&<img src={meal.image} alt=""/>}<div><b>{meal.name}</b><small>{meal.restaurant}</small><strong>EGP {Number(meal.price).toFixed(2)}</strong></div></div><label className="field-label">Number of meals</label><div className="counter compact"><button disabled={Boolean(order)} onClick={()=>setQty(Math.max(1,qty-1))}>−</button><b>{qty}</b><button disabled={Boolean(order)} onClick={()=>setQty(Math.min(Number(meal.quantityAvailable||20),qty+1))}>+</button></div><label className="field-label">Where should the meals go?</label><select value={areaId} disabled={Boolean(order)} onChange={e=>{setAreaId(e.target.value);setError("");}}><option value="">Choose a distribution area</option>{areas.map(a=><option key={a.id} value={a.id}>{a.nameAr||a.nameEn}</option>)}</select><p className="tiny-muted">The delivery fee depends on the distance from the restaurant to this area.</p><div className="divider"/><h3>Payment method</h3><div className="payment-choice"><CreditCard size={20}/><span><b>Card payment</b><small>Secure payment through Paymob</small></span><i/></div><div className="secure-caption"><ShieldCheck size={16}/> Payment details are handled by the payment gateway.</div></section><section className="panel price-panel"><h2>Order estimate</h2><div className="price-line"><span>Meals subtotal</span><b>EGP {price.toFixed(2)}</b></div><div className="price-line"><span>Delivery{quote?.distanceKm!=null?` (${Number(quote.distanceKm).toFixed(1)} km)`:""}</span><b>{quote?`EGP ${Number(quote.deliveryFee).toFixed(2)}`:"Choose an area"}</b></div><p className="tiny-muted">Platform and payment fees are added by the server and shown before payment.</p>{error&&<div className="form-error" dir="auto">{error}</div>}{order&&<p className="inline-success">Order #{order.id} was created. Total: EGP {order.breakdown?.totalAmount}. You can also pay it later from Order tracking.</p>}<button className="button button-primary button-full" disabled={loading||!areaId} onClick={confirm}>{loading?"Connecting to payment...":"Continue to secure payment"} <ArrowRight size={16}/></button></section></div></div>;
}
