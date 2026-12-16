export default function StatCard({ icon: Icon, label, value, change, tone = "green" }) {
  return <div className="stat-card">
    <div className={`stat-icon ${tone}`}>{Icon && <Icon size={19} />}</div>
    <div className="stat-copy"><span>{label}</span><strong>{value}</strong>{change && <small>{change}</small>}</div>
  </div>;
}
