using System.Drawing;
using WattWatch.UI;

namespace WattWatch.Tests;

public class WidgetPlacementTests
{
    private static readonly Size Widget = new(60, 200);
    private static readonly MonitorArea Side = new("side", new Rectangle(-1080, -304, 1080, 1920));
    private static readonly MonitorArea Main = new("main", new Rectangle(0, 0, 2560, 1440));

    private static Point? Place(Point saved, MonitorArea savedOn, params MonitorArea[] now)
    {
        var m = WidgetMonitor.From(savedOn);
        return WidgetPlacement.FindHome(m, now) is { } home ? WidgetPlacement.Locate(saved, m, home.Bounds, Widget) : null;
    }

    [Fact]
    public void Other_monitor_changes_resolution_and_shifts_layout()
    {
        var now = Side with { Bounds = new Rectangle(-1080, -207, 1080, 1920) };
        Assert.Equal(new Point(-1000, 193), Place(new Point(-1000, 96), Side, Main, now));
    }

    [Fact]
    public void Another_monitor_taking_over_the_old_coordinates_does_not_attract_widget()
    {
        var right = new MonitorArea("right", new Rectangle(2560, 0, 1920, 1080));
        var third = new MonitorArea("third", new Rectangle(2560, 0, 1920, 1080));
        var moved = right with { Bounds = new Rectangle(4480, 0, 1920, 1080) };
        Assert.Equal(new Point(4580, 50), Place(new Point(2660, 50), right, Main, third, moved));
    }

    [Fact]
    public void Own_resolution_change_keeps_edges_and_returns_exactly()
    {
        var small = Main with { Bounds = new Rectangle(0, 0, 1920, 1080) };
        var corner = new Point(2560 - 60, 1440 - 200);
        Assert.Equal(new Point(1920 - 60, 1080 - 200), Place(corner, Main, small));
        Assert.Equal(corner, Place(corner, Main, Main));
        Assert.Equal(new Point(0, 0), Place(new Point(0, 0), Main, small));
    }

    [Fact]
    public void Disconnected_monitor_is_not_replaced_by_a_different_one() =>
        Assert.Null(Place(new Point(-1000, 96), Side, Main));

    [Fact]
    public void Same_area_with_new_id_is_the_same_monitor() =>
        Assert.Equal(new Point(-1000, 96), Place(new Point(-1000, 96), Side, Main, Side with { Id = "side-other-port" }));

    [Fact]
    public void Bigger_widget_stays_on_screen() =>
        Assert.Equal(new Point(2500, 1240), Place(new Point(2550, 1430), Main, Main));

    [Fact]
    public void Old_settings_pick_monitor_with_most_of_the_widget()
    {
        Assert.Equal(Side, WidgetPlacement.MostlyOn(new Rectangle(-50, 100, 60, 200), [Main, Side]));
        Assert.Null(WidgetPlacement.MostlyOn(new Rectangle(9000, 0, 60, 200), [Main, Side]));
    }
}
