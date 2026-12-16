using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Payouts;

public class SettlementResponse
{
    public PayeeType PayeeType { get; set; }
    public int PayeeId { get; set; }
    public decimal Amount { get; set; }
    public int Points { get; set; }
    public int PayoutCount { get; set; }
    public string TransferRef { get; set; } = string.Empty;
    public DateTimeOffset SentAt { get; set; }
}
