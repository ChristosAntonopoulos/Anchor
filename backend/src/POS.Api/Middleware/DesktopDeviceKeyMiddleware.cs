using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using POS.Application.Configuration;
using POS.Shared.Results;

namespace POS.Api.Middleware;

/// <summary>
/// Enforces X-Device-Key for desktop agent routes and windows-tagged phone-lock traffic.
/// Phone clients (no X-Platform / platform=windows) are unaffected.
/// </summary>
public class DesktopDeviceKeyMiddleware
{
    private readonly RequestDelegate _next;

    public DesktopDeviceKeyMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IOptions<DesktopDeviceOptions> optionsAccessor)
    {
        var options = optionsAccessor.Value;
        if (!options.RequireKey)
        {
            await _next(context);
            return;
        }

        var expected = options.Key?.Trim();
        if (string.IsNullOrEmpty(expected))
        {
            await _next(context);
            return;
        }

        if (!RequiresDeviceKey(context.Request))
        {
            await _next(context);
            return;
        }

        var provided = context.Request.Headers[DesktopDeviceOptions.HeaderName].ToString();
        if (!TokenMatches(expected, provided))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json";
            var body = ApiResponse.ErrorResponse($"Missing or invalid {DesktopDeviceOptions.HeaderName} header.");
            await context.Response.WriteAsync(JsonSerializer.Serialize(body, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            }));
            return;
        }

        await _next(context);
    }

    private static bool RequiresDeviceKey(HttpRequest request)
    {
        var path = request.Path.Value ?? string.Empty;

        // Public installer metadata + download; publish uses X-Release-Token (same as APK).
        if (path.Equals("/api/desktop/release", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/api/desktop/release/download", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/api/desktop/release/", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (path.StartsWith("/api/desktop", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!path.StartsWith("/api/phone-lock", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var platformHeader = request.Headers[DesktopDeviceOptions.PlatformHeaderName].ToString();
        if (string.Equals(platformHeader, "windows", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (request.Query.TryGetValue("platform", out var platformQuery)
            && string.Equals(platformQuery.ToString(), "windows", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    private static bool TokenMatches(string expected, string provided)
    {
        if (string.IsNullOrEmpty(provided))
        {
            return false;
        }

        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var providedBytes = Encoding.UTF8.GetBytes(provided);
        return expectedBytes.Length == providedBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }
}
