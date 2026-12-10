using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FeedForward.DAL.Enums;
using Microsoft.Extensions.Logging;

namespace FeedForward.DAL.External.Payouts;

// Paymob Payouts API (developers.paymob.com, payouts-apis):
// POST api/secure/o/token/ (form, grant_type=password, token 60 min) · POST api/secure/disburse/ (JSON, Bearer)
// · GET api/secure/transaction/inquire/by-reference/ (JSON body references_list).
// Status "success" / "successful" = sent, "pending" = still processing, anything else = failed.
public class PaymobPayoutGateway : IPayoutGateway
{
    private static readonly SemaphoreSlim TokenLock = new(1, 1);
    private static string? _token;
    private static DateTimeOffset _tokenExpiresAt;

    private readonly HttpClient _httpClient;
    private readonly PaymobPayoutSettings _settings;
    private readonly ILogger<PaymobPayoutGateway> _logger;

    public PaymobPayoutGateway(HttpClient httpClient, PaymobPayoutSettings settings, ILogger<PaymobPayoutGateway> logger)
    {
        _httpClient = httpClient;
        _settings = settings;
        _logger = logger;
    }

    public bool IsConfigured => _settings.IsConfigured;

    public async Task<PayoutTransferResult> SendAsync(PayoutTransferRequest request, CancellationToken cancellationToken = default)
    {
        var body = new Dictionary<string, object>
        {
            ["amount"] = request.Amount.ToString("0.00", CultureInfo.InvariantCulture),
            ["issuer"] = ToIssuer(request.Issuer),
            ["msisdn"] = request.WalletNumber,
            ["client_reference_id"] = request.Reference,
            ["customer_bears_fees"] = false
        };
        if (request.Issuer == WalletIssuer.BankWallet)
            body["full_name"] = request.FullName;

        using var message = new HttpRequestMessage(HttpMethod.Post, Url("api/secure/disburse/")) { Content = JsonContent.Create(body) };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetTokenAsync(cancellationToken));

        using var response = await _httpClient.SendAsync(message, cancellationToken);
        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Paymob payout {Reference} failed with {Status}: {Body}", request.Reference, (int)response.StatusCode, json);
            if ((int)response.StatusCode >= 500)
                return new PayoutTransferResult(PayoutTransferState.Pending, null, $"HTTP_{(int)response.StatusCode}");
            return new PayoutTransferResult(PayoutTransferState.Failed, null, $"HTTP_{(int)response.StatusCode}");
        }

        using var doc = JsonDocument.Parse(json);
        return Read(doc.RootElement);
    }

    public async Task<PayoutTransferResult?> InquireAsync(string reference, CancellationToken cancellationToken = default)
    {
        var body = new { references_list = new[] { reference }, bank_transactions = false };
        using var message = new HttpRequestMessage(HttpMethod.Get, Url("api/secure/transaction/inquire/by-reference/"))
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetTokenAsync(cancellationToken));

        using var response = await _httpClient.SendAsync(message, cancellationToken);
        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Paymob payout inquiry {Reference} failed with {Status}: {Body}", reference, (int)response.StatusCode, json);
            return new PayoutTransferResult(PayoutTransferState.Pending, null, $"HTTP_{(int)response.StatusCode}");
        }

        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array || results.GetArrayLength() == 0)
            return null;
        return Read(results[0]);
    }

    private static PayoutTransferResult Read(JsonElement root)
    {
        var status = Text(root, "disbursement_status")?.ToLowerInvariant();
        var transactionId = Text(root, "transaction_id");
        return status switch
        {
            "success" or "successful" => new PayoutTransferResult(PayoutTransferState.Sent, transactionId, null),
            "pending" => new PayoutTransferResult(PayoutTransferState.Pending, transactionId, null),
            _ => new PayoutTransferResult(PayoutTransferState.Failed, transactionId, Short($"{status ?? "unknown"}:{Text(root, "status_code")}"))
        };
    }

    private async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        await TokenLock.WaitAsync(cancellationToken);
        try
        {
            if (_token != null && DateTimeOffset.UtcNow < _tokenExpiresAt)
                return _token;

            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["client_id"] = _settings.ClientId,
                ["client_secret"] = _settings.ClientSecret,
                ["username"] = _settings.Username,
                ["password"] = _settings.Password
            });
            using var response = await _httpClient.PostAsync(Url("api/secure/o/token/"), content, cancellationToken);
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Paymob payouts token failed with {Status}", (int)response.StatusCode);
                throw new InvalidOperationException($"Paymob payouts token failed with status {(int)response.StatusCode}.");
            }

            using var doc = JsonDocument.Parse(json);
            _token = doc.RootElement.GetProperty("access_token").GetString();
            var seconds = doc.RootElement.TryGetProperty("expires_in", out var e) && e.TryGetInt32(out var s) ? s : 3600;
            _tokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, seconds - 120));
            return _token!;
        }
        finally
        {
            TokenLock.Release();
        }
    }

    private string Url(string path) => $"{_settings.BaseUrl.TrimEnd('/')}/{path}";

    private static string ToIssuer(WalletIssuer issuer) => issuer switch
    {
        WalletIssuer.Vodafone => "vodafone",
        WalletIssuer.Etisalat => "etisalat",
        WalletIssuer.Orange => "orange",
        _ => "bank_wallet"
    };

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value)
            ? value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString()
            : null;

    private static string Short(string text) => text.Length <= 200 ? text : text[..200];
}
