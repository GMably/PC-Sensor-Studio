using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Core.Tests;

public class SharingAlertTests
{
    private static List<SharingAlert> Run(params SourceState[] states)
    {
        var tracker = new SharingAlertTracker();
        return states.Select(tracker.Next).ToList();
    }

    [Fact]
    public void Normal_operation_raises_nothing()
    {
        Assert.All(
            Run(SourceState.Starting, SourceState.Connected, SourceState.Connected, SourceState.SourceNotRunning, SourceState.Connected),
            alert => Assert.Equal(SharingAlert.None, alert));
    }

    [Fact]
    public void Sharing_cut_after_twelve_hours_is_announced_once_then_its_return()
    {
        // Séquence observée quand HWiNFO décoche l'option : les données se figent, puis le partage disparaît.
        Assert.Equal(
            [
                SharingAlert.None, SharingAlert.None, SharingAlert.None, SharingAlert.Stopped,
                SharingAlert.None, SharingAlert.None, SharingAlert.None, SharingAlert.Restored, SharingAlert.None,
            ],
            Run(
                SourceState.Starting, SourceState.Connected, SourceState.Stale, SourceState.SharingDisabled,
                SourceState.SharingDisabled, SourceState.Error, SourceState.SharingDisabled, SourceState.Connected, SourceState.Connected));
    }

    [Fact]
    public void Sharing_already_off_at_launch_is_announced()
    {
        Assert.Equal(
            [SharingAlert.None, SharingAlert.Stopped, SharingAlert.Restored],
            Run(SourceState.Starting, SourceState.SharingDisabled, SourceState.Connected));
    }

    [Fact]
    public void Every_new_cut_is_announced()
    {
        Assert.Equal(
            [SharingAlert.Stopped, SharingAlert.Restored, SharingAlert.Stopped, SharingAlert.Restored],
            Run(SourceState.SharingDisabled, SourceState.Connected, SourceState.SharingDisabled, SourceState.Connected));
    }

    [Fact]
    public void Hwinfo_closed_during_a_cut_does_not_cancel_the_return_message()
    {
        Assert.Equal(
            [SharingAlert.Stopped, SharingAlert.None, SharingAlert.None, SharingAlert.Restored],
            Run(SourceState.SharingDisabled, SourceState.SourceNotRunning, SourceState.Starting, SourceState.Connected));
    }
}
