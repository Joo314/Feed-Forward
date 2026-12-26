using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using FeedForward.DAL.Enums;
using Microsoft.Extensions.Logging;

namespace FeedForward.DAL.External.Ai;

// POST /proof/verify (multipart: photo, priorHashes). FR-27.1.
public class AiProofClient : AiClientBase, IAiProofClient
{
    private const string Path = "proof/verify";

    public AiProofClient(HttpClient httpClient, AiSettings settings, ILogger<AiProofClient> logger) : base(httpClient, settings, logger) { }

    public async Task<AiProofResult?> VerifyAsync(byte[] photo, IReadOnlyCollection<string> priorHashes, CancellationToken cancellationToken = default)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(photo);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "photo", "photo");   // the provider's own file name stays here
        if (priorHashes.Count > 0)
            form.Add(new StringContent(string.Join(',', priorHashes)), "priorHashes");

        var answer = await SendAsync<Answer>(HttpMethod.Post, Path, form, cancellationToken);
        if (answer == null)
            return null;

        ProofCheckStatus? status = answer.Decision switch
        {
            "accept" => ProofCheckStatus.Accept,
            "retake" => ProofCheckStatus.Retake,
            "review" => ProofCheckStatus.Review,
            _ => null
        };
        if (status == null)
            return Rejected<AiProofResult>(Path, "unknown decision");
        if (answer.Reasons == null || answer.Reasons.Any(r => !AiProofReasons.All.Contains(r)))
            return Rejected<AiProofResult>(Path, "unknown reason");
        // An accepted photo pays the provider, so an answer that contradicts itself is not trusted.
        if ((status == ProofCheckStatus.Accept) != (answer.Reasons.Count == 0))
            return Rejected<AiProofResult>(Path, "decision and reasons do not agree");
        if (answer.PerceptualHash == null || !Regex.IsMatch(answer.PerceptualHash, "^[0-9a-f]{16}$"))
            return Rejected<AiProofResult>(Path, "bad perceptual hash");
        if (!InRange(answer.FaceScore) || !InRange(answer.HandScore) || !InRange(answer.PackageScore ?? 0m) || answer.HandsCount < 0)
            return Rejected<AiProofResult>(Path, "score out of range");
        if (string.IsNullOrWhiteSpace(answer.ModelVersion) || answer.ModelVersion.Length > 20)
            return Rejected<AiProofResult>(Path, "bad model version");

        return new AiProofResult(status.Value, answer.Reasons, answer.FaceScore, answer.HandScore, answer.PackageScore ?? 0m,
            answer.HandsCount, answer.PerceptualHash, answer.ModelVersion);
    }

    private static bool InRange(decimal score) => score is >= 0m and <= 1m;

    private sealed record Answer(string? Decision, List<string>? Reasons, decimal FaceScore, decimal HandScore, decimal? PackageScore,
        int HandsCount, string? PerceptualHash, string? ModelVersion);
}
