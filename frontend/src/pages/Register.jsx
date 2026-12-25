
import { useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { ArrowRight } from "lucide-react";

import Brand from "../components/Brand";
import MoneyTerms from "../components/MoneyTerms";
import { useAuth } from "../context/AuthContext";

export default function Register() {
  const [form, setForm] = useState({
    name: "",
    email: "",
    password: "",
    phone: "",
    role: "Donor",
    restaurantName: "",
    address: "",
    latitude: "",
    longitude: ""
  });

  const [code, setCode] = useState("");
  const [step, setStep] = useState("register");
  const [error, setError] = useState("");
  const [message, setMessage] = useState("");
  const [loading, setLoading] = useState(false);

  const { register, verifyEmail, resendOtp } = useAuth();
  const navigate = useNavigate();

  const update = e => {
    setForm(prev => ({
      ...prev,
      [e.target.name]: e.target.value
    }));
  };

  async function submit(e) {
    e.preventDefault();
    setError("");
    setMessage("");
    setLoading(true);

    const result = await register(form);

    setLoading(false);

    if (result.ok) {
      setStep("verify");
      setMessage(
        "Registration successful. Check your email for the verification code."
      );
    } else {
      setError(result.message);
    }
  }

  async function verify(e) {
    e.preventDefault();
    setError("");
    setLoading(true);

    const result = await verifyEmail(form.email, code);

    setLoading(false);

    if (result.ok) {
      navigate("/login", {
        state: { verified: true }
      });
    } else {
      setError(result.message);
    }
  }

  async function resend() {
    setError("");
    setMessage("");
    setLoading(true);

    const result = await resendOtp(form.email);

    setLoading(false);

    if (result.ok) {
      setMessage("A new verification code has been requested.");
    } else {
      setError(result.message);
    }
  }

  const isRestaurant = form.role === "Restaurant";

  return (
    <div className="auth-page register-page">
      <section className="auth-visual">
        <div className="auth-visual-top">
          <Brand light />
        </div>

        <div className="auth-message">
          <span className="hero-kicker">JOIN THE MOVEMENT</span>

          <h1>
            Good food<br />
            <em>goes further.</em>
          </h1>

          <p>
            Join a community making food rescue simple,
            transparent and full of impact.
          </p>
        </div>

        <div className="auth-visual-foot">
          <span>Feed Forward · Give food a second chance</span>
        </div>
      </section>

      <section className="auth-form-side">
        <div className="auth-form-wrap">
          <div className="mobile-brand">
            <Brand />
          </div>

          {step === "register" ? (
            <>
              <span className="eyebrow">GET STARTED</span>

              <h2>Create your account.</h2>

              <p className="muted">
                A few details and you're ready to make an impact.
              </p>

              <form className="form-stack" onSubmit={submit}>
                <label>
                  Full name
                  <input
                    name="name"
                    value={form.name}
                    onChange={update}
                    required
                    minLength={2}
                    placeholder="Your full name"
                  />
                </label>

                <label>
                  Email address
                  <input
                    name="email"
                    type="email"
                    value={form.email}
                    onChange={update}
                    required
                    placeholder="you@example.com"
                  />
                </label>

                <label>
                  Phone number
                  <input
                    name="phone"
                    type="tel"
                    value={form.phone}
                    onChange={update}
                    required
                    placeholder="01xxxxxxxxx"
                  />
                </label>

                <label>
                  Password
                  <input
                    name="password"
                    type="password"
                    value={form.password}
                    onChange={update}
                    required
                    minLength={8}
                    placeholder="At least 8 characters"
                  />
                </label>

                <label>
                  I want to join as
                  <select
                    name="role"
                    value={form.role}
                    onChange={update}
                  >
                    <option value="Donor">Donor</option>
                    <option value="Restaurant">Restaurant</option>
                    <option value="DeliveryProvider">
                      Delivery provider
                    </option>
                  </select>
                </label>

                {isRestaurant && (
                  <>
                    <div className="eyebrow">
                      RESTAURANT INFORMATION
                    </div>

                    <label>
                      Restaurant name
                      <input
                        name="restaurantName"
                        value={form.restaurantName}
                        onChange={update}
                        required
                        placeholder="Your restaurant name"
                      />
                    </label>

                    <label>
                      Restaurant address
                      <input
                        name="address"
                        value={form.address}
                        onChange={update}
                        required
                        placeholder="Full restaurant address"
                      />
                    </label>

                    <label>
                      Latitude
                      <input
                        name="latitude"
                        type="number"
                        step="any"
                        value={form.latitude}
                        onChange={update}
                        required
                        placeholder="Example: 30.0444"
                      />
                    </label>

                    <label>
                      Longitude
                      <input
                        name="longitude"
                        type="number"
                        step="any"
                        value={form.longitude}
                        onChange={update}
                        required
                        placeholder="Example: 31.2357"
                      />
                    </label>
                  </>
                )}

                {form.role === "Donor" && <MoneyTerms />}

                <label className="terms-check">
                  <input type="checkbox" required />
                  <span>
                    I have read and agree to the{" "}
                    <Link to="/terms" target="_blank">donation terms</Link>.
                  </span>
                </label>

                {error && (
                  <div className="form-error" dir="auto">{error}</div>
                )}

                {message && (
                  <p className="muted">{message}</p>
                )}

                <button
                  className="button button-primary button-full"
                  disabled={loading}
                >
                  {loading ? "Creating account..." : "Create account"}
                  {!loading && <ArrowRight size={17} />}
                </button>
              </form>
            </>
          ) : (
            <>
              <span className="eyebrow">EMAIL VERIFICATION</span>

              <h2>Check your inbox.</h2>

              <p className="muted">
                Enter the verification code sent to {form.email}.
              </p>

              <form className="form-stack" onSubmit={verify}>
                <label>
                  Verification code
                  <input
                    value={code}
                    onChange={e => setCode(e.target.value)}
                    required
                    inputMode="numeric"
                    maxLength={6}
                    placeholder="Enter 6-digit code"
                  />
                </label>

                {error && (
                  <div className="form-error" dir="auto">{error}</div>
                )}

                {message && (
                  <p className="muted">{message}</p>
                )}

                <button
                  className="button button-primary button-full"
                  disabled={loading}
                >
                  {loading ? "Verifying..." : "Verify email"}
                  {!loading && <ArrowRight size={17} />}
                </button>

                <button
                  type="button"
                  className="button button-full"
                  onClick={resend}
                  disabled={loading}
                >
                  Resend verification code
                </button>
              </form>
            </>
          )}

          <p className="auth-switch">
            Already have an account? <Link to="/login">Sign in</Link>
          </p>
        </div>
      </section>
    </div>
  );
}
