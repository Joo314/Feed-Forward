
import { useState } from "react";
import { Link, useLocation, useNavigate } from "react-router-dom";
import {
  ArrowRight, Eye, EyeOff, Leaf,
  ShieldCheck, HeartHandshake
} from "lucide-react";

import Brand from "../components/Brand";
import { useAuth } from "../context/AuthContext";

export default function Login() {
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [show, setShow] = useState(false);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);

  const { login } = useAuth();
  const navigate = useNavigate();
  const notice = useLocation().state?.notice;

  async function submit(e) {
    e.preventDefault();
    setError("");
    setLoading(true);

    const result = await login(email, password);

    setLoading(false);

    if (result.ok) {
      navigate("/");
    } else {
      setError(result.message);
    }
  }

  return (
    <div className="auth-page">
      <section className="auth-visual">
        <div className="auth-visual-top">
          <Brand light />
        </div>

        <div className="auth-message">
          <span className="hero-kicker">
            <Leaf size={15} /> GOOD FOOD. GOOD PEOPLE.
          </span>

          <h1>
            Make every meal<br />
            <em>mean more.</em>
          </h1>

          <p>
            Connecting surplus food with people who need it.
            One thoughtful donation at a time.
          </p>

          <div className="auth-impact">
            <div className="impact-avatars">
              <i>M</i><i>A</i><i>S</i><i>+</i>
            </div>
            <span>
              <b>Real food. Real impact.</b>
              <small>Be part of a better food future.</small>
            </span>
          </div>
        </div>

        <div className="auth-visual-foot">
          <span>Feed Forward · Give food a second chance</span>
          
        </div>
      </section>

      <section className="auth-form-side">
        <div className="auth-form-wrap">
          <div className="mobile-brand"><Brand /></div>

          <span className="eyebrow">WELCOME BACK</span>
          <h2>Good to see you again.</h2>
          <p className="muted">
            Sign in to continue making a difference.
          </p>

          <form onSubmit={submit} className="form-stack">
            <label>
              Email address
              <input
                type="email"
                value={email}
                onChange={e => setEmail(e.target.value)}
                placeholder="you@example.com"
                required
              />
            </label>

            <label>
              Password
              <div className="password-wrap">
                <input
                  type={show ? "text" : "password"}
                  value={password}
                  onChange={e => setPassword(e.target.value)}
                  required
                />
                <button
                  type="button"
                  aria-label={show ? "Hide password" : "Show password"}
                  onClick={() => setShow(!show)}
                >
                  {show ? <EyeOff size={17} /> : <Eye size={17} />}
                </button>
              </div>
            </label>

            <Link className="forgot-link" to="/forgot-password">Forgot your password?</Link>

            {notice && !error && <p className="inline-success">{notice}</p>}
            {error && <div className="form-error" dir="auto">{error}</div>}

            <button
              className="button button-primary button-full"
              disabled={loading}
            >
              {loading ? "Signing in..." : "Sign in"}
              {!loading && <ArrowRight size={17} />}
            </button>
          </form>

          <div className="demo-note">
            <ShieldCheck size={17} />
            <span>
              <b>Secure sign in</b>
              <small>Your account is verified by Feed Forward.</small>
            </span>
          </div>

          <p className="auth-switch">
            New to Feed Forward? <Link to="/register">Create an account</Link>
          </p>

          <div className="auth-privacy">
            <HeartHandshake size={15} />
            Food with purpose. Impact with dignity.
          </div>
        </div>
      </section>
    </div>
  );
}
