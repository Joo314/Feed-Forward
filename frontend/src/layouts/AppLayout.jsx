import { NavLink, Outlet, useLocation, useNavigate } from "react-router-dom";
import { Bell, ChevronDown, CircleHelp, LayoutDashboard, Utensils, Wallet, Truck, Camera, Users, MessageCircle, Sparkles, PlusCircle, LogOut, Menu, X, HeartHandshake, Search, ClipboardList, Settings, MapPin, UserRound, Flag, UserX, Send } from "lucide-react";
import { useState } from "react";
import { useAuth } from "../context/AuthContext";
import { useUnread } from "../utils/useUnread";
import Brand from "../components/Brand";

const navByRole = {
  donor: [{ label: "Overview", to: "/donor", icon: LayoutDashboard }, { label: "Smart donate", to: "/donor/smart-donate", icon: Sparkles }, { label: "Support a restaurant", to: "/donor/restaurants", icon: HeartHandshake }, { label: "Order tracking", to: "/donor/tracking", icon: Truck }, { label: "Ask Feedie", to: "/donor/chat", icon: MessageCircle }],
  restaurant: [{ label: "Dashboard", to: "/restaurant", icon: LayoutDashboard }, { label: "Add a meal", to: "/restaurant/add-meal", icon: PlusCircle }, { label: "My meals", to: "/restaurant/meals", icon: Utensils }, { label: "Send meals", to: "/restaurant/send-meals", icon: Send }, { label: "Financial ledger", to: "/restaurant/ledger", icon: Wallet }],
  delivery: [{ label: "Available orders", to: "/delivery", icon: ClipboardList }, { label: "Handover proof", to: "/delivery/handover", icon: Camera }, { label: "My earnings", to: "/delivery/earnings", icon: Wallet }],
  admin: [{ label: "Accounts", to: "/admin", icon: Users }, { label: "Orders", to: "/admin/orders", icon: ClipboardList }, { label: "Handover photos", to: "/admin/proofs", icon: Camera }, { label: "Reports", to: "/admin/reports", icon: Flag }, { label: "Marked partners", to: "/admin/marked-partners", icon: UserX }, { label: "Payouts", to: "/admin/payouts", icon: Wallet }, { label: "Areas", to: "/admin/areas", icon: MapPin }, { label: "Settings", to: "/admin/settings", icon: Settings }]
};
const roleLabels = { donor: "Donor account", restaurant: "Restaurant portal", delivery: "Delivery partner", admin: "Administrator" };

export default function AppLayout() {
  const { user, logout } = useAuth();
  const [mobileOpen, setMobileOpen] = useState(false);
  const location = useLocation();
  const notifications = useUnread();
  const navigate = useNavigate();
  const nav = [...(navByRole[user?.role] || navByRole.donor), { label: "My account", to: "/account", icon: UserRound }];
  const pageTitle = location.pathname.split("/").filter(Boolean).pop()?.replaceAll("-", " ") || "Overview";

  return <div className="app-shell">
    <aside className={`sidebar ${mobileOpen ? "sidebar-open" : ""}`}>
      <div className="sidebar-brand"><Brand /></div>
      <div className="workspace-label">WORKSPACE</div>
      <div className="role-switch"><span className="role-avatar">{user?.name?.[0] || "F"}</span><span><b>{user?.name}</b><small>{roleLabels[user?.role]}</small></span><ChevronDown size={16}/></div>
      <nav className="side-nav">
        <span className="nav-caption">MENU</span>
        {nav.map(item => <NavLink key={item.label} to={item.to} end={item.to === "/donor" || item.to === "/restaurant" || item.to === "/delivery" || item.to === "/admin"} onClick={() => setMobileOpen(false)} className={({isActive}) => `nav-link ${isActive ? "active" : ""}`}><item.icon size={18}/><span>{item.label}</span></NavLink>)}
      </nav>
      <div className="sidebar-bottom">
        <div className="impact-mini"><div className="impact-icon"><HeartHandshake size={19}/></div><b>Small acts, big impact.</b><p>Your support helps good food reach more people.</p><div className="impact-progress"><i/></div><small>Keep the good going</small></div>
        <button className="nav-link logout-link" onClick={() => { logout(); navigate("/login"); }}><LogOut size={18}/>Sign out</button>
      </div>
    </aside>
    {mobileOpen && <button className="mobile-scrim" onClick={() => setMobileOpen(false)} aria-label="Close menu"/>}
    <main className="main-area">
      <header className="topbar">
        <button className="mobile-menu" onClick={() => setMobileOpen(!mobileOpen)}>{mobileOpen ? <X/> : <Menu/>}</button>
        <div className="breadcrumb">Workspace <span>/</span> <b>{pageTitle}</b></div>
        <div className="topbar-actions">{user?.role === "donor" && <button className="icon-button" aria-label="Search meals" onClick={() => navigate("/donor", { state: { search: Date.now() } })}><Search size={18}/></button>}<button className="icon-button notification" aria-label={notifications.unread ? `Notifications, ${notifications.unread} unread` : "Notifications"} onClick={() => navigate("/notifications")}><Bell size={18}/>{notifications.unread > 0 && <i/>}</button><div className="top-user"><span className="top-avatar">{user?.name?.[0] || "F"}</span><span><b>{user?.name}</b><small>{roleLabels[user?.role]}</small></span></div></div>
      </header>
      <div className="page-content"><Outlet context={notifications}/></div>
      <footer className="footer"><span>© 2026 Feed Forward</span><span><CircleHelp size={14}/> Need help? <b>Contact support</b></span></footer>
    </main>
  </div>;
}
