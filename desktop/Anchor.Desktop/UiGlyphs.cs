using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using VerticalAlignment = System.Windows.VerticalAlignment;

namespace Anchor.Desktop;

/// <summary>
/// Segoe Fluent Icons / Segoe MDL2 Assets codepoints for tray menus, dock, and cards.
/// Falls back to ASCII when the glyph font is missing.
/// </summary>
internal static class UiGlyphs
{
    public const string FontFluent = "Segoe Fluent Icons";
    public const string FontMdl2 = "Segoe MDL2 Assets";

    // MDL2 / Fluent private-use area
    public const string Home = "\uE80F";
    public const string Cancel = "\uE711";
    public const string Add = "\uE710";
    public const string OpenFile = "\uE8E5";
    public const string Pin = "\uE718";
    public const string Refresh = "\uE72C";
    public const string Sync = "\uE895";
    public const string Cloud = "\uE753";
    public const string CloudOffline = "\uE9F6";
    public const string CheckMark = "\uE73E";
    public const string CircleRing = "\uEA3A";
    public const string Clock = "\uE121";
    public const string Calendar = "\uE787";
    public const string Play = "\uE768";
    public const string Settings = "\uE713";
    public const string ChromeClose = "\uE8BB";
    public const string OpenFolder = "\uE8DA";
    public const string Rename = "\uE8AC";
    public const string Move = "\uE7C2";
    public const string Delete = "\uE74D";
    public const string Back = "\uE72B";
    public const string Forward = "\uE72A";
    public const string PowerButton = "\uE7E8";

    private static FontFamily? _glyphFamily;
    private static bool _resolved;

    public static FontFamily GlyphFamily
    {
        get
        {
            if (_resolved) return _glyphFamily ?? new FontFamily("Segoe UI");
            _resolved = true;
            try
            {
                foreach (var name in new[] { FontFluent, FontMdl2 })
                {
                    var fam = new FontFamily(name);
                    // Touch FamilyNames to force resolution; empty → missing.
                    if (fam.FamilyNames.Count > 0 || fam.Source == name)
                    {
                        _glyphFamily = fam;
                        return fam;
                    }
                }
            }
            catch
            {
                /* ignore */
            }

            _glyphFamily = new FontFamily("Segoe UI");
            return _glyphFamily;
        }
    }

    public static string Label(string glyph, string text, string asciiFallback)
        => $"{(HasGlyphFont() ? glyph : asciiFallback)}  {text}";

    public static bool HasGlyphFont()
    {
        var src = GlyphFamily.Source;
        return src.Contains("Fluent", StringComparison.OrdinalIgnoreCase)
               || src.Contains("MDL2", StringComparison.OrdinalIgnoreCase);
    }

    public static TextBlock Icon(string glyph, double size = 16, Brush? brush = null)
    {
        return new TextBlock
        {
            Text = glyph,
            FontFamily = GlyphFamily,
            FontSize = size,
            Foreground = brush ?? new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7)),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
    }

    // WinForms tray menus stay on Segoe UI. Private-use glyphs would paint as
    // missing-glyph boxes next to the label, so always use the ASCII fallback.
    public static string Tray(string glyph, string text, string ascii)
    {
        _ = glyph;
        return TrayMenuFonts.ItemText(ascii, text);
    }
}
