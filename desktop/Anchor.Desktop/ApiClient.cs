using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Anchor.Desktop;

internal sealed class ApiClient
{
    private readonly AppConfig _config;
    // Hard rail: every network call ≤5s; never block the UI thread on hung APIs.
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(5) };
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public ApiClient(AppConfig config) => _config = config;

    public bool LastOnline { get; private set; } = true;

    public async Task<JsonElement?> GetAsync(string path, CancellationToken ct = default)
    {
        var (status, body, _) = await GetRawAsync(path, ifNoneMatch: null, ct).ConfigureAwait(false);
        return status is >= 200 and < 300 ? body : null;
    }

    public async Task<(int Status, JsonElement? Body, string? ETag)> GetRawAsync(
        string path,
        string? ifNoneMatch,
        CancellationToken ct = default)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Get, path);
            if (!string.IsNullOrWhiteSpace(ifNoneMatch))
                req.Headers.TryAddWithoutValidation("If-None-Match", ifNoneMatch);
            using var res = await _http.SendAsync(req, ct).ConfigureAwait(false);
            LastOnline = res.IsSuccessStatusCode
                || (int)res.StatusCode is >= 400 and < 500
                || (int)res.StatusCode == 304;
            var etag = res.Headers.ETag?.Tag;
            if ((int)res.StatusCode == 304)
                return (304, null, etag);
            if (!res.IsSuccessStatusCode)
                return ((int)res.StatusCode, null, etag);
            await using var stream = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
            return ((int)res.StatusCode, ExtractData(doc.RootElement), etag);
        }
        catch (Exception ex)
        {
            LastOnline = false;
            AppLog.Error($"GET {path} failed", ex);
            return (0, null, null);
        }
    }

    public async Task<JsonElement?> PostAsync(string path, object body, CancellationToken ct = default)
    {
        var (status, data, _) = await PostRawAsync(path, body, ct).ConfigureAwait(false);
        return status is >= 200 and < 300 ? data : null;
    }

    /// <summary>
    /// POST that keeps the HTTP status and envelope message so callers can
    /// fall back (for example today-full → inbox) without swallowing 400s.
    /// </summary>
    public async Task<(int Status, JsonElement? Body, string? Message)> PostRawAsync(
        string path,
        object body,
        CancellationToken ct = default)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, path);
            req.Content = new StringContent(JsonSerializer.Serialize(body, JsonOpts), Encoding.UTF8, "application/json");
            using var res = await _http.SendAsync(req, ct).ConfigureAwait(false);
            LastOnline = res.IsSuccessStatusCode || (int)res.StatusCode is >= 400 and < 500;
            var text = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(text))
                return ((int)res.StatusCode, null, res.IsSuccessStatusCode ? null : $"HTTP {(int)res.StatusCode}");

            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            var message = Core.QuickAddTaskPolicy.ReadEnvelopeMessage(root);
            if (!res.IsSuccessStatusCode)
                return ((int)res.StatusCode, null, message ?? $"HTTP {(int)res.StatusCode}");
            return ((int)res.StatusCode, ExtractData(root), message);
        }
        catch (Exception ex)
        {
            LastOnline = false;
            AppLog.Error($"POST {path} failed", ex);
            return (0, null, "Can't reach Anchor");
        }
    }

    public async Task<JsonElement?> PutAsync(string path, object body, CancellationToken ct = default)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Put, path);
            req.Content = new StringContent(
                body is JsonElement el ? el.GetRawText() : JsonSerializer.Serialize(body, JsonOpts),
                Encoding.UTF8,
                "application/json");
            using var res = await _http.SendAsync(req, ct).ConfigureAwait(false);
            LastOnline = res.IsSuccessStatusCode || (int)res.StatusCode is >= 400 and < 500;
            if (!res.IsSuccessStatusCode) return null;
            await using var stream = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
            return ExtractData(doc.RootElement);
        }
        catch (Exception ex)
        {
            LastOnline = false;
            AppLog.Error($"PUT {path} failed", ex);
            return null;
        }
    }

    public async Task<JsonElement?> PatchAsync(string path, object body, CancellationToken ct = default)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Patch, path);
            req.Content = new StringContent(
                body is JsonElement el ? el.GetRawText() : JsonSerializer.Serialize(body, JsonOpts),
                Encoding.UTF8,
                "application/json");
            using var res = await _http.SendAsync(req, ct).ConfigureAwait(false);
            LastOnline = res.IsSuccessStatusCode || (int)res.StatusCode is >= 400 and < 500;
            if (!res.IsSuccessStatusCode) return null;
            await using var stream = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
            return ExtractData(doc.RootElement);
        }
        catch (Exception ex)
        {
            LastOnline = false;
            AppLog.Error($"PATCH {path} failed", ex);
            return null;
        }
    }

    public async Task<JsonElement?> DeleteAsync(string path, CancellationToken ct = default)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Delete, path);
            using var res = await _http.SendAsync(req, ct).ConfigureAwait(false);
            LastOnline = res.IsSuccessStatusCode || (int)res.StatusCode is >= 400 and < 500;
            if (!res.IsSuccessStatusCode) return null;
            var text = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(text)) return null;
            using var doc = JsonDocument.Parse(text);
            return ExtractData(doc.RootElement);
        }
        catch (Exception ex)
        {
            LastOnline = false;
            AppLog.Error($"DELETE {path} failed", ex);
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
