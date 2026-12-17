using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Color = System.Windows.Media.Color;
using Button = System.Windows.Controls.Button;
using Orientation = System.Windows.Controls.Orientation;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;
using Cursors = System.Windows.Input.Cursors;
using Brushes = System.Windows.Media.Brushes;

namespace Anchor.Desktop.Launcher;

internal sealed class PinDockControl : Border
{
    private readonly PinStore _store;
    private readonly IconCache _icons = new();
    private readonly StackPanel _row = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly TextBlock _toast = new()
    {
        Foreground = new SolidColorBrush(Color.FromRgb(0xF0, 0xB0, 0x80)),
        FontSize = 12,
        HorizontalAlignment = HorizontalAlignment.Center,
        Margin = new Thickness(0, 4, 0, 0),
        Visibility = Visibility.Collapsed
    };
    private string? _dragPinId;
    private bool _enabled = true;

    public event Action? PinCurrentAppRequested;

    public PinDockControl(PinStore store)
    {
        _store = store;
        Background = new SolidColorBrush(Color.FromArgb(0xEB, 0x12, 0x18, 0x21));
        BorderBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x27, 0x33));
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(20);
        Padding = new Thickness(16, 10, 16, 10);
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Bottom;
        Margin = new Thickness(0, 0, 0, 12);
        AllowDrop = true;
        Drop += OnDrop;
        DragOver += (_, e) =>
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.StringFormat))
                e.Effects = DragDropEffects.Copy;
            else
                e.Effects = DragDropEffects.None;
            e.Handled = true;
        };

        var stack = new StackPanel { Orientation = Orientation.Vertical };
        stack.Children.Add(_row);
        stack.Children.Add(_toast);
        Child = stack;
    }

    public void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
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

        var addBtn = new Button
        {
            Content = "+",
            Width = 48,
            Height = 48,
            FontSize = 22,
            Margin = new Thickness(6, 0, 0, 0),
            Background = new SolidColorBrush(Color.FromRgb(0x1A, 0x22, 0x2C)),
            Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)),
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = "Add pin"
        };
        addBtn.Click += (_, _) => PickAndPin();
        _row.Children.Add(addBtn);
    }

    private FrameworkElement BuildPinButton(PinDto pin, string? resolvedPath)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Width = 72,
            Margin = new Thickness(4, 0, 4, 0),
            Cursor = Cursors.Hand,
            Opacity = pin.Missing ? 0.45 : 1.0,
            Tag = pin.Id
        };

        var img = new System.Windows.Controls.Image
        {
            Width = 40,
            Height = 40,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center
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
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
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
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0)
        });

        if (!string.IsNullOrWhiteSpace(resolvedPath))
        {
            _icons.LoadAsync(pin.Id, pin.IconPath ?? resolvedPath, src =>
            {
                if (src != null)
                {
                    img.Source = src;
                    placeholder.Visibility = Visibility.Collapsed;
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
                    DragDrop.DoDragDrop(panel, pin.Id, DragDropEffects.Move);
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
        var menu = new ContextMenu();
        menu.Items.Add(MakeItem("Open", () =>
        {
            if (!AppLauncher.Launch(pin, out var err))
                ShowToast(err ?? "Launch failed");
        }));
        menu.Items.Add(MakeItem("Open file location", () =>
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
        menu.Items.Add(MakeItem("Rename", async () =>
        {
            var name = Prompt("Rename pin", pin.Label);
            if (string.IsNullOrWhiteSpace(name)) return;
            var set = await _store.PatchAsync(pin.Id, new { label = name.Trim() }).ConfigureAwait(true);
            if (set != null) Render(set);
        }));
        if (pin.Missing)
        {
            menu.Items.Add(MakeItem("Locate…", async () =>
            {
                var dlg = new OpenFileDialog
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
        menu.Items.Add(MakeItem("Move left", async () => await MovePinAsync(pin.Id, -1)));
        menu.Items.Add(MakeItem("Move right", async () => await MovePinAsync(pin.Id, +1)));
        menu.Items.Add(new Separator());
        menu.Items.Add(MakeItem("Unpin", async () =>
        {
            var set = await _store.DeleteAsync(pin.Id).ConfigureAwait(true);
            if (set != null) Render(set);
            else ShowToast("Unpin failed (offline?)");
        }));
        menu.PlacementTarget = anchor;
        menu.IsOpen = true;
    }

    private static MenuItem MakeItem(string header, Action action)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) =>
        {
            try { action(); }
            catch (Exception ex) { AppLog.Error($"pin menu {header}", ex); }
        };
        return item;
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

    private async void OnDrop(object sender, DragEventArgs e)
    {
        try
        {
            // Reorder via pin id string
            if (e.Data.GetDataPresent(DataFormats.StringFormat))
            {
                var draggedId = e.Data.GetData(DataFormats.StringFormat) as string;
                if (!string.IsNullOrWhiteSpace(draggedId) && _store.Current != null)
                {
                    // Drop at end for simplicity when reordering via drag
                    var ids = _store.Current.Pins.OrderBy(p => p.Order).Select(p => p.Id).ToList();
                    ids.Remove(draggedId!);
                    ids.Add(draggedId!);
                    var updated = await _store.ReorderAsync(ids).ConfigureAwait(true);
                    if (updated != null) Render(updated);
                    return;
                }
            }

            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            var files = (string[])e.Data.GetData(DataFormats.FileDrop)!;
            foreach (var file in files.Take(8))
            {
                await PinPathAsync(file).ConfigureAwait(true);
            }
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
            var dlg = new OpenFileDialog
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
            // Also keep local cache if server offline path already handled in store
            Render(set);
        }
        else
        {
            // Offline append into current set + cache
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
        // Simple WinForms prompt — avoids focus-stealing WPF dialogs on the desktop layer.
        using var form = new Form
        {
            Text = title,
            Width = 360,
            Height = 140,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterScreen,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false
        };
        var box = new TextBox { Left = 12, Top = 16, Width = 320, Text = value };
        var ok = new System.Windows.Forms.Button { Text = "OK", Left = 160, Top = 56, DialogResult = DialogResult.OK, Width = 80 };
        var cancel = new System.Windows.Forms.Button { Text = "Cancel", Left = 252, Top = 56, DialogResult = DialogResult.Cancel, Width = 80 };
        form.Controls.Add(box);
        form.Controls.Add(ok);
        form.Controls.Add(cancel);
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        return form.ShowDialog() == DialogResult.OK ? box.Text : null;
    }

    private void ShowToast(string message)
    {
        _toast.Text = message;
        _toast.Visibility = Visibility.Visible;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            _toast.Visibility = Visibility.Collapsed;
        };
        timer.Start();
    }
}
