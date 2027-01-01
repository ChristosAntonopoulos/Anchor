using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using WpfButton = System.Windows.Controls.Button;
using WpfControl = System.Windows.Controls.Control;
using WpfToolTip = System.Windows.Controls.ToolTip;
using WpfOrientation = System.Windows.Controls.Orientation;
using WpfHorizontalAlignment = System.Windows.HorizontalAlignment;
using WpfVerticalAlignment = System.Windows.VerticalAlignment;
using WpfVisibility = System.Windows.Visibility;
using WpfDataFormats = System.Windows.DataFormats;
using WpfDragDropEffects = System.Windows.DragDropEffects;
using WpfDragEventArgs = System.Windows.DragEventArgs;
using WpfCursors = System.Windows.Input.Cursors;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfOpenFileDialog = Microsoft.Win32.OpenFileDialog;
using WinFormsForm = System.Windows.Forms.Form;
using WinFormsTextBox = System.Windows.Forms.TextBox;
using WinFormsButton = System.Windows.Forms.Button;
using WinFormsPanel = System.Windows.Forms.Panel;
using WinFormsDialogResult = System.Windows.Forms.DialogResult;
using WinFormsFormBorderStyle = System.Windows.Forms.FormBorderStyle;
using WinFormsFormStartPosition = System.Windows.Forms.FormStartPosition;
using WinFormsFormWindowState = System.Windows.Forms.FormWindowState;
using WinFormsBorderStyle = System.Windows.Forms.BorderStyle;
using WinFormsFlatStyle = System.Windows.Forms.FlatStyle;
using WinFormsDockStyle = System.Windows.Forms.DockStyle;
using WinFormsColor = System.Drawing.Color;

namespace Anchor.Desktop.Launcher;

internal sealed class PinDockControl : Border
{
    private readonly PinStore _store;
    private readonly IconCache _icons = new();
    private readonly StackPanel _row = new();
    private readonly TextBlock _toast = new();
    private string? _dragPinId;
    private bool _enabled = true;

    private static readonly SolidColorBrush MenuSurface = FreezeBrush(PinDockMenuTheme.SurfaceRgb);
    private static readonly SolidColorBrush MenuBorder = FreezeBrush(PinDockMenuTheme.BorderRgb);
    private static readonly SolidColorBrush MenuText = FreezeBrush(PinDockMenuTheme.TextRgb);
    private static readonly SolidColorBrush MenuMuted = FreezeBrush(PinDockMenuTheme.MutedRgb);
    private static readonly SolidColorBrush MenuHover = FreezeBrush(PinDockMenuTheme.HoverRgb);
    private static readonly FontFamily MenuLabelFont = new(PinDockMenuTheme.LabelFontName);
    private static readonly Style MenuItemStyle = CreateMenuItemStyle();
    private static readonly Style MenuSeparatorStyle = CreateSeparatorStyle();
    private static readonly ControlTemplate MenuTemplate = CreateMenuTemplate();
    private static readonly SolidColorBrush TooltipSurface = FreezeBrush(PinDockTooltipPolicy.SurfaceRgb);
    private static readonly SolidColorBrush TooltipTextBrush = FreezeBrush(PinDockTooltipPolicy.TextRgb);
    private static readonly SolidColorBrush TooltipBorder = FreezeBrush(PinDockTooltipPolicy.BorderRgb);
    private static readonly FontFamily TooltipFont = new(PinDockTooltipPolicy.LabelFontName);
    private static readonly ControlTemplate TooltipTemplate = CreateTooltipTemplate();

    public event Action? PinCurrentAppRequested;

