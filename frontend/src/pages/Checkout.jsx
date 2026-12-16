import { useState } from "react";
import { useLocation, useNavigate } from "react-router-dom";
import { ArrowLeft, ArrowRight, ShieldCheck, CreditCard, CheckCircle2 } from "lucide-react";
import { ordersApi } from "../services/api";

export default function Checkout() {
  const location = useLocation(); const navigate = useNavigate(); const meal = location.state?.meal;
  const [qty,setQty]=useState(location.state?.quantity||1); const [loading,setLoading]=useState(false); const [error,setError]=useState(""); const [order,setOrder]=useState(null);
  if (!meal?.id || !meal?.restaurantId) return <div className="page-stack"><div className="form-error">Choose a meal from the available meals page before checkout.</div><button className="button button-primary" onClick={()=>navigate("/donor")}>Browse meals</button></div>;
  async function confirm() {
    setLoading(true); setError("");
    try {
      const created = await ordersApi.place({ restaurantId: meal.restaurantId, items: [{ mealId: meal.id, quantity: qty }] });
      setOrder(created);
      const payment = await ordersApi.payment(created.id);
      const url = payment?.paymentUrl || payment?.redirectUrl || payment?.url;
      if (url) window.location.assign(url);
      else setError("Your order was created, but the API did not return a payment URL. Check your orders for its current status.");
    } catch(e) { setError(e.message || "Could not create the order."); }
    finally { setLoading(false); }
  }
  const price = Number(meal.price || 0) * qty;
  return <div className="page-stack"><button className="back-button" onClick={()=>navigate(-1)}><ArrowLeft size={16}/> Back</button><div className="page-intro"><span className="eyebrow">ALMOST THERE</span><h1>Complete your donation.</h1><p className="muted">The backend will calculate and confirm the final price before payment.</p></div><div className="checkout-grid"><section className="panel"><h2>Donation details</h2><div className="checkout-meal">{meal.image&&<img src={meal.image} alt=""/>}<div><b>{meal.name}</b><small>{meal.restaurant}</small><strong>EGP {Number(meal.price).toFixed(2)}</strong></div></div><label className="field-label">Number of meals</label><div className="counter compact"><button onClick={()=>setQty(Math.max(1,qty-1))}>−</button><b>{qty}</b><button onClick={()=>setQty(Math.min(Number(meal.quantityAvailable||20),qty+1))}>+</button></div><div className="divider"/><h3>Payment method</h3><div className="payment-choice"><CreditCard size={20}/><span><b>Card payment</b><small>Secure payment through Paymob</small></span><i/></div><div className="secure-caption"><ShieldCheck size={16}/> Payment details are handled by the payment gateway.</div></section><section className="panel price-panel"><h2>Order estimate</h2><div className="price-line"><span>Meals subtotal</span><b>EGP {price.toFixed(2)}</b></div><p className="tiny-muted">Delivery, platform and gateway fees are calculated by the server and shown in the payment flow.</p>{error&&<div className="form-error">{error}</div>}{order&&<p className="inline-success">Order #{order.id} was created.</p>}<button className="button button-primary button-full" disabled={loading} onClick={confirm}>{loading?"Connecting to payment...":"Continue to secure payment"} <ArrowRight size={16}/></button></section></div></div>;
}
