import { Link } from "react-router-dom";
import { ArrowLeft } from "lucide-react";
import Brand from "../components/Brand";
import MoneyTerms from "../components/MoneyTerms";

// Public page, opened from sign-up. The example uses the starting fee settings; the checkout always shows the real price.
export default function Terms() {
  return <main className="terms-page">
    <Brand/>
    <div className="page-intro"><span className="eyebrow">TERMS</span><h1>Donation terms</h1><p className="muted">How your money is split, and what happens if a delivery fails.</p></div>
    <section className="panel"><MoneyTerms/></section>
    <section className="panel">
      <h2>Example: a donation of EGP 500</h2>
      <p className="muted">Meals at EGP 50 each, going 3.3 km from the restaurant.</p>
      <div className="price-line"><span>9 meals</span><b>EGP 450.00</b></div>
      <div className="price-line"><span>Delivery</span><b>EGP 32.00</b></div>
      <div className="price-line"><span>Payment gateway</span><b>EGP 16.72</b></div>
      <div className="divider"/>
      <div className="price-line total"><span>You pay</span><b>EGP 498.72</b></div>
      <p className="tiny-muted">A tenth meal would go over EGP 500, so the remaining EGP 1.28 is not charged. Fees can change; the checkout shows the exact price.</p>
    </section>
    <section className="panel"><MoneyTerms lang="ar"/></section>
    <Link className="button button-outline terms-back" to="/register"><ArrowLeft size={15}/> Back to sign up</Link>
  </main>;
}
