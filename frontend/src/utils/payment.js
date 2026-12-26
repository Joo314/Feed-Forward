import { donationsApi, ordersApi } from "../services/api";

const KEY = "ff_paying_order";
const DONATION = "restaurant-donation";
const SPLIT = "split-";

// Opens the Paymob page of an existing order, so a retry never creates a second order.
export async function payOrder(orderId) {
  const payment = await ordersApi.payment(orderId);
  sessionStorage.setItem(KEY, String(orderId));
  window.location.assign(payment.paymentUrl);
}

// One payment for every order of a split donation (FR-30).
export async function paySplitDonation(donationId) {
  const payment = await donationsApi.payment(donationId);
  sessionStorage.setItem(KEY, `${SPLIT}${donationId}`);
  window.location.assign(payment.paymentUrl);
}

// The Paymob page of a money donation to a restaurant (FR-32). It has no order to look up when the donor comes back.
export function openDonationPayment(donation) {
  sessionStorage.setItem(KEY, DONATION);
  window.location.assign(donation.paymentUrl);
}

export function returnedFromDonation(search) {
  const reference = new URLSearchParams(search).get("merchant_order_id");
  return reference ? reference.startsWith("pay-rd-") : sessionStorage.getItem(KEY) === DONATION;
}

// The split donation the donor just paid: our reference is then "pay-dn-<donationId>-<guid>".
export function returnedSplitId(search) {
  const reference = new URLSearchParams(search).get("merchant_order_id");
  const saved = sessionStorage.getItem(KEY) || "";
  return Number(reference ? reference.match(/^pay-dn-(\d+)-/)?.[1] : saved.startsWith(SPLIT) && saved.slice(SPLIT.length)) || null;
}

// Paymob sends back our reference "pay-<orderId>-<guid>". It only says which order to look up: the API decides if it is paid.
export function returnedOrderId(search) {
  const reference = new URLSearchParams(search).get("merchant_order_id") || "";
  return Number(reference.match(/^pay-(\d+)-/)?.[1] || sessionStorage.getItem(KEY)) || null;
}