    public PinDockControl(PinStore store)
    {
        _store = store;

        _row.Orientation = WpfOrientation.Horizontal;
        _row.HorizontalAlignment = WpfHorizontalAlignment.Center;

        _toast.Foreground = new SolidColorBrush(Color.FromRgb(0xF0, 0xB0, 0x80));
        _toast.FontSize = 12;
        _toast.HorizontalAlignment = WpfHorizontalAlignment.Center;
        _toast.Margin = new Thickness(0, 4, 0, 0);
        _toast.Visibility = WpfVisibility.Collapsed;

        Background = new SolidColorBrush(Color.FromArgb(0xEB, 0x12, 0x18, 0x21));
        BorderBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x27, 0x33));
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(20);
        Padding = new Thickness(16, 10, 16, 10);
        HorizontalAlignment = WpfHorizontalAlignment.Center;
        VerticalAlignment = WpfVerticalAlignment.Bottom;
        Margin = new Thickness(0, 0, 0, 12);
        AllowDrop = true;
        Drop += OnDrop;
        DragOver += (_, e) =>
        {
            if (e.Data.GetDataPresent(WpfDataFormats.FileDrop) || e.Data.GetDataPresent(WpfDataFormats.StringFormat))
                e.Effects = WpfDragDropEffects.Copy;
            else
                e.Effects = WpfDragDropEffects.None;
            e.Handled = true;
        };

        var stack = new StackPanel { Orientation = WpfOrientation.Vertical };
        stack.Children.Add(_row);
        stack.Children.Add(_toast);
        Child = stack;
    }

    public void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        Visibility = enabled ? WpfVisibility.Visible : WpfVisibility.Collapsed;
    }

    public void Render(PinSetDto set)
    {
        _row.Children.Clear();
        if (!_enabled) return;

        foreach (var pin in set.Pins.OrderBy(p => p.Order))
        {
            var (resolved, missing) = AppLauncher.ResolveTarget(pin);
            pin.Missing = missing;
            _row.Children.Add(BuildPinButton(pin, resolved));
        }

        var addGlyph = UiGlyphs.Icon(UiGlyphs.Add, 20, new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)));
        if (!UiGlyphs.HasGlyphFont())
            addGlyph.Text = "+";
        var addBtn = new WpfButton
        {
            Content = addGlyph,
            Width = 48,
            Height = 48,
            Margin = new Thickness(6, 0, 0, 0),
            Background = new SolidColorBrush(Color.FromRgb(0x1A, 0x22, 0x2C)),
            Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)),
            BorderThickness = new Thickness(0),
            Cursor = WpfCursors.Hand,
            ToolTip = "Add pin"
        };
        DesktopButtonChrome.Apply(addBtn);
        addBtn.Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8));
        addBtn.Click += (_, _) => PickAndPin();

        var addMenu = CreateMenu();
        addMenu.Items.Add(MakeItem(PinDockMenuTheme.ItemLabel("+", "Browse…"), PickAndPin));
        addMenu.Items.Add(MakeItem(PinDockMenuTheme.ItemLabel("*", "Pin current app"), () => RequestPinCurrentApp()));
        addBtn.MouseRightButtonUp += (_, e) =>
        {
            addMenu.PlacementTarget = addBtn;
            addMenu.IsOpen = true;
            e.Handled = true;
        };
        _row.Children.Add(addBtn);
    }

    private FrameworkElement BuildPinButton(PinDto pin, string? resolvedPath)
    {
        var panel = new StackPanel
        {
            Orientation = WpfOrientation.Vertical,
            Width = 72,
            Margin = new Thickness(4, 0, 4, 0),
            Cursor = WpfCursors.Hand,
            Opacity = pin.Missing ? 0.45 : 1.0,
            Tag = pin.Id
        };

        var img = new System.Windows.Controls.Image
        {
            Width = 40,
            Height = 40,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = WpfHorizontalAlignment.Center
        };
        var placeholder = new Border
        {
            Width = 40,
            Height = 40,
            Background = new SolidColorBrush(Color.FromRgb(0x1A, 0x22, 0x2C)),
            CornerRadius = new CornerRadius(8),
            Child = new TextBlock
            {
                Text = (pin.Label.Length > 0 ? pin.Label[0] : '?').ToString().ToUpperInvariant(),
                Foreground = WpfBrushes.White,
                HorizontalAlignment = WpfHorizontalAlignment.Center,
                VerticalAlignment = WpfVerticalAlignment.Center,
                FontSize = 16
            }
        };
        var iconHost = new Grid();
        iconHost.Children.Add(placeholder);
        iconHost.Children.Add(img);
        panel.Children.Add(iconHost);

        panel.Children.Add(new TextBlock
        {
            Text = pin.Missing && string.Equals(pin.Id, "chrome", StringComparison.OrdinalIgnoreCase)
                ? "Chrome (not found)"
                : (pin.Label.Length > 10 ? pin.Label[..10] + "…" : pin.Label),
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)),
            HorizontalAlignment = WpfHorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0)
        });

        var tipText = PinDockTooltipPolicy.TooltipText(pin.Id, pin.Label, pin.Missing);
        if (tipText != null)
            panel.ToolTip = CreatePinTooltip(tipText);

        if (!string.IsNullOrWhiteSpace(resolvedPath))
        {
            _icons.LoadAsync(pin.Id, pin.IconPath ?? resolvedPath, src =>
            {
                if (src != null)
                {
                    img.Source = src;
                    placeholder.Visibility = WpfVisibility.Collapsed;
                }
            }, Dispatcher);
        }

        panel.MouseLeftButtonUp += (_, e) =>
        {
            if (_dragPinId != null) return;
            if (!AppLauncher.Launch(pin, out var err))
                ShowToast(err ?? "Launch failed");
            e.Handled = true;
        };

        panel.MouseRightButtonUp += (_, e) =>
        {
            ShowPinMenu(pin, panel);
            e.Handled = true;
        };

        panel.MouseMove += (_, e) =>
        {
            if (e.LeftButton == MouseButtonState.Pressed && _dragPinId == null)
            {
                _dragPinId = pin.Id;
                try
                {
                    DragDrop.DoDragDrop(panel, pin.Id, WpfDragDropEffects.Move);
                }
                finally
                {
                    _dragPinId = null;
                }
            }
        };

        return panel;
    }

    private void ShowPinMenu(PinDto pin, FrameworkElement anchor)
    {
        var menu = CreateMenu();
        menu.Items.Add(MakeItem(PinDockMenuTheme.ItemLabel(">", "Open"), () =>
        {
            if (!AppLauncher.Launch(pin, out var err))
                ShowToast(err ?? "Launch failed");
        }));
        menu.Items.Add(MakeItem(PinDockMenuTheme.ItemLabel("…", "Open file location"), () =>
        {
            var (path, missing) = AppLauncher.ResolveTarget(pin);
            if (missing || path == null)
            {
                ShowToast("Target not found");
                return;
            }
            try
            {
                if (Directory.Exists(path))
                    AppLauncher.Launch(new PinDto { Kind = "folder", Target = path, Label = pin.Label }, out _);
                else
                    Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            }
            catch (Exception ex) { AppLog.Error("Open file location", ex); }
        }));
        menu.Items.Add(MakeItem(PinDockMenuTheme.ItemLabel("#", "Rename"), async () =>
        {
            var name = Prompt(PinRenameDialogTheme.Title, pin.Label);
            if (string.IsNullOrWhiteSpace(name)) return;
            var set = await _store.PatchAsync(pin.Id, new { label = name.Trim() }).ConfigureAwait(true);
            if (set != null) Render(set);
        }));
        if (pin.Missing)
        {
            menu.Items.Add(MakeItem(PinDockMenuTheme.ItemLabel("?", "Locate…"), async () =>
            {
                var dlg = new WpfOpenFileDialog
                {
                    Filter = "Executables (*.exe)|*.exe|All files (*.*)|*.*",
                    Title = $"Locate {pin.Label}"
                };
                if (dlg.ShowDialog() != true) return;
                var set = await _store.PatchAsync(pin.Id, new { target = dlg.FileName, kind = "exe", missing = false }).ConfigureAwait(true);
                if (set != null) Render(set);
            }));
        }
        menu.Items.Add(new Separator());
        menu.Items.Add(MakeItem(PinDockMenuTheme.ItemLabel("<", "Move left"), async () => await MovePinAsync(pin.Id, -1)));
        menu.Items.Add(MakeItem(PinDockMenuTheme.ItemLabel(">", "Move right"), async () => await MovePinAsync(pin.Id, +1)));
        menu.Items.Add(new Separator());
        menu.Items.Add(MakeItem(PinDockMenuTheme.ItemLabel("x", "Unpin"), async () =>
        {
            var set = await _store.DeleteAsync(pin.Id).ConfigureAwait(true);
            if (set != null) Render(set);
            else ShowToast("Unpin failed (offline?)");
        }));
        menu.PlacementTarget = anchor;
        menu.IsOpen = true;
    }

    private static ContextMenu CreateMenu()
    {
        var menu = new ContextMenu
        {
            Background = MenuSurface,
            Foreground = MenuText,
            BorderBrush = MenuBorder,
            BorderThickness = new Thickness(1),
            FontFamily = MenuLabelFont,
            Padding = new Thickness(4),
            Template = MenuTemplate
        };
        menu.Resources[typeof(MenuItem)] = MenuItemStyle;
        menu.Resources[typeof(Separator)] = MenuSeparatorStyle;
        return menu;
    }

    private static MenuItem MakeItem(string header, Action action)
    {
        var item = new MenuItem
        {
            Header = header,
            FontFamily = MenuLabelFont,
            Foreground = MenuText,
            Background = MenuSurface,
            Style = MenuItemStyle
        };
        item.Click += (_, _) =>
        {
            try { action(); }
            catch (Exception ex) { AppLog.Error($"pin menu {header}", ex); }
        };
        return item;
    }

    private static SolidColorBrush FreezeBrush((byte R, byte G, byte B) rgb)
    {
        var brush = new SolidColorBrush(Color.FromRgb(rgb.R, rgb.G, rgb.B));
        brush.Freeze();
        return brush;
    }

    /// <summary>Normal hover tooltip: hides when the pointer leaves. Not an overlay.</summary>
    private static WpfToolTip CreatePinTooltip(string text)
    {
        return new WpfToolTip
        {
            Content = text,
            Background = TooltipSurface,
            Foreground = TooltipTextBrush,
            BorderBrush = TooltipBorder,
            BorderThickness = new Thickness(1),
            FontFamily = TooltipFont,
            FontSize = 12,
            Padding = new Thickness(8, 4, 8, 4),
            HasDropShadow = false,
            StaysOpen = PinDockTooltipPolicy.StaysOpenAfterPointerLeave,
            Template = TooltipTemplate
        };
    }

    private static ControlTemplate CreateTooltipTemplate()
    {
        var template = new ControlTemplate(typeof(WpfToolTip));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(WpfControl.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(WpfControl.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(WpfControl.BorderThicknessProperty));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(WpfControl.PaddingProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
        border.SetValue(Border.SnapsToDevicePixelsProperty, true);

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.RecognizesAccessKeyProperty, false);
        presenter.SetValue(TextElement.ForegroundProperty, new TemplateBindingExtension(WpfControl.ForegroundProperty));
        presenter.SetValue(TextElement.FontFamilyProperty, new TemplateBindingExtension(WpfControl.FontFamilyProperty));
        presenter.SetValue(TextElement.FontSizeProperty, new TemplateBindingExtension(WpfControl.FontSizeProperty));
        border.AppendChild(presenter);
        template.VisualTree = border;
        return template;
    }

    private static ControlTemplate CreateMenuTemplate()
    {
        var template = new ControlTemplate(typeof(ContextMenu));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(WpfControl.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(WpfControl.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(WpfControl.BorderThicknessProperty));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(WpfControl.PaddingProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        border.SetValue(Border.SnapsToDevicePixelsProperty, true);

        var items = new FrameworkElementFactory(typeof(ItemsPresenter));
        items.SetValue(KeyboardNavigation.DirectionalNavigationProperty, KeyboardNavigationMode.Cycle);
        border.AppendChild(items);
        template.VisualTree = border;
        return template;
    }

    private static Style CreateMenuItemStyle()
    {
        var style = new Style(typeof(MenuItem));
        style.Setters.Add(new Setter(WpfControl.BackgroundProperty, MenuSurface));
        style.Setters.Add(new Setter(WpfControl.ForegroundProperty, MenuText));
        style.Setters.Add(new Setter(WpfControl.FontFamilyProperty, MenuLabelFont));
        style.Setters.Add(new Setter(WpfControl.FontSizeProperty, 13.0));
        style.Setters.Add(new Setter(WpfControl.PaddingProperty, new Thickness(12, 6, 16, 6)));
        style.Setters.Add(new Setter(WpfControl.BorderThicknessProperty, new Thickness(0)));

        var template = new ControlTemplate(typeof(MenuItem));
        var border = new FrameworkElementFactory(typeof(Border), "Bd");
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(WpfControl.BackgroundProperty));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(WpfControl.PaddingProperty));
        border.SetValue(Border.SnapsToDevicePixelsProperty, true);

        var header = new FrameworkElementFactory(typeof(ContentPresenter));
        header.SetValue(ContentPresenter.ContentSourceProperty, "Header");
        header.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
        header.SetValue(FrameworkElement.VerticalAlignmentProperty, WpfVerticalAlignment.Center);
        header.SetValue(TextElement.ForegroundProperty, new TemplateBindingExtension(WpfControl.ForegroundProperty));
        header.SetValue(TextElement.FontFamilyProperty, new TemplateBindingExtension(WpfControl.FontFamilyProperty));
        border.AppendChild(header);
        template.VisualTree = border;

        var hover = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, MenuHover) { TargetName = "Bd" });
        hover.Setters.Add(new Setter(WpfControl.ForegroundProperty, MenuText));
        template.Triggers.Add(hover);

        style.Setters.Add(new Setter(WpfControl.TemplateProperty, template));
        return style;
    }

    private static Style CreateSeparatorStyle()
    {
        var style = new Style(typeof(Separator));
        style.Setters.Add(new Setter(WpfControl.BackgroundProperty, MenuMuted));
        style.Setters.Add(new Setter(WpfControl.MarginProperty, new Thickness(8, 4, 8, 4)));
        style.Setters.Add(new Setter(FrameworkElement.HeightProperty, 1.0));

        var template = new ControlTemplate(typeof(Separator));
        var line = new FrameworkElementFactory(typeof(Border));
        line.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(WpfControl.BackgroundProperty));
        line.SetValue(FrameworkElement.HeightProperty, 1.0);
        line.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(WpfControl.MarginProperty));
        template.VisualTree = line;
        style.Setters.Add(new Setter(WpfControl.TemplateProperty, template));
        return style;
    }

    private async Task MovePinAsync(string id, int delta)
    {
        var set = _store.Current;
        if (set == null) return;
        var ids = set.Pins.OrderBy(p => p.Order).Select(p => p.Id).ToList();
        var idx = ids.IndexOf(id);
        if (idx < 0) return;
        var dest = Math.Clamp(idx + delta, 0, ids.Count - 1);
        if (dest == idx) return;
        ids.RemoveAt(idx);
        ids.Insert(dest, id);
        var updated = await _store.ReorderAsync(ids).ConfigureAwait(true);
        if (updated != null) Render(updated);
    }

    private async void OnDrop(object sender, WpfDragEventArgs e)
    {
        try
        {
            if (e.Data.GetDataPresent(WpfDataFormats.StringFormat))
            {
                var draggedId = e.Data.GetData(WpfDataFormats.StringFormat) as string;
                if (!string.IsNullOrWhiteSpace(draggedId) && _store.Current != null)
                {
                    var ids = _store.Current.Pins.OrderBy(p => p.Order).Select(p => p.Id).ToList();
                    ids.Remove(draggedId!);
                    ids.Add(draggedId!);
                    var updated = await _store.ReorderAsync(ids).ConfigureAwait(true);
                    if (updated != null) Render(updated);
                    return;
                }
            }

            if (!e.Data.GetDataPresent(WpfDataFormats.FileDrop)) return;
            var files = (string[])e.Data.GetData(WpfDataFormats.FileDrop)!;
            foreach (var file in files.Take(8))
                await PinPathAsync(file).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            AppLog.Error("PinDockControl.OnDrop", ex);
            ShowToast("Pin failed");
        }
    }

    private async void PickAndPin()
    {
        try
        {
            var dlg = new WpfOpenFileDialog
            {
                Filter = "Apps & shortcuts (*.exe;*.lnk;*.bat;*.cmd;*.url)|*.exe;*.lnk;*.bat;*.cmd;*.url|All files (*.*)|*.*",
                Title = "Pin an app or file",
                Multiselect = true
            };
            if (dlg.ShowDialog() != true) return;
            foreach (var f in dlg.FileNames.Take(8))
                await PinPathAsync(f).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            AppLog.Error("PickAndPin", ex);
            ShowToast("Pin failed");
        }
    }

    public async Task PinPathAsync(string path)
    {
        path = AppLauncher.Expand(path);
        var kind = "file";
        if (Directory.Exists(path)) kind = "folder";
        else if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) kind = "lnk";
        else if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                 || path.EndsWith(".bat", StringComparison.OrdinalIgnoreCase)
                 || path.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase)) kind = "exe";
        else if (path.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) kind = "url";

        var label = Path.GetFileNameWithoutExtension(path);
        if (string.IsNullOrWhiteSpace(label)) label = Path.GetFileName(path);
        if (Directory.Exists(path)) label = new DirectoryInfo(path).Name;

        var pin = new PinDto
        {
            Id = Guid.NewGuid().ToString("N"),
            Label = label ?? "Pin",
            Kind = kind,
            Target = path,
            AddedBy = "user"
        };
        var set = await _store.AppendAsync(pin).ConfigureAwait(true);
        if (set != null)
        {
            Render(set);
        }
        else
        {
            var local = _store.Current ?? PinStore.BuiltInDefaults();
            pin.Order = local.Pins.Count == 0 ? 0 : local.Pins.Max(p => p.Order) + 1;
            local.Pins.Add(pin);
            local.Revision++;
            Render(local);
            ShowToast("Pinned offline");
        }
    }

    public void RequestPinCurrentApp() => PinCurrentAppRequested?.Invoke();

    private static string? Prompt(string title, string value)
    {
        using var form = new WinFormsForm
        {
            Text = title,
            Width = PinRenameDialogTheme.Width,
            Height = PinRenameDialogTheme.Height,
            FormBorderStyle = WinFormsFormBorderStyle.FixedDialog,
            StartPosition = WinFormsFormStartPosition.CenterScreen,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            TopMost = PinRenameDialogTheme.AllowTopmost,
            WindowState = WinFormsFormWindowState.Normal,
            BackColor = WinColor(PinRenameDialogTheme.FormRgb),
            ForeColor = WinColor(PinRenameDialogTheme.TextRgb)
        };

        var boxHost = new WinFormsPanel
        {
            Left = 12,
            Top = 16,
            Width = 320,
            Height = 24,
            BackColor = WinColor(PinRenameDialogTheme.BorderRgb),
            Padding = new System.Windows.Forms.Padding(1)
        };
        var box = new WinFormsTextBox
        {
            Dock = WinFormsDockStyle.Fill,
            Text = value,
            BorderStyle = WinFormsBorderStyle.None,
            BackColor = WinColor(PinRenameDialogTheme.TextBoxRgb),
            ForeColor = WinColor(PinRenameDialogTheme.TextRgb)
        };
        box.GotFocus += (_, _) => boxHost.BackColor = WinColor(PinRenameDialogTheme.FocusRgb);
        box.LostFocus += (_, _) => boxHost.BackColor = WinColor(PinRenameDialogTheme.BorderRgb);
        boxHost.Controls.Add(box);

        var ok = CreateDialogButton(PinRenameDialogTheme.OkLabel, 160, WinFormsDialogResult.OK);
        var cancel = CreateDialogButton(PinRenameDialogTheme.CancelLabel, 252, WinFormsDialogResult.Cancel);
        form.Controls.Add(boxHost);
        form.Controls.Add(ok);
        form.Controls.Add(cancel);
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        DesktopTitleBarChrome.Attach(form);
        return PinRenameDialogTheme.ResultFromDialog(
            form.ShowDialog() == WinFormsDialogResult.OK,
            box.Text);
    }

    private static WinFormsButton CreateDialogButton(string text, int left, WinFormsDialogResult result)
    {
        var button = new WinFormsButton
        {
            Text = text,
            Left = left,
            Top = 56,
            Width = 80,
            DialogResult = result,
            FlatStyle = WinFormsFlatStyle.Flat,
            BackColor = WinColor(PinRenameDialogTheme.ButtonRgb),
            ForeColor = WinColor(PinRenameDialogTheme.TextRgb),
            UseVisualStyleBackColor = false,
            TabStop = true
        };
        button.FlatAppearance.BorderColor = WinColor(PinRenameDialogTheme.BorderRgb);
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.MouseOverBackColor = WinColor(PinRenameDialogTheme.HoverRgb);
        button.FlatAppearance.MouseDownBackColor = WinColor(PinRenameDialogTheme.PressedRgb);
        button.GotFocus += (_, _) => button.FlatAppearance.BorderColor = WinColor(PinRenameDialogTheme.FocusRgb);
        button.LostFocus += (_, _) => button.FlatAppearance.BorderColor = WinColor(PinRenameDialogTheme.BorderRgb);
        return button;
    }

    private static WinFormsColor WinColor((byte R, byte G, byte B) rgb)
        => WinFormsColor.FromArgb(rgb.R, rgb.G, rgb.B);

    private void ShowToast(string message)
    {
        _toast.Text = message;
        _toast.Visibility = WpfVisibility.Visible;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            _toast.Visibility = WpfVisibility.Collapsed;
        };
        timer.Start();
    }
}
