
import { useEffect, useState } from "react";
import {
  ArrowRight,
  ArrowUpRight,
  Heart,
  Leaf,
  Sparkles,
  Utensils,
  Users,
  Wallet
} from "lucide-react";
import { useNavigate } from "react-router-dom";

import StatCard from "../components/StatCard";
import MealCard from "../components/MealCard";
import StatusBadge from "../components/StatusBadge";
import { apiRequest, ordersApi } from "../services/api";
import { useAuth } from "../context/AuthContext";

export default function DonorHome() {
  const navigate = useNavigate();
  const { user } = useAuth();

  const [filter, setFilter] = useState("All meals");
  const [meals, setMeals] = useState([]);
  const [activity, setActivity] = useState([]);
  const [mealsLoading, setMealsLoading] = useState(true);
  const [mealsError, setMealsError] = useState("");

  useEffect(() => {
    async function loadMeals() {
      try {
        setMealsLoading(true);
        setMealsError("");

        const response = await apiRequest(
          "/meals?Page=1&PageSize=20"
        );

        const mealsList = (response?.items || response?.data?.items || []).map((meal) => ({
          id: meal.id,
          restaurantId: meal.restaurantId,
          name: meal.name,
          description: meal.description,
          image: meal.imageUrl,
          price: meal.discountedPrice,
          oldPrice: meal.originalPrice,
          restaurant: meal.restaurantName,
          area: meal.restaurantAddress,
          time: meal.pickupUntil,
          category: "Meals",
          quantityAvailable: meal.quantityAvailable
        }));

        setMeals(mealsList);
        try {
          const orderResponse = await ordersApi.mine({ Page: 1, PageSize: 5 });
          setActivity((orderResponse?.items || []).map(o => ({ id: `#${o.id}`, title: (o.items || []).map(i => `${i.quantity} × ${i.mealName}`).join(", "), place: o.restaurantName, date: new Date(o.createdAt).toLocaleDateString(), amount: `EGP ${o.breakdown?.totalAmount ?? 0}`, status: o.status })));
        } catch (orderError) { console.warn("Could not load donor order history", orderError); }
      } catch (error) {
        console.error("Failed to load meals:", error);
        setMealsError(error.message || "Could not load meals.");
      } finally {
        setMealsLoading(false);
      }
    }

    loadMeals();
  }, []);

  const visible = filter === "All meals"
    ? meals
    : meals.filter(
        meal => meal.category === filter
      );

  return (
    <div className="page-stack">

      <section className="welcome-row">
        <div>
          <span className="eyebrow">
            {new Date().toLocaleDateString(undefined, { weekday: "long", day: "numeric", month: "long", year: "numeric" }).toUpperCase()}
          </span>

          <h1>
            Good afternoon, {user?.name || "there"} <span>✦</span>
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
            <b>24</b>
            <small>
              meals shared
              <br />
              by you
            </small>
          </div>
        </div>
      </section>

      <section className="stats-grid">
        <StatCard
          icon={Utensils}
          label="Meals donated"
          value={activity.length ? String(activity.length) : "0"}
          change="+6 this month"
          tone="green"
        />

        <StatCard
          icon={Users}
          label="People supported"
          value="—"
          change="Making a difference"
          tone="orange"
        />

        <StatCard
          icon={Wallet}
          label="Total given"
          value="—"
          change="Across 8 donations"
          tone="purple"
        />

        <StatCard
          icon={Heart}
          label="Impact score"
          value="—"
          change="You're doing amazing"
          tone="pink"
        />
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
            View all meals <ArrowUpRight size={16} />
          </button>
        </div>

        <div className="filter-row">
          {["All meals", "Healthy", "Italian", "Vegan", "Egyptian"].map((f) => (
            <button
              key={f}
              className={
                filter === f
                  ? "filter-chip selected"
                  : "filter-chip"
              }
              onClick={() => setFilter(f)}
            >
              {f}
            </button>
          ))}
        </div>

        {mealsLoading ? (
          <p className="muted">
            Loading available meals...
          </p>
        ) : mealsError ? (
          <div className="form-error" dir="auto">
            {mealsError}
          </div>
        ) : visible.length === 0 ? (
          <div className="empty-state">
            <Utensils size={32} />

            <h3>No meals available right now</h3>

            <p className="muted">
              There are currently no available meals.
              Please check again later.
            </p>
          </div>
        ) : (
          <div className="meal-grid">
            {visible.map((meal) => (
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
                    No recent activity yet.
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
