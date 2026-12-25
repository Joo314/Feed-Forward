import { useCallback, useEffect, useState } from "react";
import { notificationsApi } from "../services/api";

const POLL_MS = 30000; // FR-20.1
const NEWEST = 50; // the API has no unread count, so it is counted among the newest 50 (its largest page)

// Unread notifications for the bell. A failed check keeps the last number and tries again at the next one.
export function useUnread() {
  const [unread, setUnread] = useState(0);
  const refreshUnread = useCallback(() =>
    notificationsApi.list({ Page: 1, PageSize: NEWEST })
      .then(r => setUnread(r.items.filter(n => !n.isRead).length))
      .catch(() => {}), []);
  useEffect(() => {
    const check = () => { if (!document.hidden) refreshUnread(); };
    refreshUnread();
    const timer = setInterval(check, POLL_MS);
    document.addEventListener("visibilitychange", check);
    return () => { clearInterval(timer); document.removeEventListener("visibilitychange", check); };
  }, [refreshUnread]);
  return { unread, refreshUnread };
}
