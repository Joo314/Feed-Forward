import { useState } from "react";
import { useAuth } from "../context/AuthContext";
import { Bot, Send, Sparkles, UserRound } from "lucide-react";

export default function Chatbot() {
  const { user } = useAuth();
  const [messages,setMessages]=useState([{from:"bot",text:`Ahlan ${user?.name || ""}! 👋 I'm Feedie. This page is a preview: I'm not connected to the assistant service yet.`}]);
  const [value,setValue]=useState("");
  function send(e){e.preventDefault();if(!value.trim())return;const q=value.trim();setMessages(m=>[...m,{from:"user",text:q},{from:"bot",text:"Thanks for asking! In this frontend demo, I can show the chat experience. Once the API and AI service are connected, I'll understand your request and check it against the platform's available options."}]);setValue("");}
  return <div className="page-stack chat-page"><div className="page-intro"><span className="eyebrow">YOUR FEED FORWARD ASSISTANT</span><h1>Meet Feedie.</h1><p className="muted">A little help, whenever you need it. English, Arabic or Franco — your choice.</p></div><section className="chat-window"><div className="chat-header"><div className="bot-avatar"><Bot size={22}/></div><div><b>Feedie assistant</b><small><i/> Here to help</small></div><span className="chat-ai"><Sparkles size={14}/> AI assistant</span></div><div className="chat-messages">{messages.map((m,i)=><div key={i} className={`chat-message ${m.from}`}><span className="message-avatar">{m.from==="bot"?<Bot size={16}/>:<UserRound size={16}/>}</span><p>{m.text}</p></div>)}</div><div className="suggestion-chips">{["Find meals near Maadi","Track my donation","How does smart donate work?"].map(s=><button key={s} onClick={()=>setValue(s)}>{s}</button>)}</div><form className="chat-input" onSubmit={send}><input value={value} onChange={e=>setValue(e.target.value)} placeholder="Ask Feedie anything..."/><button className="button button-primary" aria-label="Send"><Send size={17}/></button></form><p className="chat-disclaimer">Feedie suggests actions; the platform verifies them before anything happens.</p></section></div>;
}
