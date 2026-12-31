using Anchor.Desktop;
using Anchor.Desktop.Core;
using Xunit;

namespace Anchor.Desktop.Tests;

public class ShippedAppSettingsSecretsTests
{
    private const string Sample = """
        {
          "apiBaseUrl": "http://185.193.66.50:31247/api",
          "deviceKey": "placeholder-device",
          "anchorApiKey": "placeholder-anchor",
          "autostart": true,
          "desktopLockEnforcement": false
        }
        """;

    [Fact]
    public void Strip_empties_secret_fields_and_keeps_public_settings()
    {
        Assert.True(ShippedAppSettingsSecrets.HasShippedSecrets(Sample));

        var stripped = ShippedAppSettingsSecrets.StripSecrets(Sample);
        Assert.False(ShippedAppSettingsSecrets.HasShippedSecrets(stripped));
        Assert.Contains("\"deviceKey\": \"\"", stripped);
        Assert.Contains("\"anchorApiKey\": \"\"", stripped);
        Assert.Contains("\"apiBaseUrl\": \"http://185.193.66.50:31247/api\"", stripped);
        Assert.Contains("\"desktopLockEnforcement\": false", stripped);
        Assert.DoesNotContain("placeholder-device", stripped);
        Assert.DoesNotContain("placeholder-anchor", stripped);
    }

    [Fact]
    public void Empty_or_missing_keys_are_not_shipped_secrets()
    {
        Assert.False(ShippedAppSettingsSecrets.HasShippedSecrets("""
            { "deviceKey": "", "anchorApiKey": "" }
            """));
        Assert.False(ShippedAppSettingsSecrets.HasShippedSecrets("""
            { "apiBaseUrl": "http://example.invalid/api" }
            """));
        Assert.False(ShippedAppSettingsSecrets.HasShippedSecrets(null));
        Assert.False(ShippedAppSettingsSecrets.HasShippedSecrets("not-json"));
    }

    [Fact]
    public void Saved_local_key_wins_over_empty_bundled_zip_key()
    {
        Assert.Equal("saved-device", ShippedAppSettingsSecrets.ChooseKey("saved-device", ""));
        Assert.Equal("saved-device", ShippedAppSettingsSecrets.ChooseKey(" saved-device ", "bundled-device"));
        Assert.Equal("bundled-device", ShippedAppSettingsSecrets.ChooseKey("", "bundled-device"));
        Assert.Equal("bundled-device", ShippedAppSettingsSecrets.ChooseKey(null, "bundled-device"));
        Assert.Equal(string.Empty, ShippedAppSettingsSecrets.ChooseKey("", ""));
        Assert.Equal(string.Empty, ShippedAppSettingsSecrets.ChooseKey("  ", null));
    }

    [Fact]
    public void Secret_key_names_are_only_the_two_shipped_fields()
    {
        Assert.True(ShippedAppSettingsSecrets.IsSecretKeyName("deviceKey"));
        Assert.True(ShippedAppSettingsSecrets.IsSecretKeyName("AnchorApiKey"));
        Assert.False(ShippedAppSettingsSecrets.IsSecretKeyName("apiBaseUrl"));
        Assert.False(ShippedAppSettingsSecrets.IsSecretKeyName("desktopLockEnforcement"));
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_zip_secret_strip()
    {
        Assert.False(PcSafety.MayShowLockOverlay(
            desktopLockEnforcement: false,
            statusOk: true,
            shouldBlock: true,
            userDismissed: false));
        Assert.True(PcSafety.IsEmergencyExitHotkey(PcSafety.EmergencyExitModifiers, PcSafety.VkQ));
        Assert.True(PcSafety.ShouldStartTrayOnly(noHomeCli: false, safeCli: true, shiftHeld: false));
        Assert.False(QuickAddTaskPolicy.AllowTopmost);
        Assert.False(QuickAddTaskPolicy.AllowFullscreen);
    }
}
