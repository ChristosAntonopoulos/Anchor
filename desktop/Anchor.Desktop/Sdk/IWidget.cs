namespace Anchor.Desktop.Sdk;

internal interface IWidget : IAsyncDisposable
{
    WidgetManifest Manifest { get; }
    Task<System.Windows.FrameworkElement> InitializeAsync(IWidgetContext context, CancellationToken ct = default);
    void OnResume();
    void OnSuspend();
}

internal sealed record WidgetManifest(
    string Type,
    string Title,
    string Version,
    (int W, int H) DefaultSize,
    (int W, int H)? MinSize,
    IReadOnlyList<string> DataSources,
    int? DefaultRefreshSec);

internal interface IWidgetContext
{
    string InstanceId { get; }
    System.Text.Json.JsonElement Settings { get; }
    Core.DataHub DataHub { get; }
    Core.MessageBus Bus { get; }
    QuickAddTaskService? QuickAdd { get; }
    HabitCheckOffService? HabitCheck { get; }
    TaskCheckOffService? TaskCheck { get; }
    ScheduleChecklistCheckOffService? ScheduleChecklist { get; }
    Action<string> Log { get; }
    DateTimeOffset Now { get; }
}

internal delegate IWidget WidgetFactory();
