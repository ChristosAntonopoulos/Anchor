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
        var bundledPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        var bundledDevice = string.Empty;
        var bundledAnchor = string.Empty;
        var savedDevice = string.Empty;
        var savedAnchor = string.Empty;
        var loaded = false;
        try
        {
            if (File.Exists(bundledPath))
            {
                var bundledJson = File.ReadAllText(bundledPath);
                ApplyJson(cfg, bundledJson);
                bundledDevice = cfg.DeviceKey;
                bundledAnchor = cfg.AnchorApiKey;
            }

            if (File.Exists(ConfigPath))
            {
                var savedJson = File.ReadAllText(ConfigPath);
                ApplyJson(cfg, savedJson);
                savedDevice = ReadKey(savedJson, ShippedAppSettingsSecrets.DeviceKeyName);
                savedAnchor = ReadKey(savedJson, ShippedAppSettingsSecrets.AnchorApiKeyName);
            }

            // Empty shipped zip keys must not wipe a previously saved LocalAppData key.
            cfg.DeviceKey = ShippedAppSettingsSecrets.ChooseKey(savedDevice, bundledDevice);
            cfg.AnchorApiKey = ShippedAppSettingsSecrets.ChooseKey(savedAnchor, bundledAnchor);

            var envDevice = Environment.GetEnvironmentVariable("ANCHOR_DESKTOP_DEVICE_KEY");
            var envAnchor = Environment.GetEnvironmentVariable("ANCHOR_DESKTOP_API_KEY");
            if (ShippedAppSettingsSecrets.HasValue(envDevice))
                cfg.DeviceKey = envDevice!.Trim();
            if (ShippedAppSettingsSecrets.HasValue(envAnchor))
                cfg.AnchorApiKey = envAnchor!.Trim();

            ScrubBundledSecrets(bundledPath);
            loaded = true;
        }
        catch (Exception ex)
        {
            AppLog.Error("AppConfig.Load failed; keeping defaults", ex);
        }

        var deviceIdWasMissing = string.IsNullOrWhiteSpace(cfg.DeviceId);
        if (deviceIdWasMissing)
            cfg.DeviceId = Guid.NewGuid().ToString("N");

        // Persist migrated keys outside the install folder / published zip.
        // A failed load must not overwrite an existing LocalAppData config.
        if (loaded || !File.Exists(ConfigPath))
            cfg.Save();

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

    private static string ReadKey(string json, string name)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return JsonUtil.TryString(doc.RootElement, name) ?? string.Empty;
        }
        catch (JsonException)
        {
            return string.Empty;
        }
    }

    private static void ScrubBundledSecrets(string bundledPath)
    {
        try
        {
            if (!File.Exists(bundledPath)) return;
            var json = File.ReadAllText(bundledPath);
            if (!ShippedAppSettingsSecrets.HasShippedSecrets(json)) return;
            File.WriteAllText(bundledPath, ShippedAppSettingsSecrets.StripSecrets(json));
            AppLog.Info("Scrubbed shipped appsettings secrets after loading LocalAppData keys");
        }
        catch (Exception ex)
        {
            AppLog.Error("AppConfig scrub shipped secrets failed", ex);
        }
    }
}
