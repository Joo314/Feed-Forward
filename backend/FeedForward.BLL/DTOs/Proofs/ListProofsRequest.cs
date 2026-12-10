using FeedForward.BLL.DTOs.Common;
using FeedForward.DAL.Enums;

namespace FeedForward.BLL.DTOs.Proofs;

// GET /admin/proofs?status=NeedsReview&page=&pageSize=
public class ListProofsRequest : PageRequest
{
    public ProofStatus? Status { get; set; } = ProofStatus.NeedsReview;
}
