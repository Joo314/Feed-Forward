import { useState } from "react";
import { Sparkles, MapPin, SlidersHorizontal, CheckCircle2 } from "lucide-react";
import { useNavigate } from "react-router-dom";
import { mealsApi } from "../services/api";
import { findMatches, toMealCard } from "../utils/meals";
import { loadAll } from "../utils/paging";

const MAX_RESULTS = 8;

export default function SmartDonate() {
  const [budget,setBudget]=useState(250); const [count,setCount]=useState(4); const [area,setArea]=useState(""); const [search,setSearch]=useState(null); const [suggestions,setSuggestions]=useState([]); const [loading,setLoading]=useState(false); const [error,setError]=useState(""); const navigate=useNavigate();
  async function find(){
    setLoading(true); setError("");
    try { const wanted={budget,count,area}; const meals=await loadAll(mealsApi.list); setSuggestions(findMatches(meals,wanted).slice(0,MAX_RESULTS)); setSearch(wanted); }
    catch(e){ setError(e.message||"Could not load recommendations."); }
    finally { setLoading(false); }
  }
  return <div className="page-stack"><div className="page-intro"><span className="eyebrow">SMART DONATION</span><h1>Make your budget go further.</h1><p className="muted">Tell us what you'd like to give. We'll find the meals that fit it.</p></div>
    <div className="smart-layout"><section className="panel smart-form"><div className="panel-heading"><div className="round-icon"><Sparkles size={20}/></div><div><h2>Your donation goals</h2><p>Adjust your preferences to get recommendations.</p></div></div><label className="range-label">Your budget <strong>EGP {budget}</strong></label><input className="range-input" type="range" min="50" max="1000" step="25" value={budget} onChange={e=>setBudget(+e.target.value)}/><div className="range-hints"><span>EGP 50</span><span>EGP 1,000</span></div><label className="field-label">Number of meals</label><div className="counter"><button onClick={()=>setCount(Math.max(1,count-1))}>−</button><b>{count} meals</b><button onClick={()=>setCount(Math.min(20,count+1))}>+</button></div><label className="field-label">Preferred area</label><div className="input-icon"><MapPin size={17}/><input value={area} maxLength={100} onChange={e=>setArea(e.target.value)} placeholder="Any area, or type part of the address"/></div><button className="button button-primary button-full" onClick={find} disabled={loading}><Sparkles size={17}/> {loading?"Finding...":"Find my best matches"}</button>{error&&<div className="form-error" dir="auto">{error}</div>}<div className="safe-note"><CheckCircle2 size={16}/> Recommendations are suggestions. Final stock and prices are confirmed by the platform.</div></section>
      <section className="smart-results"><div className="recommendation-banner"><span className="hero-kicker"><Sparkles size={14}/> SMART MATCH</span><h2>{!search?"A little goes a long way.":suggestions.length?"Your matches are ready.":"No match this time."}</h2><p>{search?`${search.count} meals for up to EGP ${search.budget}${search.area.trim()?` near "${search.area.trim()}"`:""}, cheapest first. Delivery and fees come out of your budget at checkout, so it may cover fewer meals.`:"We'll match available meals to your budget, meal count and preferred area."}</p>{search&&<div className="match-score"><b>{suggestions.length}</b><span>matching options</span></div>}</div><div className="result-title"><div><h3>Recommended meals</h3><p className="muted">Based on your preferences</p></div><SlidersHorizontal size={18}/></div><div className="mini-meal-list">{suggestions.map(m=><button type="button" className="mini-meal" key={m.id} onClick={()=>navigate("/donor/checkout",{state:{meal:toMealCard(m),quantity:search.count,amount:search.budget}})}>{m.imageUrl&&<img src={m.imageUrl} alt=""/>}<div><b>{m.name}</b><small>{m.restaurantName} · {m.restaurantAddress}</small><span className="match-reason">{Number(m.originalPrice)>0?`${Math.round((1-m.discountedPrice/m.originalPrice)*100)}% below original price`:"Available meal"}</span></div><strong>EGP {(m.discountedPrice*search.count).toFixed(2)}</strong></button>)}{search&&!suggestions.length&&<p className="muted">No available meal fits these choices. Try a higher budget, fewer meals or any area.</p>}{!search&&<p className="muted">Choose your budget and select Find my best matches to load live meals.</p>}</div></section></div>
  </div>;
}
