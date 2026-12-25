import { useNavigate } from "react-router-dom";
import { Bot } from "lucide-react";
import { useAuth } from "../context/AuthContext";

const LINKS = [["Search for a meal", "/donor", { search: 1 }], ["Find meals by budget", "/donor/smart-donate"], ["Track my donation", "/donor/tracking"], ["Support a restaurant", "/donor/restaurants"]];

// The assistant service comes in cycle 4. Until then the page says so and points to the pages that do the work.
export default function Chatbot() {
  const { user } = useAuth();
  const navigate = useNavigate();
  return <div className="page-stack chat-page">
    <div className="page-intro"><span className="eyebrow">YOUR FEED FORWARD ASSISTANT</span><h1>Meet Feedie.</h1><p className="muted">Feedie will answer in English, Arabic or Franco. The assistant is not ready yet.</p></div>
    <section className="chat-window">
      <div className="chat-header"><div className="bot-avatar"><Bot size={22}/></div><div><b>Feedie assistant</b><small>Coming soon</small></div></div>
      <div className="chat-messages"><div className="chat-message bot"><span className="message-avatar"><Bot size={16}/></span><p>Ahlan <bdi>{user.name}</bdi>! 👋 I can't chat yet, but I can take you to the right page:</p></div></div>
      <div className="suggestion-chips">{LINKS.map(([label, to, state]) => <button key={to} onClick={() => navigate(to, { state })}>{label}</button>)}</div>
    </section>
  </div>;
}
