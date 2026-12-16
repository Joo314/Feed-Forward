import { HeartHandshake } from "lucide-react";
export default function Brand({ light = false, compact = false }) {
  return (
    <div className={`brand ${light ? "brand-light" : ""}`}>
      <span className="brand-mark"><HeartHandshake size={compact ? 20 : 24} strokeWidth={2.3} /></span>
      {!compact && <span className="brand-name">feed<span>forward</span></span>}
    </div>
  );
}
