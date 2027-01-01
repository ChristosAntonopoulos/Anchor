using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Button = System.Windows.Controls.Button;
using Control = System.Windows.Controls.Control;

namespace Anchor.Desktop;

/// <summary>
/// Shared flat dark WPF Button style. Replaces the default light Windows chrome
/// on scoped desktop buttons. Category selected fills still come from local
/// Background/Foreground so they stay distinct on hover.
/// </summary>
internal static class DesktopButtonChrome
{
    public static readonly DependencyProperty PreserveFillProperty =
        DependencyProperty.RegisterAttached(
            "PreserveFill",
            typeof(bool),
            typeof(DesktopButtonChrome),
            new PropertyMetadata(false));

    private static readonly SolidColorBrush Surface = Freeze(DesktopButtonTheme.SurfaceRgb);
    private static readonly SolidColorBrush BorderBrush = Freeze(DesktopButtonTheme.BorderRgb);
    private static readonly SolidColorBrush Text = Freeze(DesktopButtonTheme.TextRgb);
    private static readonly SolidColorBrush Hover = Freeze(DesktopButtonTheme.HoverRgb);
    private static readonly SolidColorBrush Pressed = Freeze(DesktopButtonTheme.PressedRgb);
    private static readonly SolidColorBrush Focus = Freeze(DesktopButtonTheme.FocusRgb);
    private static readonly Style SharedStyle = CreateStyle();

    public static bool GetPreserveFill(DependencyObject obj)
        => (bool)obj.GetValue(PreserveFillProperty);

    public static void SetPreserveFill(DependencyObject obj, bool value)
        => obj.SetValue(PreserveFillProperty, value);

    public static void Apply(Button button)
    {
        button.Style = SharedStyle;
        button.FocusVisualStyle = null;
        button.Background = Surface;
        button.Foreground = Text;
        button.BorderBrush = BorderBrush;
        button.BorderThickness = new Thickness(1);
    }

    public static void ApplyCategory(Button button)
    {
        Apply(button);
        SetPreserveFill(button, true);
    }

    private static SolidColorBrush Freeze((byte R, byte G, byte B) rgb)
    {
        var brush = new SolidColorBrush(Color.FromRgb(rgb.R, rgb.G, rgb.B));
        brush.Freeze();
        return brush;
    }

    private static Style CreateStyle()
    {
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Surface));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Text));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, BorderBrush));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(Control.TemplateProperty, CreateTemplate()));
        style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, null));
        return style;
    }

    private static ControlTemplate CreateTemplate()
    {
        var template = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border), "Bd");
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
        border.SetValue(Border.SnapsToDevicePixelsProperty, true);

        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(
            FrameworkElement.HorizontalAlignmentProperty,
            new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
        content.SetValue(
            FrameworkElement.VerticalAlignmentProperty,
            new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
        content.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
        content.SetValue(TextElement.ForegroundProperty, new TemplateBindingExtension(Control.ForegroundProperty));
        content.SetValue(TextElement.FontSizeProperty, new TemplateBindingExtension(Control.FontSizeProperty));
        content.SetValue(TextElement.FontFamilyProperty, new TemplateBindingExtension(Control.FontFamilyProperty));
        border.AppendChild(content);
        template.VisualTree = border;

        var hover = new MultiTrigger();
        hover.Conditions.Add(new Condition(UIElement.IsMouseOverProperty, true));
        hover.Conditions.Add(new Condition(PreserveFillProperty, false));
        hover.Setters.Add(new Setter(Border.BackgroundProperty, Hover) { TargetName = "Bd" });
        template.Triggers.Add(hover);

        var pressed = new MultiTrigger();
        pressed.Conditions.Add(new Condition(Button.IsPressedProperty, true));
        pressed.Conditions.Add(new Condition(PreserveFillProperty, false));
        pressed.Setters.Add(new Setter(Border.BackgroundProperty, Pressed) { TargetName = "Bd" });
        template.Triggers.Add(pressed);

        var categoryHover = new MultiTrigger();
        categoryHover.Conditions.Add(new Condition(UIElement.IsMouseOverProperty, true));
        categoryHover.Conditions.Add(new Condition(PreserveFillProperty, true));
        categoryHover.Setters.Add(new Setter(Border.BorderBrushProperty, Focus) { TargetName = "Bd" });
        template.Triggers.Add(categoryHover);

        var focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, Focus) { TargetName = "Bd" });
        focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(1)) { TargetName = "Bd" });
        template.Triggers.Add(focus);

        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45) { TargetName = "Bd" });
        template.Triggers.Add(disabled);

        return template;
    }
}
