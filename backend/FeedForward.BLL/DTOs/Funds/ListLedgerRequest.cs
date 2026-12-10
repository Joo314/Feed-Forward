using FeedForward.BLL.DTOs.Common;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Funds;

public class ListLedgerRequest : PageRequest
{
    public LedgerAccount? Account { get; set; }
}
