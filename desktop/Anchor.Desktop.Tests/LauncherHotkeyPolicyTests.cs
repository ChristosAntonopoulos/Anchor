using System.Text.Json;
using Anchor.Desktop.Core;
using Xunit;

namespace Anchor.Desktop.Tests;

public class LauncherHotkeyPolicyTests
{
    [Fact]
    public void Reads_enabled_and_hotkey_from_shell_config_launcher()
    {
        using var config = JsonDocument.Parse("""
            { "launcher": { "enabled": true, "hotkey": "Ctrl+Alt+Space" } }
            """);

        Assert.True(LauncherHotkeyPolicy.TryReadLauncher(config.RootElement, configOk: true, out var enabled, out var hotkey));
        Assert.True(enabled);
        Assert.Equal("Ctrl+Alt+Space", hotkey);
        Assert.True(LauncherHotkeyPolicy.MayRegisterHotkey(
            safeCli: false, shiftHeldAtStart: false, enabled, hotkey));
    }

    [Fact]
    public void Does_not_invent_a_chord_when_config_is_unreachable_or_launcher_missing()
    {
        Assert.False(LauncherHotkeyPolicy.TryReadLauncher(config: null, configOk: false, out var enabled, out var hotkey));
        Assert.False(enabled);
        Assert.Null(hotkey);
        Assert.False(LauncherHotkeyPolicy.MayRegisterHotkey(
            safeCli: false, shiftHeldAtStart: false, enabled: false, hotkey: null));

        using var missing = JsonDocument.Parse("""{ "homeLayer": { "enabled": true } }""");
        Assert.False(LauncherHotkeyPolicy.TryReadLauncher(missing.RootElement, configOk: true, out enabled, out hotkey));
        Assert.False(enabled);
        Assert.Null(hotkey);
    }

    [Fact]
    public void Enabled_defaults_false_and_false_does_not_register()
    {
        using var disabled = JsonDocument.Parse("""
            { "launcher": { "enabled": false, "hotkey": "Ctrl+Alt+Space" } }
            """);
        using var missingEnabled = JsonDocument.Parse("""
            { "launcher": { "hotkey": "Ctrl+Alt+Space" } }
            """);

        Assert.True(LauncherHotkeyPolicy.TryReadLauncher(disabled.RootElement, true, out var enabled, out var hotkey));
        Assert.False(enabled);
        Assert.Equal("Ctrl+Alt+Space", hotkey);
        Assert.False(LauncherHotkeyPolicy.MayRegisterHotkey(false, false, enabled, hotkey));

        Assert.True(LauncherHotkeyPolicy.TryReadLauncher(missingEnabled.RootElement, true, out enabled, out hotkey));
        Assert.False(enabled);
        Assert.False(LauncherHotkeyPolicy.MayRegisterHotkey(false, false, enabled, hotkey));
        Assert.False(LauncherHotkeyPolicy.DefaultEnabled);
    }

    [Fact]
    public void Parses_the_api_chord_and_rejects_missing_or_bare_keys()
    {
        Assert.True(LauncherHotkeyPolicy.TryParseHotkey("Ctrl+Alt+Space", out var mods, out var vk));
        Assert.Equal(PcSafety.ModControl | PcSafety.ModAlt | PcSafety.ModNoRepeat, mods);
        Assert.Equal(0x20u, vk);

        Assert.True(LauncherHotkeyPolicy.TryParseHotkey("control + alt + spacebar", out mods, out vk));
        Assert.Equal(PcSafety.ModControl | PcSafety.ModAlt | PcSafety.ModNoRepeat, mods);
        Assert.Equal(0x20u, vk);

        Assert.True(LauncherHotkeyPolicy.TryParseHotkey("Ctrl+Shift+L", out mods, out vk));
        Assert.Equal(PcSafety.ModControl | PcSafety.ModShift | PcSafety.ModNoRepeat, mods);
        Assert.Equal((uint)'L', vk);

        Assert.False(LauncherHotkeyPolicy.TryParseHotkey(null, out _, out _));
        Assert.False(LauncherHotkeyPolicy.TryParseHotkey("", out _, out _));
        Assert.False(LauncherHotkeyPolicy.TryParseHotkey("Space", out _, out _));
        Assert.False(LauncherHotkeyPolicy.TryParseHotkey("Ctrl+Alt", out _, out _));
        Assert.False(LauncherHotkeyPolicy.TryParseHotkey("Ctrl+Alt+Nope", out _, out _));
        Assert.False(LauncherHotkeyPolicy.TryParseHotkey("Ctrl+Alt+Shift+Q", out _, out _));
    }

