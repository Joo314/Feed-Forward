import { useEffect, useState } from "react";
import { useLocation, useNavigate } from "react-router-dom";
import { CheckCircle2, Clock, XCircle } from "lucide-react";
import { donationsApi, ordersApi } from "../services/api";
import { payOrder, paySplitDonation, returnedFromDonation, returnedOrderId, returnedSplitId } from "../utils/payment";

const POLL_MS = 3000;
const MAX_POLLS = 10;
// An order waits as PendingPayment, a split donation as Pending.
const UNPAID = ["PendingPayment", "Pending"];

// The return page of Paymob. The result comes from the order in our API (set by the webhook), never from the URL.
export default function PaymentResult() {
  const navigate = useNavigate();
  const { search } = useLocation();
  const [donation] = useState(() => returnedFromDonation(search));
  const [splitId] = useState(() => donation ? null : returnedSplitId(search));
  const [orderId] = useState(() => donation || splitId ? null : returnedOrderId(search));
  const [order, setOrder] = useState(null);
  const [waiting, setWaiting] = useState(Boolean(orderId || splitId));
  const [paying, setPaying] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!orderId && !splitId) return undefined;
    let alive = true; let timer;
    async function check(count) {
      try {
        const current = await (splitId ? donationsApi.get(splitId) : ordersApi.get(orderId));
        if (!alive) return;
        setOrder(current);
        if (UNPAID.includes(current.status) && count < MAX_POLLS) timer = setTimeout(() => check(count + 1), POLL_MS);
        else setWaiting(false);
      } catch (e) { if (alive) { setError(e.message); setWaiting(false); } }
    }
    check(1);
    return () => { alive = false; clearTimeout(timer); };
  }, [orderId, splitId]);

  async function retry() {
    setPaying(true); setError("");
    try { await (splitId ? paySplitDonation(splitId) : payOrder(orderId)); } catch (e) { setError(e.message); setPaying(false); }
  }

  const status = order?.status;
  const unpaid = UNPAID.includes(status);
  const closed = ["Cancelled", "Failed", "Refunded"].includes(status);
  const paid = Boolean(status) && !unpaid && !closed;
  const [Icon, title, text] = waiting
    ? [Clock, "Confirming your payment...", "This usually takes a few seconds. Please keep this page open."]
    : paid ? [CheckCircle2, "Payment received. Thank you!", splitId ? "Your donation is now with its restaurants. Each one has its own order in Order tracking." : `Order #${orderId} is now with the restaurant.`]
    : unpaid ? [Clock, "Payment not confirmed yet.", "If you already paid, check Order tracking in a minute before paying again."]
    : closed ? [XCircle, "This order is closed.", "It was not completed. Any amount taken for it is refunded."]
    : [XCircle, "We could not check this payment.", "Open Order tracking to see the status of your order."];

  if (donation) return <div className="success-screen">
    <div className="success-mark"><Clock size={42}/></div>
    <h1>Thank you for your support.</h1><p className="muted">When your payment is confirmed, a thank-you message appears in your notifications.</p>
    <div className="form-actions"><button className="button button-primary" onClick={() => navigate("/notifications")}>Open notifications</button></div>
  </div>;

  return <div className="success-screen">
    <div className="success-mark"><Icon size={42}/></div>
    <h1>{title}</h1><p className="muted">{text}</p>
    {error && <div className="form-error" dir="auto">{error}</div>}
    <div className="form-actions">
      <button className="button button-primary" onClick={() => navigate("/donor/tracking")}>Go to order tracking</button>
      {!waiting && unpaid && <button className="button button-outline" disabled={paying} onClick={retry}>{paying ? "Opening payment..." : "Try payment again"}</button>}
    </div>
  </div>;
}
