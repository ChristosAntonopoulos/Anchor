using Anchor.Desktop.Core;
using Xunit;

namespace Anchor.Desktop.Tests;

public class WidgetPlaceholderTests
{
    [Fact]
    public void Loading_until_first_datahub_callback()
    {
        Assert.Equal(
            "Loading…",
            WidgetPlaceholder.ForBody(
                receivedCallback: false,
                hasData: false,
                offline: false,
                isEmpty: true,
                emptyCopy: "No tasks"));
        Assert.Equal(
            WidgetPlaceholder.Loading,
            WidgetPlaceholder.ForBody(
                receivedCallback: false,
                hasData: true,
                offline: false,
                isEmpty: false,
                emptyCopy: "No schedule blocks"));
    }

    [Fact]
    public void Offline_without_data_uses_unreachable_copy()
    {
        Assert.Equal(
            "Can't reach Anchor",
            WidgetPlaceholder.ForBody(
                receivedCallback: true,
                hasData: false,
                offline: true,
                isEmpty: true,
                emptyCopy: "No habits"));
        Assert.NotEqual(
            "No current block",
            WidgetPlaceholder.ForBody(
                receivedCallback: true,
                hasData: false,
                offline: true,
                isEmpty: true,
                emptyCopy: "No current block"));
    }

    [Fact]
    public void Loaded_empty_keeps_existing_empty_copy()
    {
        Assert.Equal(
            "No focus tasks",
            WidgetPlaceholder.ForBody(
                receivedCallback: true,
                hasData: true,
                offline: false,
                isEmpty: true,
                emptyCopy: "No focus tasks"));
        Assert.Equal(
            "No schedule blocks",
            WidgetPlaceholder.ForBody(
                receivedCallback: true,
                hasData: true,
                offline: false,
                isEmpty: true,
                emptyCopy: "No schedule blocks"));
        Assert.Equal(
            "No habit items",
            WidgetPlaceholder.ForBody(
                receivedCallback: true,
                hasData: true,
                offline: true,
                isEmpty: true,
                emptyCopy: "No habit items"));
    }
}
