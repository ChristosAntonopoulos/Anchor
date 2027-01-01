using System.Text.Json;

namespace Anchor.Desktop.Core;

/// <summary>
/// UI-free app-launcher rules. The chord comes only from
/// GET /api/desktop/shell-config launcher.hotkey. RegisterHotKey runs only
/// when launcher.enabled is true. Safe mode never registers or opens the
/// launcher. Tray Open launcher does not write shell-config.
/// </summary>
internal static class LauncherHotkeyPolicy
{
    public const string ShellConfigPath = "desktop/shell-config";
    public const string PinsPath = "desktop/pins";
    public const string OpenMenuText = "Open launcher";
    public const string WindowTitle = "Launcher";
    public const string CloseButtonText = "Close";
    public const string EmptyPinsText = "No pins";

    /// <summary>RegisterHotKey id for the launcher chord. Distinct from emergency exit.</summary>
    public const int HotkeyId = 0x51A2;

    /// <summary>Backend default for launcher.enabled. Desktop never writes this.</summary>
    public const bool DefaultEnabled = false;

    public const bool AllowTopmost = false;
    public const bool AllowFullscreen = false;
    public const bool AllowOverlay = false;
    public const bool AllowKeyboardHook = false;
    public const bool AllowMouseHook = false;
    public const bool AllowInputBlock = false;
    public const bool WriteShellConfig = false;
    public const bool ChangeBackendDefault = false;
    public const bool AllowReplaceExplorer = false;
    public const bool AllowLock = false;
    public const bool AllowAutoUpdate = false;

    public static bool IsSafeMode(bool safeCli, bool shiftHeldAtStart)
        => safeCli || shiftHeldAtStart;

    /// <summary>
    /// Safe-mode (Shift or --safe) must not register the launcher hotkey or
    /// open the launcher. --no-home still allows the tray launcher.
    /// </summary>
    public static bool MayOffer(bool safeCli, bool shiftHeldAtStart)
        => !IsSafeMode(safeCli, shiftHeldAtStart);

    public static bool MayOpen(bool safeCli, bool shiftHeldAtStart)
        => MayOffer(safeCli, shiftHeldAtStart);

    /// <summary>
    /// Read launcher.enabled and launcher.hotkey from a successful shell-config
    /// snapshot. Missing launcher, unreachable config, or enabled != true
    /// means do not register. Never invent a chord.
    /// </summary>
    public static bool TryReadLauncher(
        JsonElement? config,
        bool configOk,
        out bool enabled,
        out string? hotkey)
    {
        enabled = false;
        hotkey = null;
        if (!configOk || config == null) return false;
        if (!JsonUtil.IsObject(config.Value)) return false;
        if (!JsonUtil.TryObject(config.Value, "launcher", out var launcher)) return false;

        enabled = JsonUtil.TryBool(launcher, "enabled", out var en) && en;
        var raw = JsonUtil.TryString(launcher, "hotkey");
        if (!string.IsNullOrWhiteSpace(raw))
            hotkey = raw.Trim();
        return true;
    }

    /// <summary>RegisterHotKey only when not safe-mode, config enabled, and the API chord parses.</summary>
    public static bool MayRegisterHotkey(
        bool safeCli,
        bool shiftHeldAtStart,
        bool enabled,
        string? hotkey)
        => MayOffer(safeCli, shiftHeldAtStart)
           && enabled
           && TryParseHotkey(hotkey, out _, out _);

    /// <summary>
    /// Parse an API chord such as the shell-config default. Requires at least
    /// one modifier plus one key. Does not invent a fallback chord. Rejects
    /// the emergency-exit combo so Ctrl+Alt+Shift+Q stays the process exit.
    /// </summary>
    public static bool TryParseHotkey(string? chord, out uint modifiers, out uint virtualKey)
    {
        modifiers = 0;
        virtualKey = 0;
        if (string.IsNullOrWhiteSpace(chord)) return false;

        var parts = chord.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return false;

        uint mods = 0;
        uint? key = null;
        foreach (var part in parts)
        {
            if (IsModifier(part, out var mod))
            {
                mods |= mod;
                continue;
            }

            if (key != null) return false;
            if (!TryVirtualKey(part, out var vk)) return false;
            key = vk;
        }

        if (key == null || mods == 0) return false;
        if (PcSafety.IsEmergencyExitHotkey(mods, key.Value)) return false;

        modifiers = mods | PcSafety.ModNoRepeat;
        virtualKey = key.Value;
        return true;
    }

    public static bool IsDismissKey(string? key) =>
        string.Equals(key, "Escape", StringComparison.OrdinalIgnoreCase)
        || string.Equals(key, "Esc", StringComparison.OrdinalIgnoreCase);

    /// <summary>Esc, Alt+F4, or the Close control dismisses immediately.</summary>
    public static bool IsDismissRequest(string? key, bool altF4, bool closeControl)
        => closeControl || altF4 || IsDismissKey(key);

    public static string PinLabel(string? label, string? id)
    {
        if (!string.IsNullOrWhiteSpace(label)) return label.Trim();
        if (!string.IsNullOrWhiteSpace(id)) return id.Trim();
        return "Pin";
    }

    private static bool IsModifier(string part, out uint modifier)
    {
        modifier = 0;
        if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Control", StringComparison.OrdinalIgnoreCase))
        {
            modifier = PcSafety.ModControl;
            return true;
        }

        if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase))
        {
            modifier = PcSafety.ModAlt;
            return true;
        }

        if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase))
        {
            modifier = PcSafety.ModShift;
            return true;
        }

        if (part.Equals("Win", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Windows", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Meta", StringComparison.OrdinalIgnoreCase))
        {
            modifier = PcSafety.ModWin;
            return true;
        }

        return false;
    }

    private static bool TryVirtualKey(string part, out uint virtualKey)
    {
        virtualKey = 0;
        if (string.IsNullOrWhiteSpace(part)) return false;

        if (part.Equals("Space", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Spacebar", StringComparison.OrdinalIgnoreCase))
        {
            virtualKey = 0x20;
            return true;
        }

        if (part.Equals("Tab", StringComparison.OrdinalIgnoreCase))
        {
            virtualKey = 0x09;
            return true;
        }

        if (part.Equals("Enter", StringComparison.OrdinalIgnoreCase)
            || part.Equals("Return", StringComparison.OrdinalIgnoreCase))
        {
            virtualKey = 0x0D;
            return true;
        }

        if (part.Length == 1)
        {
            var c = char.ToUpperInvariant(part[0]);
            if (c is >= 'A' and <= 'Z')
            {
                virtualKey = c;
                return true;
            }

            if (c is >= '0' and <= '9')
            {
                virtualKey = c;
                return true;
            }
        }

        if (part.Length >= 2
            && (part[0] == 'F' || part[0] == 'f')
            && int.TryParse(part.AsSpan(1), out var fn)
            && fn is >= 1 and <= 24)
        {
            virtualKey = (uint)(0x70 + fn - 1);
            return true;
        }

        return false;
    }
}
