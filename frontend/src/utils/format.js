// "ReadyForPickup" → "Ready For Pickup"
export const words = value => String(value).replace(/([a-z])([A-Z])/g, "$1 $2");
export const money = value => `EGP ${Number(value).toFixed(2)}`;
export const time = value => value ? new Date(value).toLocaleString() : "—";
