export default function StatusBadge({ children }) {
  const value = String(children).toLowerCase();
  const cls = value.includes("deliver") || value.includes("complete") ? "success" : value.includes("prepar") ? "warning" : value.includes("pickup") ? "info" : "neutral";
  return <span className={`status-badge ${cls}`}>{children}</span>;
}
