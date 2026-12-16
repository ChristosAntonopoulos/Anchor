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
            if (doc.RootElement.TryGetProperty("data", out var data))
                return data.Clone();
            return doc.RootElement.Clone();
        }
        catch
        {
            LastOnline = false;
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
            if (doc.RootElement.TryGetProperty("data", out var data))
                return data.Clone();
            return doc.RootElement.Clone();
        }
        catch
        {
            LastOnline = false;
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
