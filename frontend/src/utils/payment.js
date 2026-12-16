import { ordersApi } from "../services/api";

const KEY = "ff_paying_order";

// Opens the Paymob page of an existing order, so a retry never creates a second order.
export async function payOrder(orderId) {
  const payment = await ordersApi.payment(orderId);
  sessionStorage.setItem(KEY, String(orderId));
  window.location.assign(payment.paymentUrl);
}

// Paymob sends back our reference "pay-<orderId>-<guid>". It only says which order to look up: the API decides if it is paid.
export function returnedOrderId(search) {
  const reference = new URLSearchParams(search).get("merchant_order_id") || "";
  return Number(reference.match(/^pay-(\d+)-/)?.[1] || sessionStorage.getItem(KEY)) || null;
}
