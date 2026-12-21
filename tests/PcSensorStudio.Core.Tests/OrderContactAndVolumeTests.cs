using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Core.Tests;

public class OrderContactAndVolumeTests
{
    private static readonly DateTime Start = new(2026, 12, 21, 14, 0, 0);

    [Fact]
    public void Contact_is_lost_from_the_first_bad_state_until_data_returns()
    {
        var tracker = new ContactTracker();
        tracker.Update(SourceState.Starting, Start);
        Assert.False(tracker.IsLost);

        tracker.Update(SourceState.Connected, Start);
        Assert.False(tracker.IsLost);

        // Séquence observée quand HWiNFO décoche l'option : les données se figent, puis le partage disparaît.
        tracker.Update(SourceState.Stale, Start.AddMinutes(1));
        tracker.Update(SourceState.SharingDisabled, Start.AddMinutes(2));
        Assert.True(tracker.IsLost);
        Assert.Equal(Start.AddMinutes(1), tracker.LostSince);

        tracker.Update(SourceState.Connected, Start.AddMinutes(3));
        Assert.False(tracker.IsLost);
        Assert.Null(tracker.LostSince);

        tracker.Update(SourceState.SourceNotRunning, Start.AddMinutes(4));
        Assert.Equal(Start.AddMinutes(4), tracker.LostSince);
    }

    [Fact]
    public void Without_any_contact_since_launch_there_is_no_time_of_loss()
    {
        var tracker = new ContactTracker();
        tracker.Update(SourceState.SharingDisabled, Start);
        Assert.True(tracker.IsLost);
        Assert.Null(tracker.LostSince);
    }

    [Theory]
    [InlineData(1, 150, 1)]
    [InlineData(1, 200, 1)]
    [InlineData(1, 251, 2)]
    [InlineData(1, 5000, 3)]
    [InlineData(1, 51, 1)]
    [InlineData(1, 49, 0)]
    [InlineData(3, -20, 0)]
    public void Dragged_row_passes_a_neighbour_at_its_middle(int current, double y, int expected)
    {
        (double, double)[] rows = [(0, 100), (100, 100), (200, 100), (300, 100)];
        Assert.Equal(expected, ListOrder.Target(rows, current, y));
    }

    [Theory]
    [InlineData(40, 160)]
    [InlineData(160, 40)]
    public void Rows_of_different_heights_do_not_swap_back_and_forth(double first, double second)
    {
        // Le curseur descend sur la seconde ligne ; une fois l'échange fait, il ne doit pas l'annuler.
        for (var y = 0.0; y < first + second; y++)
        {
            if (ListOrder.Target([(0, first), (first, second)], 0, y) == 1)
            {
                Assert.Equal(1, ListOrder.Target([(0, second), (second, first)], 1, y));
            }
        }
    }

    [Theory]
    [InlineData(0.04, 1, 0.05)]
    [InlineData(0.04, -1, 0.03)]
    [InlineData(0.0449, 1, 0.05)]
    [InlineData(0.99, 5, 1)]
    [InlineData(0.01, -5, 0)]
    public void Each_notch_changes_the_volume_by_one(double level, int steps, double expected) =>
        Assert.Equal(expected, VolumeLevel.Step(level, steps), 6);

    [Theory]
    [InlineData(100, 200, 0.5)]
    [InlineData(-10, 200, 0)]
    [InlineData(250, 200, 1)]
    [InlineData(10, 0, 0)]
    public void Clicking_the_bar_sets_the_level(double x, double width, double expected) =>
        Assert.Equal(expected, VolumeLevel.At(x, width), 6);

    [Fact]
    public void Fractions_of_a_notch_add_up()
    {
        var wheel = new WheelSteps();
        Assert.Equal([0, 0, 0, 1], new[] { 30, 30, 30, 30 }.Select(wheel.Add));
        Assert.Equal(-2, wheel.Add(-240));

        // Changer de sens repart de zéro.
        Assert.Equal(0, wheel.Add(90));
        Assert.Equal(-1, wheel.Add(-120));
    }

    [Fact]
    public void Volume_widget_has_a_size_and_no_sensor()
    {
        var widget = WidgetFactory.Create(WidgetKind.Volume, null).Normalize();
        Assert.Equal((220, 40), (widget.Width, widget.Height));

        var odd = (widget with { Height = null, Width = 1, ClickThrough = true, Items = [WidgetItem.Clock()] }).Normalize();
        Assert.Equal((PanelLayout.MinWidth, PanelLayout.VolumeHeight), (odd.Width, odd.Height));
        Assert.False(odd.ClickThrough);
        Assert.Empty(odd.Items);
    }
}
