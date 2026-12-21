using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Widgets;

/// <summary>Contenu du widget de volume : molette, clic sur la barre et icône du son qui apparaît au survol.</summary>
public partial class VolumeView : UserControl
{
    private static readonly Duration Fade = new(TimeSpan.FromMilliseconds(200));

    private readonly WheelSteps _wheel = new();

    public VolumeView()
    {
        InitializeComponent();
        MouseEnter += (_, _) => ShowMuteButton(true);
        MouseLeave += (_, _) => ShowMuteButton(false);
        MouseWheel += OnMouseWheel;
        Track.MouseLeftButtonDown += OnTrackPressed;
        Track.MouseMove += OnTrackMoved;
        Track.MouseLeftButtonUp += (_, _) => Track.ReleaseMouseCapture();
    }

    /// <summary>Le widget règle le son (null en mode édition : la souris sert à le déplacer).</summary>
    private VolumeWidgetViewModel? Active => DataContext is VolumeWidgetViewModel { IsEditMode: false } widget ? widget : null;

    internal void ShowMuteButton(bool show)
    {
        if (show)
        {
            Active?.Volume.Refresh();
        }

        MuteButton.BeginAnimation(OpacityProperty, new DoubleAnimation(show ? 1 : 0, Fade));
    }

    /// <summary>Règle le volume d'après la position du curseur le long de la barre.</summary>
    internal void SetFrom(double x) => Active?.Volume.Set(VolumeLevel.At(x, Bar.ActualWidth));

    private void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Active is not { } widget)
        {
            return;
        }

        if (_wheel.Add(e.Delta) is var steps and not 0)
        {
            widget.Volume.Step(steps);
        }

        e.Handled = true;
    }

    private void OnTrackPressed(object sender, MouseButtonEventArgs e)
    {
        if (Active is null)
        {
            return;
        }

        Track.CaptureMouse();
        SetFrom(e.GetPosition(Bar).X);
        e.Handled = true;
    }

    private void OnTrackMoved(object sender, MouseEventArgs e)
    {
        if (Track.IsMouseCaptured)
        {
            SetFrom(e.GetPosition(Bar).X);
        }
    }

    private void OnMuteClick(object sender, RoutedEventArgs e) => Active?.Volume.ToggleMute();
}
