using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Payouts;

// POST /admin/payouts/settle: the admin sent the payee's due money by InstaPay / wallet; TransferRef = that transfer's id.
public class SettlePayeeRequest
{
    public PayeeType? PayeeType { get; set; }
    public int? PayeeId { get; set; }
    public string? TransferRef { get; set; }
}
