
import { useEffect, useRef, useState } from "react";
import {
  ArrowRight,
  ArrowUpRight,
  CheckCircle2,
  Leaf,
  Search,
  Sparkles,
  Utensils,
  Truck,
  Wallet
} from "lucide-react";
import { useLocation, useNavigate } from "react-router-dom";

import StatCard from "../components/StatCard";
import MealCard from "../components/MealCard";
import StatusBadge from "../components/StatusBadge";
import { mealsApi, ordersApi } from "../services/api";
import { useAuth } from "../context/AuthContext";
import { toMealCard } from "../utils/meals";
import { loadAll } from "../utils/paging";
import { money } from "../utils/format";

const MEALS_PER_PAGE = 20;
const IN_PROGRESS = ["Paid", "ReadyForPickup", "Assigned", "Reassigned", "PickedUp"];

function greeting() {
  const hour = new Date().getHours();
  return hour < 12 ? "Good morning" : hour < 18 ? "Good afternoon" : "Good evening";
}

export default function DonorHome() {
  const navigate = useNavigate();
  const { user } = useAuth();
  const { state } = useLocation();
  const searchBox = useRef(null);
  const latest = useRef(0);
  const [search, setSearch] = useState("");

  const [meals, setMeals] = useState([]);
  const [mealsTotal, setMealsTotal] = useState(0);
  const [orders, setOrders] = useState(null);
  const [ordersError, setOrdersError] = useState("");
  const [mealsLoading, setMealsLoading] = useState(true);
  const [mealsError, setMealsError] = useState("");

  async function loadMeals(page) {
    const request = ++latest.current; // only the newest answer is shown
    try {
      setMealsLoading(true);
      setMealsError("");
      const response = await mealsApi.list({ Page: page, PageSize: MEALS_PER_PAGE, Search: search.trim() });
      if (request !== latest.current) return;
      const items = (response?.items || []).map(toMealCard);
      setMeals(shown => page === 1 ? items : [...shown, ...items.filter(m => !shown.some(x => x.id === m.id))]);
      setMealsTotal(response?.totalCount || 0);
    } catch (error) {
      if (request === latest.current) setMealsError(error.message || "Could not load meals.");
    } finally {
      if (request === latest.current) setMealsLoading(false);
    }
  }

  useEffect(() => {
    loadAll(ordersApi.mine).then(setOrders).catch(error => setOrdersError(error.message));
  }, []);

  useEffect(() => {
    const timer = setTimeout(() => loadMeals(1), search ? 250 : 0);
    return () => clearTimeout(timer);
  }, [search]);

  // The search button of the top bar.
  useEffect(() => {
    if (!state?.search) return;
    searchBox.current.scrollIntoView({ block: "center" });
    searchBox.current.focus();
  }, [state?.search]);

  const delivered = (orders || []).filter(o => o.status === "Delivered");
  const mealsShared = delivered.reduce((sum, o) => sum + (o.items || []).reduce((n, i) => n + i.quantity, 0), 0);
  const totalGiven = delivered.reduce((sum, o) => sum + Number(o.breakdown?.totalAmount || 0), 0);
  const inProgress = (orders || []).filter(o => IN_PROGRESS.includes(o.status)).length;
  const stat = value => orders ? value : "—";
  const activity = (orders || []).slice(0, 5).map(o => ({
    id: `#${o.id}`,
    title: (o.items || []).map(i => `${i.quantity} × ${i.mealName}`).join(", "),
    place: o.restaurantName,
    date: new Date(o.createdAt).toLocaleDateString(),
    amount: money(o.breakdown.totalAmount),
    status: o.status
  }));

  return (
    <div className="page-stack">

      <section className="welcome-row">
        <div>
          <span className="eyebrow">
            {new Date().toLocaleDateString(undefined, { weekday: "long", day: "numeric", month: "long", year: "numeric" }).toUpperCase()}
          </span>

          <h1>
            {greeting()}, {user?.name || "there"} <span>✦</span>
          </h1>

          <p className="muted">
            Your kindness is helping good food find a good home.
          </p>
        </div>

        <button
          className="button button-primary"
          onClick={() => navigate("/donor/smart-donate")}
        >
          <Sparkles size={17} />
          Start a donation
        </button>
      </section>

      <section className="donor-hero">
        <div className="donor-hero-copy">
          <span className="hero-kicker">
            <Leaf size={15} />
            YOUR IMPACT, IN ACTION
          </span>

          <h2>
            Every meal shared
            <br />
            is a <em>future changed.</em>
          </h2>

          <p>
            You're part of something bigger.
            Keep turning surplus into smiles.
          </p>

          <button
            className="button button-light"
            onClick={() => navigate("/donor/smart-donate")}
          >
            Donate smartly <ArrowRight size={16} />
          </button>
        </div>

        <div className="hero-orbit">
          <div className="orbit-circle orbit-one" />
          <div className="orbit-circle orbit-two" />

          <div className="hero-food">🥗</div>

          <div className="hero-stat">
            <b>{stat(mealsShared)}</b>
            <small>
              meals shared
              <br />
              by you
            </small>
          </div>
        </div>
      </section>

      <section className="stats-grid">
        <StatCard icon={Utensils} label="Meals donated" value={stat(String(mealsShared))} change="Handed over" tone="green" />
        <StatCard icon={CheckCircle2} label="Completed donations" value={stat(String(delivered.length))} change="Delivered orders" tone="orange" />
        <StatCard icon={Wallet} label="Total given" value={stat(money(totalGiven))} change="Completed donations, fees included" tone="purple" />
        <StatCard icon={Truck} label="In progress" value={stat(String(inProgress))} change="Paid, on the way" tone="pink" />
      </section>

      <section className="section-block">
        <div className="section-heading">
          <div>
            <span className="eyebrow">
              MAKE AN IMPACT TODAY
            </span>

            <h2>Meals waiting to be shared</h2>

            <p className="muted">
              Rescued from today's surplus, ready for a new purpose.
            </p>
          </div>

          <button
            className="text-button"
            onClick={() => navigate("/donor/smart-donate")}
          >
            Find by budget <ArrowUpRight size={16} />
          </button>
        </div>

        <div className="search-field"><Search size={16}/><input ref={searchBox} aria-label="Search meals" placeholder="Search by meal or restaurant..." value={search} onChange={e => setSearch(e.target.value)}/></div>

        {mealsLoading && !meals.length ? (
          <p className="muted">
            Loading available meals...
          </p>
        ) : mealsError && !meals.length ? (
          <div className="form-error" dir="auto">
            {mealsError}
          </div>
        ) : meals.length === 0 ? (
          <div className="empty-state">
            <Utensils size={32} />

            <h3>{search.trim() ? "No meals match your search" : "No meals available right now"}</h3>

            <p className="muted">
              {search.trim() ? "Try another meal or restaurant name." : "There are currently no available meals. Please check again later."}
            </p>
          </div>
        ) : (
          <>
          <div className="meal-grid">
            {meals.map((meal) => (
              <MealCard
                key={meal.id}
                meal={meal}
                onDonate={() =>
                  navigate("/donor/checkout", {
                    state: { meal }
                  })
                }
              />
            ))}
          </div>
          {mealsError && <div className="form-error" dir="auto">{mealsError}</div>}
          {meals.length < mealsTotal && (
            <button className="button button-outline" disabled={mealsLoading} onClick={() => loadMeals(Math.floor(meals.length / MEALS_PER_PAGE) + 1)}>
              {mealsLoading ? "Loading..." : "Show more meals"}
            </button>
          )}
          </>
        )}
      </section>

      <section className="section-block">
        <div className="section-heading">
          <div>
            <span className="eyebrow">
              YOUR JOURNEY
            </span>

            <h2>Recent activity</h2>
          </div>

          <button
            className="text-button"
            onClick={() => navigate("/donor/tracking")}
          >
            See all activity <ArrowRight size={16} />
          </button>
        </div>

        {ordersError && <div className="form-error" dir="auto">{ordersError}</div>}

        <div className="table-card">
          <table>
            <thead>
              <tr>
                <th>Donation</th>
                <th>Restaurant</th>
                <th>Date</th>
                <th>Amount</th>
                <th>Status</th>
              </tr>
            </thead>

            <tbody>
              {activity.length === 0 ? (
                <tr>
                  <td colSpan="5">
                    {orders ? "No recent activity yet." : ordersError ? "—" : "Loading..."}
                  </td>
                </tr>
              ) : (
                activity.map((a) => (
                  <tr key={a.id}>
                    <td>
                      <b>{a.id}</b>
                      <small>{a.title}</small>
                    </td>

                    <td>{a.place}</td>
                    <td>{a.date}</td>
                    <td><b>{a.amount}</b></td>

                    <td>
                      <StatusBadge>
                        {a.status}
                      </StatusBadge>
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </section>

    </div>
  );
}
