namespace Anchor.Desktop;

/// <summary>
/// Tray ContextMenuStrip labels must use a Latin UI font.
/// Segoe Fluent Icons / Segoe MDL2 Assets are icon fonts; WinForms does not
/// reliably fall back for letters, so assigning them to the whole menu hides
/// labels such as Show home, Show Anchor, and Exit.
/// </summary>
internal static class TrayMenuFonts
{
    public const string LabelFontName = "Segoe UI";
    public const float LabelFontSize = 9f;

    public static bool IsIconFontName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        return name.Contains("Fluent", StringComparison.OrdinalIgnoreCase)
               || name.Contains("MDL2", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>ASCII prefix plus label so every tray row stays readable.</summary>
    public static string ItemText(string ascii, string label)
        => $"{ascii}  {label}";
}
