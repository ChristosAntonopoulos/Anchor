using System.Text.Json;

namespace Anchor.Desktop;

internal sealed class AppConfig
{
    public string ApiBaseUrl { get; set; } = "http://185.193.66.50:31247/api";
    public string DeviceKey { get; set; } = string.Empty;
    public string AnchorApiKey { get; set; } = string.Empty;
    public bool Autostart { get; set; } = true;
    /// <summary>PC lock/block overlay. Off unless the user explicitly opts in.</summary>
    public bool DesktopLockEnforcement { get; set; }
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
        catch (Exception ex)
        {
            AppLog.Error("AppConfig.Load failed; keeping defaults", ex);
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
        catch (Exception ex)
        {
            AppLog.Error("AppConfig.Save failed", ex);
        }
    }

    private static void ApplyJson(AppConfig cfg, string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!JsonUtil.IsObject(root)) return;

        var api = JsonUtil.TryString(root, "apiBaseUrl");
        if (!string.IsNullOrWhiteSpace(api)) cfg.ApiBaseUrl = api!;

        var dk = JsonUtil.TryString(root, "deviceKey");
        if (dk != null) cfg.DeviceKey = dk;

        var ak = JsonUtil.TryString(root, "anchorApiKey");
        if (ak != null) cfg.AnchorApiKey = ak;

        if (JsonUtil.TryBool(root, "autostart", out var a))
            cfg.Autostart = a;

        if (JsonUtil.TryBool(root, "desktopLockEnforcement", out var dle))
            cfg.DesktopLockEnforcement = dle;

        var id = JsonUtil.TryString(root, "deviceId");
        if (!string.IsNullOrWhiteSpace(id)) cfg.DeviceId = id!;
    }
}
