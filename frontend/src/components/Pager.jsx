import { ChevronLeft, ChevronRight } from "lucide-react";

export default function Pager({ page, pages, disabled, onChange }) {
  if (pages <= 1) return null;
  return <div className="form-actions admin-pager">
    <button className="button button-outline button-small" disabled={page <= 1 || disabled} onClick={() => onChange(page - 1)}><ChevronLeft size={14}/> Previous</button>
    <span className="type-pill">Page {page} of {pages}</span>
    <button className="button button-outline button-small" disabled={page >= pages || disabled} onClick={() => onChange(page + 1)}>Next <ChevronRight size={14}/></button>
  </div>;
}
