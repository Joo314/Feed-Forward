using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace FeedForward.DAL.External.Ai;

// One call to the AI service: sends the key, and turns a timeout, an error status or an unreadable answer into null
// (logged). The caller then uses the BR-19 fallback; an AI problem never fails the user's request.
public abstract class AiClientBase
{
    // The contract is camelCase; the AI refuses unknown fields and optional ones are left out.
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _httpClient;
    private readonly AiSettings _settings;
    private readonly ILogger _logger;

    protected AiClientBase(HttpClient httpClient, AiSettings settings, ILogger logger)
    {
        _httpClient = httpClient;
        _settings = settings;
        _logger = logger;
    }

    protected async Task<T?> SendAsync<T>(HttpMethod method, string path, HttpContent? content, CancellationToken cancellationToken) where T : class
    {
        if (!_settings.IsConfigured)
            return null;

        try
        {
            using var message = new HttpRequestMessage(method, $"{_settings.BaseUrl.TrimEnd('/')}/{path}") { Content = content };
            message.Headers.Add("X-API-Key", _settings.ApiKey);
            using var response = await _httpClient.SendAsync(message, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (response.IsSuccessStatusCode)
                return JsonSerializer.Deserialize<T>(body, Json);

            _logger.LogWarning("AI {Path} answered {Status}: {Body}", path, (int)response.StatusCode, body.Length > 500 ? body[..500] : body);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or UriFormatException
                                   || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            _logger.LogWarning(ex, "AI {Path} did not give a usable answer.", path);
        }

        return null;
    }

    // Sent with a Content-Length: the AI answers 411 to a chunked body.
    protected static HttpContent JsonBody<T>(T value) =>
        new StringContent(JsonSerializer.Serialize(value, Json), System.Text.Encoding.UTF8, "application/json");

    protected T? Rejected<T>(string path, string reason) where T : class
    {
        _logger.LogWarning("AI {Path} answer refused: {Reason}", path, reason);
        return null;
    }
}
