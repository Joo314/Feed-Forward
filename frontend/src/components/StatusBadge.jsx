import { words } from "../utils/format";

// Every status the API returns, by the colour that fits it. Anything else is grey.
const TONES = {
  success: ["Delivered", "Completed", "Approved", "Active", "Available", "Sent"],
  warning: ["Pending", "PendingPayment", "UnderReview", "OnHold", "Reassigned"],
  info: ["Paid", "ReadyForPickup", "Assigned", "PickedUp"],
  danger: ["Failed", "Rejected", "Suspended", "Expired"]
};

export default function StatusBadge({ children }) {
  const value = String(children).replaceAll(" ", "");
  const tone = Object.keys(TONES).find(key => TONES[key].includes(value)) || "neutral";
  return <span className={`status-badge ${tone}`}>{words(children)}</span>;
}
