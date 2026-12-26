import { Navigate, Route, Routes, useLocation } from "react-router-dom";
import { useAuth } from "./context/AuthContext";
import AppLayout from "./layouts/AppLayout";
import Login from "./pages/Login";
import Register from "./pages/Register";
import DonorHome from "./pages/DonorHome";
import SmartDonate from "./pages/SmartDonate";
import Checkout from "./pages/Checkout";
import OfferCheckout from "./pages/OfferCheckout";
import Tracking from "./pages/Tracking";
import Chatbot from "./pages/Chatbot";
import RestaurantDashboard from "./pages/RestaurantDashboard";
import AddMeal from "./pages/AddMeal";
import Ledger from "./pages/Ledger";
import DeliveryOrders from "./pages/DeliveryOrders";
import Handover from "./pages/Handover";
import Earnings from "./pages/Earnings";
import AdminDashboard from "./pages/AdminDashboard";
import AdminProofs from "./pages/AdminProofs";
import AdminPayouts from "./pages/AdminPayouts";
import AdminOrders from "./pages/AdminOrders";
import AdminSettings from "./pages/AdminSettings";
import AdminAreas from "./pages/AdminAreas";
import PaymentResult from "./pages/PaymentResult";
import Account from "./pages/Account";
import ForgotPassword from "./pages/ForgotPassword";
import AdminReports from "./pages/AdminReports";
import AdminFlagged from "./pages/AdminFlagged";
import MyMeals from "./pages/MyMeals";
import SendMeals from "./pages/SendMeals";
import SupportRestaurant from "./pages/SupportRestaurant";
import Notifications from "./pages/Notifications";
import Terms from "./pages/Terms";
import NotFound from "./pages/NotFound";

const AREAS = ["donor", "restaurant", "delivery", "admin"];

function ProtectedRoute({ children }) {
  const { user } = useAuth();
  const area = useLocation().pathname.split("/")[1];
  if (!user) return <Navigate to="/login" replace />;
  if (AREAS.includes(area) && area !== user.role) return <Navigate to="/" replace />;
  return children;
}

export default function App() {
  const { user, authReady } = useAuth();
  const { key } = useLocation(); // Opening the meal form again starts it clean.
  if (!authReady) return <div className="loading-screen">Loading your Feed Forward workspace...</div>;
  return (
    <Routes>
      <Route path="/login" element={user ? <Navigate to="/" /> : <Login />} />
      <Route path="/register" element={user ? <Navigate to="/" /> : <Register />} />
      <Route path="/terms" element={<Terms />} />
      <Route path="/forgot-password" element={user ? <Navigate to="/" /> : <ForgotPassword />} />
      <Route path="/" element={<ProtectedRoute><AppLayout /></ProtectedRoute>}>
        <Route index element={<RoleHome />} />
        <Route path="donor" element={<DonorHome />} />
        <Route path="donor/smart-donate" element={<SmartDonate />} />
        <Route path="donor/checkout" element={<Checkout />} />
        <Route path="donor/offer-checkout" element={<OfferCheckout />} />
        <Route path="donor/restaurants" element={<SupportRestaurant />} />
        <Route path="donor/tracking" element={<Tracking />} />
        <Route path="donor/chat" element={<Chatbot />} />
        <Route path="restaurant" element={<RestaurantDashboard />} />
        <Route path="restaurant/add-meal" element={<AddMeal key={key} />} />
        <Route path="restaurant/meals" element={<MyMeals />} />
        <Route path="restaurant/edit-meal" element={<AddMeal key={key} />} />
        <Route path="restaurant/send-meals" element={<SendMeals />} />
        <Route path="restaurant/ledger" element={<Ledger />} />
        <Route path="delivery" element={<DeliveryOrders />} />
        <Route path="delivery/handover" element={<Handover />} />
        <Route path="delivery/earnings" element={<Earnings />} />
        <Route path="admin" element={<AdminDashboard />} />
        <Route path="admin/orders" element={<AdminOrders />} />
        <Route path="admin/areas" element={<AdminAreas />} />
        <Route path="admin/settings" element={<AdminSettings />} />
        <Route path="admin/proofs" element={<AdminProofs />} />
        <Route path="admin/reports" element={<AdminReports />} />
        <Route path="admin/marked-partners" element={<AdminFlagged />} />
        <Route path="admin/payouts" element={<AdminPayouts />} />
        <Route path="account" element={<Account />} />
        <Route path="notifications" element={<Notifications />} />
        <Route path="payment/result" element={<PaymentResult />} />
        <Route path="*" element={<NotFound />} />
      </Route>
    </Routes>
  );
}

function RoleHome() {
  const { user } = useAuth();
  const paths = { donor: "/donor", restaurant: "/restaurant", delivery: "/delivery", admin: "/admin" };
  return <Navigate to={paths[user?.role] || "/donor"} replace />;
}
