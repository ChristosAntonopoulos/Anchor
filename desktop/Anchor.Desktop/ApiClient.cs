using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Anchor.Desktop;

internal sealed class ApiClient
{
    private readonly AppConfig _config;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(12) };
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public ApiClient(AppConfig config) => _config = config;

    public bool LastOnline { get; private set; } = true;

    public async Task<JsonElement?> GetAsync(string path, CancellationToken ct = default)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Get, path);
            using var res = await _http.SendAsync(req, ct);
            LastOnline = res.IsSuccessStatusCode || (int)res.StatusCode is >= 400 and < 500;
            if (!res.IsSuccessStatusCode) return null;
            await using var stream = await res.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            return ExtractData(doc.RootElement);
        }
        catch (Exception ex)
        {
            LastOnline = false;
            AppLog.Error($"GET {path} failed", ex);
            return null;
        }
    }

    public async Task<JsonElement?> PostAsync(string path, object body, CancellationToken ct = default)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, path);
            req.Content = new StringContent(JsonSerializer.Serialize(body, JsonOpts), Encoding.UTF8, "application/json");
            using var res = await _http.SendAsync(req, ct);
            LastOnline = res.IsSuccessStatusCode || (int)res.StatusCode is >= 400 and < 500;
            if (!res.IsSuccessStatusCode) return null;
            await using var stream = await res.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            return ExtractData(doc.RootElement);
        }
        catch (Exception ex)
        {
            LastOnline = false;
            AppLog.Error($"POST {path} failed", ex);
            return null;
        }
    }

    /// <summary>Prefer envelope.data when present and non-null; never return Null/Undefined JsonElement.</summary>
    private static JsonElement? ExtractData(JsonElement root)
    {
        try
        {
            if (JsonUtil.IsObject(root) && JsonUtil.TryProp(root, "data", out var data))
            {
                if (data.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
                    return null;
                return data.Clone();
            }

            if (root.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
                return null;
            return root.Clone();
        }
        catch (Exception ex)
        {
            AppLog.Error("ExtractData failed", ex);
            return null;
        }
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path)
    {
        var baseUrl = _config.ApiBaseUrl.TrimEnd('/');
        var url = $"{baseUrl}/{path.TrimStart('/')}";
        var req = new HttpRequestMessage(method, url);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        req.Headers.TryAddWithoutValidation("X-Platform", "windows");
        if (!string.IsNullOrWhiteSpace(_config.DeviceKey))
            req.Headers.TryAddWithoutValidation("X-Device-Key", _config.DeviceKey);
        if (!string.IsNullOrWhiteSpace(_config.AnchorApiKey))
            req.Headers.TryAddWithoutValidation("X-Anchor-Key", _config.AnchorApiKey);
        return req;
    }
}
