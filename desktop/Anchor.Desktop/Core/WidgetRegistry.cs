using Anchor.Desktop.Sdk;
using Anchor.Desktop.Widgets;

namespace Anchor.Desktop.Core;

internal sealed class WidgetRegistry
{
    private readonly Dictionary<string, WidgetFactory> _factories = new(StringComparer.OrdinalIgnoreCase);

    public WidgetRegistry()
    {
        Register("clock", () => new ClockWidget());
        Register("today_top3", () => new TodayTop3Widget());
        Register(LayoutWidgetEnsure.TodayScheduleType, () => new TodayScheduleWidget());
        Register(LayoutWidgetEnsure.TodayHabitsType, () => new TodayHabitsWidget());
        Register(LayoutWidgetEnsure.CurrentModeType, () => new CurrentModeWidget());
        Register(LayoutWidgetEnsure.TodayStepsType, () => new TodayStepsWidget());
    }

    public void Register(string type, WidgetFactory factory) => _factories[type] = factory;

    public bool TryCreate(string type, out IWidget? widget)
    {
        widget = null;
        if (!_factories.TryGetValue(type, out var factory)) return false;
        widget = factory();
        return true;
    }

    public bool IsKnown(string type) => _factories.ContainsKey(type);
}
