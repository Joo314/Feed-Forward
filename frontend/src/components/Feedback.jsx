export default function Feedback({ error, done }) {
  return <>
    {error && <div className="form-error" dir="auto">{error}</div>}
    {done && <p className="inline-success" role="status">{done}</p>}
  </>;
}