    [Fact]
    public void Safe_mode_shift_or_cli_does_not_offer_register_or_open()
    {
        Assert.True(LauncherHotkeyPolicy.IsSafeMode(safeCli: true, shiftHeldAtStart: false));
        Assert.True(LauncherHotkeyPolicy.IsSafeMode(safeCli: false, shiftHeldAtStart: true));
        Assert.False(LauncherHotkeyPolicy.MayOffer(safeCli: true, shiftHeldAtStart: false));
        Assert.False(LauncherHotkeyPolicy.MayOffer(safeCli: false, shiftHeldAtStart: true));
        Assert.False(LauncherHotkeyPolicy.MayOpen(safeCli: true, shiftHeldAtStart: false));
        Assert.False(LauncherHotkeyPolicy.MayRegisterHotkey(
            safeCli: true, shiftHeldAtStart: false, enabled: true, hotkey: "Ctrl+Alt+Space"));
        Assert.False(LauncherHotkeyPolicy.MayRegisterHotkey(
            safeCli: false, shiftHeldAtStart: true, enabled: true, hotkey: "Ctrl+Alt+Space"));
        Assert.True(LauncherHotkeyPolicy.MayOffer(safeCli: false, shiftHeldAtStart: false));
    }

    [Fact]
    public void No_home_is_not_safe_mode_for_the_launcher()
    {
        Assert.True(PcSafety.ShouldStartTrayOnly(noHomeCli: true, safeCli: false, shiftHeld: false));
        Assert.True(LauncherHotkeyPolicy.MayOffer(safeCli: false, shiftHeldAtStart: false));
        Assert.True(LauncherHotkeyPolicy.MayOpen(safeCli: false, shiftHeldAtStart: false));
    }

    [Fact]
    public void Esc_AltF4_or_close_control_dismiss_immediately()
    {
        Assert.True(LauncherHotkeyPolicy.IsDismissKey("Escape"));
        Assert.True(LauncherHotkeyPolicy.IsDismissKey("Esc"));
        Assert.False(LauncherHotkeyPolicy.IsDismissKey("Enter"));
        Assert.True(LauncherHotkeyPolicy.IsDismissRequest("Escape", altF4: false, closeControl: false));
        Assert.True(LauncherHotkeyPolicy.IsDismissRequest(null, altF4: true, closeControl: false));
        Assert.True(LauncherHotkeyPolicy.IsDismissRequest(null, altF4: false, closeControl: true));
        Assert.False(LauncherHotkeyPolicy.IsDismissRequest("Enter", altF4: false, closeControl: false));
        Assert.Equal("Close", LauncherHotkeyPolicy.CloseButtonText);
        Assert.Equal("Open launcher", LauncherHotkeyPolicy.OpenMenuText);
        Assert.Equal("Launcher", LauncherHotkeyPolicy.WindowTitle);
    }

    [Fact]
    public void Launcher_stays_a_small_normal_window_and_never_locks()
    {
        Assert.False(LauncherHotkeyPolicy.AllowTopmost);
        Assert.False(LauncherHotkeyPolicy.AllowFullscreen);
        Assert.False(LauncherHotkeyPolicy.AllowOverlay);
        Assert.False(LauncherHotkeyPolicy.AllowKeyboardHook);
        Assert.False(LauncherHotkeyPolicy.AllowMouseHook);
        Assert.False(LauncherHotkeyPolicy.AllowInputBlock);
        Assert.False(LauncherHotkeyPolicy.WriteShellConfig);
        Assert.False(LauncherHotkeyPolicy.ChangeBackendDefault);
        Assert.False(LauncherHotkeyPolicy.AllowReplaceExplorer);
        Assert.False(LauncherHotkeyPolicy.AllowLock);
        Assert.False(LauncherHotkeyPolicy.AllowAutoUpdate);
        Assert.Equal("desktop/shell-config", LauncherHotkeyPolicy.ShellConfigPath);
        Assert.Equal("desktop/pins", LauncherHotkeyPolicy.PinsPath);
        Assert.Equal(0x51A2, LauncherHotkeyPolicy.HotkeyId);
        Assert.NotEqual(PcSafety.EmergencyExitHotkeyId, LauncherHotkeyPolicy.HotkeyId);
        Assert.Equal("Chrome", LauncherHotkeyPolicy.PinLabel("Chrome", "chrome"));
        Assert.Equal("chrome", LauncherHotkeyPolicy.PinLabel("  ", "chrome"));
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_launcher_hotkey_is_added()
    {
        Assert.False(PcSafety.MayShowLockOverlay(
            desktopLockEnforcement: false,
            statusOk: true,
            shouldBlock: true,
            userDismissed: false));
        Assert.True(PcSafety.IsEmergencyExitHotkey(PcSafety.EmergencyExitModifiers, PcSafety.VkQ));
        Assert.True(PcSafety.ShouldStartTrayOnly(noHomeCli: false, safeCli: true, shiftHeld: false));
        Assert.True(HangWatchdogPolicy.HangTimeoutMs >= 10_000);
    }
}
