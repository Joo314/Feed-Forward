import { useState } from "react";
import { MapPin, Clock, Heart, ArrowUpRight, Utensils } from "lucide-react";
export default function MealCard({ meal, onDonate }) {
  const [broken, setBroken] = useState(false);
  const saving = Math.round((1 - meal.price / meal.oldPrice) * 100);
  return <article className="meal-card">
    <div className="meal-photo">{meal.image && !broken ? <img src={meal.image} alt={meal.name} onError={() => setBroken(true)} /> : <div className="meal-photo-empty" role="img" aria-label="No photo"><Utensils size={34}/></div>}<span className="discount-pill">{saving}% off</span><button className="heart-button" aria-label="Save meal"><Heart size={17}/></button></div>
    <div className="meal-body">
      <div className="eyebrow">{meal.category}</div>
      <h3>{meal.name}</h3>
      <p className="muted">{meal.restaurant}</p>
      <div className="meal-meta"><span><MapPin size={14}/>{meal.area}</span><span><Clock size={14}/>Until {new Date(meal.time).toLocaleString([], { dateStyle: "medium", timeStyle: "short" })}</span></div>
      <div className="meal-bottom"><div><strong>EGP {meal.price}</strong><del>EGP {meal.oldPrice}</del></div><button className="button button-dark button-small" onClick={onDonate}>Donate <ArrowUpRight size={15}/></button></div>
    </div>
  </article>;
}
