export default function TrackChoice({ icon: Icon, title, text, ...input }) {
  return <label className={`choice-card ${input.checked ? "selected" : ""}`}><input type="radio" name="track" {...input}/><Icon size={18}/><span><b>{title}</b><small>{text}</small></span></label>;
}
