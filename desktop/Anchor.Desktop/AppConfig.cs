using System.Text.Json;

namespace Anchor.Desktop;

internal sealed class AppConfig
{
    public string ApiBaseUrl { get; set; } = "http://185.193.66.50:31247/api";
    public string DeviceKey { get; set; } = string.Empty;
    public string AnchorApiKey { get; set; } = string.Empty;
    public bool Autostart { get; set; } = true;
    public string DeviceId { get; set; } = string.Empty;

    private static string ConfigPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AnchorDesktop", "config.json");

    public static AppConfig Load()
    {
        var cfg = new AppConfig();
        try
        {
            var bundled = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            if (File.Exists(bundled))
            {
                ApplyJson(cfg, File.ReadAllText(bundled));
            }

            if (File.Exists(ConfigPath))
            {
                ApplyJson(cfg, File.ReadAllText(ConfigPath));
            }
        }
        catch
        {
            // Keep defaults.
        }

        if (string.IsNullOrWhiteSpace(cfg.DeviceId))
        {
            cfg.DeviceId = Guid.NewGuid().ToString("N");
            cfg.Save();
        }

        return cfg;
    }

    public void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(ConfigPath)!;
            Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
            File.WriteAllText(ConfigPath, json);
        }
        catch
        {
            // Non-fatal.
        }
    }

    private static void ApplyJson(AppConfig cfg, string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.TryGetProperty("apiBaseUrl", out var api)) cfg.ApiBaseUrl = api.GetString() ?? cfg.ApiBaseUrl;
        if (root.TryGetProperty("deviceKey", out var dk)) cfg.DeviceKey = dk.GetString() ?? cfg.DeviceKey;
        if (root.TryGetProperty("anchorApiKey", out var ak)) cfg.AnchorApiKey = ak.GetString() ?? cfg.AnchorApiKey;
        if (root.TryGetProperty("autostart", out var a) && a.ValueKind is JsonValueKind.True or JsonValueKind.False)
            cfg.Autostart = a.GetBoolean();
        if (root.TryGetProperty("deviceId", out var id)) cfg.DeviceId = id.GetString() ?? cfg.DeviceId;
    }
}
