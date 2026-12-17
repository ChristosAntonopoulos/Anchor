using System.Net;
using System.Net.Sockets;

namespace POS.Application.Services.Motivation;

/// <summary>
/// SSRF guard for motivation from-url: http/https only; block private/loopback/link-local/metadata.
/// </summary>
public static class UrlSafety
{
    public static bool TryValidatePublicHttpUrl(string? raw, out Uri uri, out string error)
    {
        uri = null!;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            error = "URL is required.";
            return false;
        }

        if (!Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var parsed) ||
            (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps))
        {
            error = "Only http and https URLs are allowed.";
            return false;
        }

        if (!string.IsNullOrEmpty(parsed.UserInfo))
        {
            error = "URLs with credentials are not allowed.";
            return false;
        }

        var host = parsed.DnsSafeHost;
        if (string.IsNullOrWhiteSpace(host) ||
            host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) ||
            host.Equals("metadata.google.internal", StringComparison.OrdinalIgnoreCase))
        {
            error = "Private or loopback hosts are blocked.";
            return false;
        }

        if (IPAddress.TryParse(host, out var literal))
        {
            if (IsBlockedAddress(literal))
            {
                error = "Private or loopback addresses are blocked.";
                return false;
            }

            uri = parsed;
            return true;
        }

        IPAddress[] addresses;
        try
        {
            addresses = Dns.GetHostAddresses(host);
        }
        catch
        {
            error = "Could not resolve host.";
            return false;
        }

        if (addresses.Length == 0)
        {
            error = "Could not resolve host.";
            return false;
        }

        if (addresses.Any(IsBlockedAddress))
        {
            error = "Private or loopback addresses are blocked.";
            return false;
        }

        uri = parsed;
        return true;
    }

    public static bool IsBlockedAddress(IPAddress address)
    {
        if (IPAddress.IsLoopback(address)) return true;
        if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast) return true;
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var bytes = address.GetAddressBytes();
            // Unique local fc00::/7
            if ((bytes[0] & 0xfe) == 0xfc) return true;
            // IPv4-mapped
            if (address.IsIPv4MappedToIPv6)
                return IsBlockedAddress(address.MapToIPv4());
            return false;
        }

        var b = address.GetAddressBytes();
        if (b.Length != 4) return true;
        // 0.0.0.0/8, 10/8, 127/8, 169.254/16, 172.16/12, 192.168/16, 100.64/10, 192.0.0/24, 192.0.2/24, 198.18/15, 198.51.100/24, 203.0.113/24, 224+/multicast+reserved
        if (b[0] == 0 || b[0] == 10 || b[0] == 127) return true;
        if (b[0] == 169 && b[1] == 254) return true;
        if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;
        if (b[0] == 192 && b[1] == 168) return true;
        if (b[0] == 100 && b[1] >= 64 && b[1] <= 127) return true;
        if (b[0] == 192 && b[1] == 0 && b[2] <= 2) return true;
        if (b[0] == 198 && (b[1] == 18 || b[1] == 19)) return true;
        if (b[0] == 198 && b[1] == 51 && b[2] == 100) return true;
        if (b[0] == 203 && b[1] == 0 && b[2] == 113) return true;
        if (b[0] >= 224) return true;
        return false;
    }
}
