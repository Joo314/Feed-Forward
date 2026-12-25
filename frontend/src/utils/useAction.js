import { useState } from "react";

// One save / send button: busy while it runs, then either the API's error or a success message.
export function useAction() {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [done, setDone] = useState("");
  async function run(action, message = "") {
    setBusy(true); setError(""); setDone("");
    try { await action(); setDone(message); return true; }
    catch (e) { setError(e.message); return false; }
    finally { setBusy(false); }
  }
  return { busy, error, done, run };
}
