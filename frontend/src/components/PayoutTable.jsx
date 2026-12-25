import Pager from "./Pager";
import StatusBadge from "./StatusBadge";
import { money, time } from "../utils/format";

export const PAYOUTS_PER_PAGE = 20;

// The money the platform sent or owes to a restaurant or a delivery partner.
export default function PayoutTable({ payouts, page, onPage, withPoints }) {
  return <>
    <div className="table-wrap"><table>
      <thead><tr><th>Order</th><th>Date</th>{withPoints && <th>Points</th>}<th>Amount</th><th>Status</th></tr></thead>
      <tbody>{payouts.items.map(p => <tr key={p.id}><td><b>#{p.orderId}</b></td><td>{time(p.createdAt)}</td>{withPoints && <td>{p.points ?? "—"}</td>}<td>{money(p.amount)}</td><td><StatusBadge>{p.status}</StatusBadge></td></tr>)}
        {!payouts.items.length && <tr><td colSpan={withPoints ? 5 : 4}>No payouts yet.</td></tr>}</tbody>
    </table></div>
    <Pager page={page} pages={Math.ceil(payouts.totalCount / PAYOUTS_PER_PAGE)} onChange={onPage}/>
  </>;
}
