using System.Globalization;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace FeedForward.DAL.External.Payments;

// Paymob Egypt: Intention API + Unified Checkout, transaction webhook with HMAC-SHA512, refund API.
// Auth header for all calls: "Token <SecretKey>". Amounts in piastres (amount x 100).
public class PaymobGateway : IPaymentGateway
{
    // Paymob's HMAC fields for the "transaction processed" callback, in this exact order (Paymob docs).
    private static readonly string[] HmacFields =
    {
        "amount_cents", "created_at", "currency", "error_occured", "has_parent_transaction", "id", "integration_id",
        "is_3d_secure", "is_auth", "is_capture", "is_refunded", "is_standalone_payment", "is_voided", "order.id", "owner",
        "pending", "source_data.pan", "source_data.sub_type", "source_data.type", "success"
    };

    private readonly HttpClient _httpClient;
    private readonly PaymobSettings _settings;
    private readonly ILogger<PaymobGateway> _logger;

    public PaymobGateway(HttpClient httpClient, PaymobSettings settings, ILogger<PaymobGateway> logger)
    {
        _httpClient = httpClient;
        _settings = settings;
        _logger = logger;
    }

    public bool IsConfigured => _settings.IsConfigured;

    public async Task<GatewayCheckout> CreateCheckoutAsync(GatewayCheckoutRequest request, CancellationToken cancellationToken = default)
    {
        var amountCents = ToCents(request.Amount);
        var (firstName, lastName) = SplitName(request.CustomerName);

        var body = new Dictionary<string, object?>
        {
            ["amount"] = amountCents,
            ["currency"] = "EGP",
            ["payment_methods"] = new[] { _settings.CardIntegrationId },
            ["items"] = new[] { new { name = request.ItemName, amount = amountCents, quantity = 1 } },
            ["billing_data"] = new Dictionary<string, string>
            {
                ["first_name"] = firstName,
                ["last_name"] = lastName,
                ["email"] = request.Email,
                ["phone_number"] = "+2" + request.Phone,
                ["street"] = "NA",
                ["building"] = "NA",
                ["floor"] = "NA",
                ["apartment"] = "NA",
                ["city"] = "Cairo",
                ["country"] = "EGY",
                ["state"] = "NA"
            },
            ["special_reference"] = request.Reference,
            ["expiration"] = request.ExpiresInSeconds
        };
        if (!string.IsNullOrWhiteSpace(_settings.NotificationUrl))
            body["notification_url"] = _settings.NotificationUrl;
        if (!string.IsNullOrWhiteSpace(_settings.RedirectionUrl))
            body["redirection_url"] = _settings.RedirectionUrl;

        using var message = new HttpRequestMessage(HttpMethod.Post, $"{_settings.BaseUrl.TrimEnd('/')}/v1/intention/")
        {
            Content = JsonContent.Create(body)
        };
        message.Headers.TryAddWithoutValidation("Authorization", $"Token {_settings.SecretKey}");

        using var response = await _httpClient.SendAsync(message, cancellationToken);
        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Paymob intention failed with {Status}: {Body}", (int)response.StatusCode, json);
            throw new InvalidOperationException($"Paymob intention failed with status {(int)response.StatusCode}.");
        }

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var clientSecret = root.GetProperty("client_secret").GetString()!;
        var gatewayOrderId = ReadAsString(root.GetProperty("intention_order_id"));

        var url = $"{_settings.BaseUrl.TrimEnd('/')}/unifiedcheckout/?publicKey={Uri.EscapeDataString(_settings.PublicKey)}&clientSecret={Uri.EscapeDataString(clientSecret)}";
        return new GatewayCheckout(gatewayOrderId, url);
    }

    public GatewayTransaction? ReadWebhook(string body, string? hmac)
    {
        if (string.IsNullOrWhiteSpace(hmac) || string.IsNullOrWhiteSpace(_settings.HmacSecret))
            return null;

        try
        {
            using var document = JsonDocument.Parse(body);
            if (!document.RootElement.TryGetProperty("obj", out var obj))
                return null;

            var signed = string.Concat(HmacFields.Select(field => ReadPath(obj, field)));
            var expected = Convert.ToHexString(HMACSHA512.HashData(Encoding.UTF8.GetBytes(_settings.HmacSecret), Encoding.UTF8.GetBytes(signed)))
                .ToLowerInvariant();
            if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(hmac.ToLowerInvariant())))
                return null;

            var order = obj.GetProperty("order");
            string? merchantReference = order.TryGetProperty("merchant_order_id", out var merchant) && merchant.ValueKind == JsonValueKind.String
                ? merchant.GetString()
                : null;

            return new GatewayTransaction(
                TransactionId: ReadAsString(obj.GetProperty("id")),
                GatewayOrderId: ReadAsString(order.GetProperty("id")),
                MerchantReference: merchantReference,
                AmountCents: obj.GetProperty("amount_cents").GetInt64(),
                Success: ReadBool(obj, "success"),
                Pending: ReadBool(obj, "pending"),
                IsRefundOrVoid: ReadBool(obj, "is_refunded") || ReadBool(obj, "is_voided") || ReadBool(obj, "has_parent_transaction"));
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            _logger.LogWarning(ex, "Paymob webhook body could not be read.");
            return null;
        }
    }

    public async Task<GatewayRefundResult> RefundAsync(string transactionId, decimal amount, CancellationToken cancellationToken = default)
    {
        var body = new { transaction_id = long.Parse(transactionId, CultureInfo.InvariantCulture), amount_cents = ToCents(amount) };
        using var message = new HttpRequestMessage(HttpMethod.Post, $"{_settings.BaseUrl.TrimEnd('/')}/api/acceptance/void_refund/refund")
        {
            Content = JsonContent.Create(body)
        };
        message.Headers.TryAddWithoutValidation("Authorization", $"Token {_settings.SecretKey}");

        using var response = await _httpClient.SendAsync(message, cancellationToken);
        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            // A 4xx is Paymob's answer (refused); a 5xx says nothing about the refund, so it is retried like an outage.
            var refused = (int)response.StatusCode < 500;
            _logger.LogError("Paymob refund failed with {Status}: {Body}", (int)response.StatusCode, json);
            return new GatewayRefundResult(false, null, refused);
        }

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var succeeded = !root.TryGetProperty("success", out var success) || success.ValueKind != JsonValueKind.False;
        var refundRef = root.TryGetProperty("id", out var id) ? ReadAsString(id) : null;
        if (!succeeded)
            _logger.LogError("Paymob refund was not successful: {Body}", json);
        return new GatewayRefundResult(succeeded, refundRef, Refused: !succeeded);
    }

    private static long ToCents(decimal amount) => (long)decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero);

    private static (string First, string Last) SplitName(string name)
    {
        var parts = name.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => ("NA", "NA"),
            1 => (parts[0], "NA"),
            _ => (parts[0], parts[1])
        };
    }

    // Value of a field as Paymob signs it: strings as is, booleans lower-case, numbers as written, null = "".
    private static string ReadPath(JsonElement element, string path)
    {
        foreach (var part in path.Split('.'))
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(part, out element))
                return string.Empty;
        }

        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString() ?? string.Empty,
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Number => element.GetRawText(),
            _ => string.Empty
        };
    }

    private static string ReadAsString(JsonElement element) =>
        element.ValueKind == JsonValueKind.String ? element.GetString()! : element.GetRawText();

    private static bool ReadBool(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
}
