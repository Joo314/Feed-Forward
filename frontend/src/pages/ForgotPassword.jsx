import { useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { ArrowRight } from "lucide-react";
import Brand from "../components/Brand";
import Feedback from "../components/Feedback";
import { authApi } from "../services/api";
import { useAction } from "../utils/useAction";

export default function ForgotPassword() {
  const navigate = useNavigate();
  const [email, setEmail] = useState("");
  const [sent, setSent] = useState(false);
  const [code, setCode] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const action = useAction();

  // The API answers the same for an unknown email, so the text must not say that the account exists.
  async function send(e) {
    e?.preventDefault();
    if (await action.run(() => authApi.forgotPassword({ email }), "If this email has an account, a 6-digit code is on its way.")) setSent(true);
  }
  async function reset(e) {
    e.preventDefault();
    if (await action.run(() => authApi.resetPassword({ email, code, newPassword }))) navigate("/login", { state: { notice: "Password changed. Sign in with the new one." } });
  }

  return <div className="auth-page">
    <section className="auth-visual">
      <div className="auth-visual-top"><Brand light/></div>
      <div className="auth-message"><h1>Back in<br/><em>a minute.</em></h1><p>We send a code to your email, and you choose a new password.</p></div>
      <div className="auth-visual-foot"><span>Feed Forward · Give food a second chance</span></div>
    </section>
    <section className="auth-form-side"><div className="auth-form-wrap">
      <div className="mobile-brand"><Brand/></div>
      <span className="eyebrow">RESET PASSWORD</span>
      <h2>{sent ? "Check your inbox." : "Forgot your password?"}</h2>
      <p className="muted">{sent ? `Enter the code sent to ${email}.` : "Enter the email of your account."}</p>
      <form className="form-stack" onSubmit={sent ? reset : send}>
        {sent ? <>
          <label>Code<input value={code} onChange={e => setCode(e.target.value.trim())} required inputMode="numeric" autoComplete="one-time-code" pattern="[0-9]{6}" title="6 digits" maxLength={6}/></label>
          <label>New password<input type="password" autoComplete="new-password" value={newPassword} onChange={e => setNewPassword(e.target.value)} required minLength={8} maxLength={100} placeholder="At least 8 characters, with a letter and a number"/></label>
        </> : <label>Email address<input type="email" value={email} onChange={e => setEmail(e.target.value)} required placeholder="you@example.com"/></label>}
        <Feedback {...action}/>
        <button className="button button-primary button-full" disabled={action.busy}>{action.busy ? "Please wait..." : sent ? "Change password" : "Send code"} <ArrowRight size={17}/></button>
        {sent && <button type="button" className="button button-outline button-full" disabled={action.busy} onClick={() => send()}>Send a new code</button>}
      </form>
      <p className="auth-switch"><Link to="/login">Back to sign in</Link></p>
    </div></section>
  </div>;
}
