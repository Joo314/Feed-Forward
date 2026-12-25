import { useEffect, useState } from "react";
import { ArrowLeft, ImagePlus, Clock, CheckCircle2 } from "lucide-react";
import { Navigate, useLocation, useNavigate } from "react-router-dom";
import { mealsApi } from "../services/api";
import { IMAGE_ACCEPT, MEAL_IMAGE_MAX_BYTES, prepareImage } from "../utils/image";

const timeOf = value => { const d = new Date(value); return `${String(d.getHours()).padStart(2, "0")}:${String(d.getMinutes()).padStart(2, "0")}`; };
const DAY_MS = 24 * 60 * 60 * 1000;

// Lists a new meal, or edits the one My meals passes in (/restaurant/edit-meal).
export default function AddMeal() {
  const { pathname, state } = useLocation(); const editing = pathname.endsWith("/edit-meal"); const meal = editing ? state?.meal : null;
  const back = editing ? "/restaurant/meals" : "/restaurant";
  const [form,setForm]=useState(meal ? {name:meal.name,description:meal.description||"",original:meal.originalPrice,reduced:meal.discountedPrice,quantity:meal.quantityListed,pickup:timeOf(meal.pickupUntil)} : {name:"",description:"",original:"",reduced:"",quantity:"",pickup:"21:30"}); const [saved,setSaved]=useState(false); const [loading,setLoading]=useState(false); const [error,setError]=useState(""); const [photo,setPhoto]=useState(null); const navigate=useNavigate();
  const update=e=>setForm({...form,[e.target.name]:e.target.value});
  const [preview,setPreview]=useState(""); const [photoError,setPhotoError]=useState(""); const [preparing,setPreparing]=useState(false);
  useEffect(()=>{ if(!photo){setPreview("");return undefined;} const url=URL.createObjectURL(photo); setPreview(url); return ()=>URL.revokeObjectURL(url); },[photo]);
  async function choosePhoto(e){
    const input=e.target; const file=input.files?.[0]; if(!file) return;
    setPhotoError(""); setPhoto(null); setPreparing(true);
    try { setPhoto(await prepareImage(file, MEAL_IMAGE_MAX_BYTES)); }
    catch(err){ setPhotoError(err.message); }
    finally { input.value=""; setPreparing(false); }
  }
  async function submit(e){
    e.preventDefault(); setLoading(true); setError("");
    try {
      const now = new Date(); const until = new Date(); const [hours, minutes] = form.pickup.split(":").map(Number); until.setHours(hours, minutes, 0, 0); if (until <= now) until.setDate(until.getDate()+1);
      // An edit keeps the start of the pickup, unless the window would pass the 24 hours the API allows.
      const from = meal && until - new Date(meal.pickupFrom) <= DAY_MS ? new Date(meal.pickupFrom) : new Date();
      const data = new FormData();
      data.append("name", form.name); data.append("description", form.description);
      data.append("originalPrice", form.original); data.append("discountedPrice", form.reduced);
      data.append("quantity", form.quantity); data.append("pickupFrom", from.toISOString()); data.append("pickupUntil", until.toISOString());
      if (photo) data.append("image", photo);
      await (meal ? mealsApi.update(meal.id, data) : mealsApi.create(data)); setSaved(true);
    } catch (err) { setError(err.message || "Could not save the meal."); }
    finally { setLoading(false); }
  }
  if(editing&&!meal)return <Navigate to="/restaurant/meals" replace/>;
  if(saved)return <div className="success-screen"><div className="success-mark"><CheckCircle2 size={42}/></div><h1>{meal ? "Meal updated." : "Meal added to your listings."}</h1><p className="muted">Your meal has been saved by the Feed Forward API.</p><button className="button button-primary" onClick={()=>navigate(back)}>{editing ? "Back to my meals" : "Back to dashboard"}</button></div>;
  return <div className="page-stack"><button className="back-button" onClick={()=>navigate(back)}><ArrowLeft size={16}/> {editing ? "My meals" : "Dashboard"}</button><div className="page-intro"><span className="eyebrow">REDUCE FOOD WASTE</span><h1>{editing ? "Edit your meal." : "List your surplus meal."}</h1><p className="muted">Give good food another chance. Add clear details so donors know what they're supporting.</p></div><form className="panel meal-form" onSubmit={submit}><div className="form-grid"><label className="span-two">Meal name<input name="name" value={form.name} onChange={update} required placeholder="e.g. Grilled chicken bowl"/></label><label className="span-two">Description<textarea name="description" value={form.description} onChange={update} placeholder="Tell donors what's included..."/></label><label>Original price (EGP)<input type="number" min="1" name="original" value={form.original} onChange={update} required/></label><label>Reduced price (EGP)<input type="number" min="1" name="reduced" value={form.reduced} onChange={update} required/></label><label>Available quantity<input type="number" min="1" name="quantity" value={form.quantity} onChange={update} required/></label><label>Pickup until<input type="time" name="pickup" value={form.pickup} onChange={update} required/></label><label className="span-two">Meal photo<div className="upload-box"><ImagePlus size={24}/><b>Upload a meal photo</b><small>{meal?.imageUrl ? "The current photo stays unless you choose a new one" : "Optional"} · JPG, PNG or WebP · large photos are made smaller for you</small>{preview && <img className="upload-preview" src={preview} alt="Selected meal"/>}<input type="file" accept={IMAGE_ACCEPT} disabled={preparing} onChange={choosePhoto}/>{preparing && <small>Preparing photo...</small>}{photo && <small>{photo.name}</small>}{photoError && <div className="form-error" dir="auto">{photoError}</div>}</div></label></div>{error && <div className="form-error" dir="auto">{error}</div>}<div className="food-safety"><Clock size={17}/><span>Only list food that is safe for consumption and can be collected within the selected pickup window.</span></div><div className="form-actions"><button type="button" className="button button-outline" onClick={()=>navigate(back)}>Cancel</button><button className="button button-primary" disabled={loading||preparing}>{loading ? "Saving..." : editing ? "Save changes" : "Publish meal"}</button></div></form></div>;
}
