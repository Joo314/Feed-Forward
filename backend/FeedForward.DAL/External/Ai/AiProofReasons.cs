namespace FeedForward.DAL.External.Ai;

// Reasons of the photo check, exactly as in ai_service/contract.
public static class AiProofReasons
{
    public const string Face = "FACE";
    public const string PossibleFace = "POSSIBLE_FACE";
    public const string LowQuality = "LOW_QUALITY";
    public const string Duplicate = "DUPLICATE";
    public const string NoHand = "NO_HAND";
    public const string NoPackage = "NO_PACKAGE";
    public const string NotOurs = "NOT_OURS";
    public const string NotHeld = "NOT_HELD";
    public const string DoubtfulBrand = "DOUBTFUL_BRAND";

    public static readonly IReadOnlySet<string> All = new HashSet<string>
    {
        Face, PossibleFace, LowQuality, Duplicate, NoHand, NoPackage, NotOurs, NotHeld, DoubtfulBrand
    };
}
