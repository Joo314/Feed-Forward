import { Link } from "react-router-dom";
export default function NotFound(){return <div className="success-screen"><span className="eyebrow">404 · PAGE NOT FOUND</span><h1>Looks like this page took a different route.</h1><p className="muted">Let's get you back to your workspace.</p><Link className="button button-primary" to="/">Go to dashboard</Link></div>}
