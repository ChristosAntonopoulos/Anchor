using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Button = System.Windows.Controls.Button;
using Anchor.Desktop.Core;
using Anchor.Desktop.Sdk;

namespace Anchor.Desktop.Host;

/// <summary>Error-bounded host around one widget instance.</summary>
internal sealed class WidgetHostControl : Border
{
    private readonly WidgetRegistry _registry;
    private readonly DataHub _dataHub;
    private readonly MessageBus _bus;
    private readonly QuickAddTaskService? _quickAdd;
    private readonly HabitCheckOffService? _habitCheck;
    private readonly TaskCheckOffService? _taskCheck;
    private readonly ScheduleChecklistCheckOffService? _scheduleChecklist;
    private IWidget? _widget;
    private int _failures;
    private bool _disabled;
    private string _instanceId = "";
    private string _type = "";
    private JsonElement _settings;

    public WidgetHostControl(
        WidgetRegistry registry,
        DataHub dataHub,
        MessageBus bus,
        QuickAddTaskService? quickAdd = null,
        HabitCheckOffService? habitCheck = null,
        TaskCheckOffService? taskCheck = null,
        ScheduleChecklistCheckOffService? scheduleChecklist = null)
    {
        _registry = registry;
        _dataHub = dataHub;
        _bus = bus;
        _quickAdd = quickAdd;
        _habitCheck = habitCheck;
        _taskCheck = taskCheck;
        _scheduleChecklist = scheduleChecklist;
        Background = new SolidColorBrush(Color.FromRgb(0x15, 0x1B, 0x24));
        CornerRadius = new CornerRadius(12);
        Padding = new Thickness(0);
        ClipToBounds = true;
    }

    public async Task BindAsync(string instanceId, string type, JsonElement settings, CancellationToken ct = default)
    {
        _instanceId = instanceId;
        _type = type;
        _settings = settings.ValueKind == JsonValueKind.Undefined ? default : settings.Clone();
        await ReloadAsync(ct).ConfigureAwait(true);
    }

    public void Suspend() => Safe(() => _widget?.OnSuspend());
    public void Resume() => Safe(() => _widget?.OnResume());

    private async Task ReloadAsync(CancellationToken ct = default)
    {
        if (_disabled)
        {
            Child = ErrorTile("Disabled after repeated failures", retry: false);
            return;
        }

        if (!_registry.IsKnown(_type))
        {
            Child = ErrorTile($"Unsupported widget: {_type}", retry: false);
            return;
        }

        try
        {
            if (_widget != null)
                await _widget.DisposeAsync().ConfigureAwait(true);
            if (!_registry.TryCreate(_type, out var widget) || widget == null)
            {
                Child = ErrorTile($"Unsupported widget: {_type}", retry: false);
                return;
            }

            _widget = widget;
            var ctx = new WidgetContext(_instanceId, _settings, _dataHub, _bus, _quickAdd, _habitCheck, _taskCheck, _scheduleChecklist, msg => AppLog.Info($"[{_instanceId}] {msg}"));
            var view = await _widget.InitializeAsync(ctx, ct).ConfigureAwait(true);
            Child = view;
            _failures = 0;
        }
        catch (Exception ex)
        {
            AppLog.Error($"WidgetHost {_instanceId}/{_type} load", ex);
            _failures++;
            if (_failures >= 3) _disabled = true;
            Child = ErrorTile(ex.Message, retry: !_disabled);
        }
    }

    private UIElement ErrorTile(string message, bool retry)
    {
        var panel = new StackPanel { Margin = new Thickness(16), VerticalAlignment = VerticalAlignment.Center };
        panel.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(message) ? "Widget error" : message,
            Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7)),
            TextWrapping = TextWrapping.Wrap
        });
        if (retry)
        {
            var btn = new Button { Content = "Retry", Margin = new Thickness(0, 12, 0, 0), Padding = new Thickness(12, 6, 12, 6) };
            DesktopButtonChrome.Apply(btn);
            btn.Click += async (_, _) =>
            {
                try { await ReloadAsync(); }
                catch (Exception ex) { AppLog.Error("widget retry", ex); }
            };
            panel.Children.Add(btn);
        }
        return panel;
    }

    private void Safe(Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            AppLog.Error($"WidgetHost {_instanceId}", ex);
            _failures++;
            if (_failures >= 3)
            {
                _disabled = true;
                Dispatcher.Invoke(() => Child = ErrorTile("Disabled after repeated failures", retry: false));
            }
            else
            {
                Dispatcher.Invoke(() => Child = ErrorTile(ex.Message, retry: true));
            }
        }
    }

    public async Task DisposeWidgetAsync()
    {
        if (_widget != null)
        {
            await _widget.DisposeAsync().ConfigureAwait(true);
            _widget = null;
        }
    }

    private sealed class WidgetContext(
        string instanceId,
        JsonElement settings,
        DataHub dataHub,
        MessageBus bus,
        QuickAddTaskService? quickAdd,
        HabitCheckOffService? habitCheck,
        TaskCheckOffService? taskCheck,
        ScheduleChecklistCheckOffService? scheduleChecklist,
        Action<string> log) : IWidgetContext
    {
        public string InstanceId { get; } = instanceId;
        public JsonElement Settings { get; } = settings;
        public DataHub DataHub { get; } = dataHub;
        public MessageBus Bus { get; } = bus;
        public QuickAddTaskService? QuickAdd { get; } = quickAdd;
        public HabitCheckOffService? HabitCheck { get; } = habitCheck;
        public TaskCheckOffService? TaskCheck { get; } = taskCheck;
        public ScheduleChecklistCheckOffService? ScheduleChecklist { get; } = scheduleChecklist;
        public Action<string> Log { get; } = log;
        public DateTimeOffset Now => DateTimeOffset.Now;
    }
}
