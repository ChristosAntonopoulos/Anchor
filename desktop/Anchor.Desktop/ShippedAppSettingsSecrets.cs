using System.Text.Json;
using System.Text.Json.Nodes;

namespace Anchor.Desktop;

/// <summary>
/// Published desktop zips must not carry API or device keys.
/// Runtime keys live in LocalAppData after the first successful load.
/// </summary>
internal static class ShippedAppSettingsSecrets
{
    public const string DeviceKeyName = "deviceKey";
    public const string AnchorApiKeyName = "anchorApiKey";

    public static readonly string[] SecretKeyNames = [DeviceKeyName, AnchorApiKeyName];

    public static bool IsSecretKeyName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        foreach (var secret in SecretKeyNames)
        {
            if (string.Equals(secret, name, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static bool HasValue(string? value) => !string.IsNullOrWhiteSpace(value);

    /// <summary>
    /// Prefer a saved LocalAppData key. Fall back to a bundled key only when
    /// the saved value is empty, so a stripped zip cannot wipe a working install.
    /// </summary>
    public static string ChooseKey(string? saved, string? bundled)
    {
        if (HasValue(saved)) return saved!.Trim();
        if (HasValue(bundled)) return bundled!.Trim();
        return string.Empty;
    }

    public static bool HasShippedSecrets(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!JsonUtil.IsObject(doc.RootElement)) return false;
            foreach (var name in SecretKeyNames)
            {
                if (HasValue(JsonUtil.TryString(doc.RootElement, name)))
                    return true;
            }
        }
        catch (JsonException)
        {
            return false;
        }

        return false;
    }

    /// <summary>
    /// Return the same settings object with secret fields emptied.
    /// Non-secret fields such as apiBaseUrl and desktopLockEnforcement stay intact.
    /// </summary>
    public static string StripSecrets(string json)
    {
        var node = JsonNode.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json) as JsonObject
                   ?? new JsonObject();
        foreach (var name in SecretKeyNames)
            node[name] = "";
        return node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n";
    }
}
