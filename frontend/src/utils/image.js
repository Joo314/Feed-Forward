import { messageFor } from "./errors";

const MB = 1024 * 1024;
const MAX_SOURCE_BYTES = 40 * MB;
const MAX_SIDE = 2000;
const DIRECT_TYPES = ["image/jpeg", "image/png"];
const CONVERTIBLE_TYPES = [...DIRECT_TYPES, "image/webp"];

// For the file picker. Without HEIC in this list, iPhones hand over a JPEG copy.
export const IMAGE_ACCEPT = CONVERTIBLE_TYPES.join(",");

// Returns a JPG / PNG file the API accepts. WebP and files above maxBytes are re-encoded as JPEG in the browser.
// Throws an Error with a message for the user.
export async function prepareImage(file, maxBytes) {
  if (!file.size) throw new Error(messageFor("IMAGE_INVALID"));
  if (!CONVERTIBLE_TYPES.includes(file.type)) throw new Error(messageFor("FILE_TYPE_NOT_ALLOWED"));
  if (file.size > MAX_SOURCE_BYTES) throw new Error(messageFor("FILE_TOO_LARGE"));

  let bitmap;
  try { bitmap = await createImageBitmap(file); }
  catch { throw new Error(messageFor("IMAGE_INVALID")); }

  try {
    if (DIRECT_TYPES.includes(file.type) && file.size <= maxBytes) return file;

    const scale = Math.min(1, MAX_SIDE / Math.max(bitmap.width, bitmap.height));
    const canvas = document.createElement("canvas");
    canvas.width = Math.max(1, Math.round(bitmap.width * scale));
    canvas.height = Math.max(1, Math.round(bitmap.height * scale));
    const context = canvas.getContext("2d");
    context.fillStyle = "#fff";
    context.fillRect(0, 0, canvas.width, canvas.height);
    context.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
    const blob = await new Promise(resolve => canvas.toBlob(resolve, "image/jpeg", 0.85));
    if (!blob || blob.size > maxBytes) throw new Error(messageFor("FILE_TOO_LARGE"));
    return new File([blob], file.name.replace(/\.[^.]*$/, "") + ".jpg", { type: "image/jpeg" });
  } finally { bitmap.close(); }
}

export const MEAL_IMAGE_MAX_BYTES = 5 * MB;
export const PROOF_IMAGE_MAX_BYTES = 10 * MB;
