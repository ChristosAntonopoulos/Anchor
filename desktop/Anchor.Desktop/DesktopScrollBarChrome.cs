using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using ScrollBar = System.Windows.Controls.Primitives.ScrollBar;

namespace Anchor.Desktop;

/// <summary>
/// Shared thin dark WPF ScrollBar style for existing ScrollViewers.
/// Replaces the default light Windows scrollbar. Horizontal bars stay disabled
/// on the scoped viewers; this style still covers them if one appears.
/// </summary>
internal static class DesktopScrollBarChrome
{
    private static readonly Style SharedStyle = CreateStyle();

    public static void Apply(ScrollViewer scroll)
    {
        ArgumentNullException.ThrowIfNull(scroll);
        scroll.Resources[typeof(ScrollBar)] = SharedStyle;
    }

    private static Style CreateStyle()
    {
        var track = DesktopScrollBarTheme.TrackHex;
        var thumb = DesktopScrollBarTheme.ThumbHex;
        var hover = DesktopScrollBarTheme.ThumbHoverHex;
        var thin = DesktopScrollBarTheme.ThinWidth.ToString(System.Globalization.CultureInfo.InvariantCulture);

        var xaml =
            "<Style xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
            "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" " +
            "TargetType=\"{x:Type ScrollBar}\">" +
            "<Setter Property=\"Background\" Value=\"" + track + "\"/>" +
            "<Setter Property=\"Foreground\" Value=\"" + thumb + "\"/>" +
            "<Setter Property=\"Width\" Value=\"" + thin + "\"/>" +
            "<Setter Property=\"MinWidth\" Value=\"" + thin + "\"/>" +
            "<Setter Property=\"FocusVisualStyle\" Value=\"{x:Null}\"/>" +
            "<Setter Property=\"Template\">" +
            "<Setter.Value>" +
            VerticalTemplate(track, thumb, hover) +
            "</Setter.Value>" +
            "</Setter>" +
            "<Style.Triggers>" +
            "<Trigger Property=\"Orientation\" Value=\"Horizontal\">" +
            "<Setter Property=\"Width\" Value=\"Auto\"/>" +
            "<Setter Property=\"MinWidth\" Value=\"0\"/>" +
            "<Setter Property=\"Height\" Value=\"" + thin + "\"/>" +
            "<Setter Property=\"MinHeight\" Value=\"" + thin + "\"/>" +
            "<Setter Property=\"Template\">" +
            "<Setter.Value>" +
            HorizontalTemplate(track, thumb, hover) +
            "</Setter.Value>" +
            "</Setter>" +
            "</Trigger>" +
            "</Style.Triggers>" +
            "</Style>";

        return (Style)XamlReader.Parse(xaml);
    }

    private static string VerticalTemplate(string track, string thumb, string hover)
        => "<ControlTemplate TargetType=\"{x:Type ScrollBar}\">" +
           "<Grid Background=\"" + track + "\" SnapsToDevicePixels=\"True\">" +
           "<Track x:Name=\"PART_Track\" IsDirectionReversed=\"True\">" +
           "<Track.DecreaseRepeatButton>" +
           PageButton("ScrollBar.PageUpCommand", track) +
           "</Track.DecreaseRepeatButton>" +
           "<Track.Thumb>" +
           ThumbXaml(thumb, hover, "1,2") +
           "</Track.Thumb>" +
           "<Track.IncreaseRepeatButton>" +
           PageButton("ScrollBar.PageDownCommand", track) +
           "</Track.IncreaseRepeatButton>" +
           "</Track>" +
           "</Grid>" +
           "</ControlTemplate>";

    private static string HorizontalTemplate(string track, string thumb, string hover)
        => "<ControlTemplate TargetType=\"{x:Type ScrollBar}\">" +
           "<Grid Background=\"" + track + "\" SnapsToDevicePixels=\"True\">" +
           "<Track x:Name=\"PART_Track\" IsDirectionReversed=\"False\">" +
           "<Track.DecreaseRepeatButton>" +
           PageButton("ScrollBar.PageLeftCommand", track) +
           "</Track.DecreaseRepeatButton>" +
           "<Track.Thumb>" +
           ThumbXaml(thumb, hover, "2,1") +
           "</Track.Thumb>" +
           "<Track.IncreaseRepeatButton>" +
           PageButton("ScrollBar.PageRightCommand", track) +
           "</Track.IncreaseRepeatButton>" +
           "</Track>" +
           "</Grid>" +
           "</ControlTemplate>";

    private static string PageButton(string command, string track)
        => "<RepeatButton Command=\"" + command + "\" Opacity=\"0\" Focusable=\"False\" " +
           "IsTabStop=\"False\" Background=\"" + track + "\" BorderThickness=\"0\">" +
           "<RepeatButton.Template>" +
           "<ControlTemplate TargetType=\"{x:Type RepeatButton}\">" +
           "<Border Background=\"" + track + "\"/>" +
           "</ControlTemplate>" +
           "</RepeatButton.Template>" +
           "</RepeatButton>";

    private static string ThumbXaml(string thumb, string hover, string margin)
        => "<Thumb Background=\"" + thumb + "\" BorderThickness=\"0\" Focusable=\"False\" " +
           "FocusVisualStyle=\"{x:Null}\">" +
           "<Thumb.Template>" +
           "<ControlTemplate TargetType=\"{x:Type Thumb}\">" +
           "<Border x:Name=\"ThumbBd\" Background=\"{TemplateBinding Background}\" " +
           "CornerRadius=\"3\" Margin=\"" + margin + "\" SnapsToDevicePixels=\"True\"/>" +
           "<ControlTemplate.Triggers>" +
           "<Trigger Property=\"IsMouseOver\" Value=\"True\">" +
           "<Setter TargetName=\"ThumbBd\" Property=\"Background\" Value=\"" + hover + "\"/>" +
           "</Trigger>" +
           "<Trigger Property=\"IsDragging\" Value=\"True\">" +
           "<Setter TargetName=\"ThumbBd\" Property=\"Background\" Value=\"" + hover + "\"/>" +
           "</Trigger>" +
           "</ControlTemplate.Triggers>" +
           "</ControlTemplate>" +
           "</Thumb.Template>" +
           "</Thumb>";
}
