using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using PcSensorStudio.App.Windowing;

namespace PcSensorStudio.App.Shell;

/// <summary>
/// Boutons Réduire, Agrandir et Fermer de la fenêtre principale, aux couleurs du thème.
/// </summary>
/// <remarks>
/// Ceux de Windows sont dessinés sous le contenu de la fenêtre : la teinte du thème les rendait presque invisibles.
/// Le bouton Agrandir est signalé à Windows (HTMAXBUTTON), qui propose alors les dispositions d'ancrage à son survol ;
/// en échange, WPF ne reçoit plus la souris sur ce bouton : son survol et son clic sont gérés ici.
/// </remarks>
public partial class CaptionButtons : UserControl
{
    private const string Hover = "Hover";
    private const string Pressed = "Pressed";

    private Window? _window;
    private HwndSource? _source;

    public CaptionButtons()
    {
        InitializeComponent();
        Loaded += (_, _) => Attach();
        Unloaded += (_, _) => Detach();
    }

    private void Attach()
    {
        Detach();
        _window = Window.GetWindow(this);
        if (_window is null)
        {
            return;
        }

        _window.StateChanged += OnWindowStateChanged;
        L.Changed += OnWindowStateChanged;
        _source = PresentationSource.FromVisual(_window) as HwndSource;
        _source?.AddHook(OnMessage);
        ShowWindowState();
    }

    private void Detach()
    {
        if (_window is not null)
        {
            _window.StateChanged -= OnWindowStateChanged;
        }

        L.Changed -= OnWindowStateChanged;
        _source?.RemoveHook(OnMessage);
        (_window, _source) = (null, null);
    }

    private void OnWindowStateChanged(object? sender, EventArgs e) => ShowWindowState();

    private void ShowWindowState()
    {
        var maximized = _window?.WindowState == WindowState.Maximized;
        MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
        AutomationProperties.SetName(MaximizeButton, maximized ? L.T("Rétablir") : L.T("Agrandir"));
        MaximizeButton.Tag = null;
    }

    private void OnMinimize(object sender, RoutedEventArgs e)
    {
        if (_window is not null)
        {
            SystemCommands.MinimizeWindow(_window);
        }
    }

    private void OnMaximizeOrRestore(object sender, RoutedEventArgs e) => MaximizeOrRestore();

    private void OnClose(object sender, RoutedEventArgs e)
    {
        if (_window is not null)
        {
            SystemCommands.CloseWindow(_window);
        }
    }

    private void MaximizeOrRestore()
    {
        if (_window?.WindowState == WindowState.Maximized)
        {
            SystemCommands.RestoreWindow(_window);
        }
        else if (_window is not null)
        {
            SystemCommands.MaximizeWindow(_window);
        }
    }

    private IntPtr OnMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (message)
        {
            case NativeMethods.WmNcHitTest:
                if (IsOverMaximize(lParam))
                {
                    handled = true;
                    return NativeMethods.HtMaxButton;
                }

                MaximizeButton.Tag = null;
                break;

            case NativeMethods.WmNcMouseMove when wParam == NativeMethods.HtMaxButton:
                if (MaximizeButton.Tag is null)
                {
                    MaximizeButton.Tag = Hover;
                    NativeMethods.TrackNonClientLeave(hwnd);
                }

                break;

            case NativeMethods.WmNcMouseLeave:
                MaximizeButton.Tag = null;
                break;

            // Sans cela, Windows dessinerait ses anciens boutons pendant le clic.
            case NativeMethods.WmNcLButtonDown or NativeMethods.WmNcLButtonDoubleClick when wParam == NativeMethods.HtMaxButton:
                MaximizeButton.Tag = Pressed;
                handled = true;
                break;

            case NativeMethods.WmNcLButtonUp when wParam == NativeMethods.HtMaxButton:
                handled = true;
                if (MaximizeButton.Tag is Pressed)
                {
                    MaximizeButton.Tag = null;
                    MaximizeOrRestore();
                }

                break;
        }

        return IntPtr.Zero;
    }

    /// <summary>Le point de l'écran (deux entiers signés de 16 bits) est sur le bouton Agrandir.</summary>
    private bool IsOverMaximize(IntPtr position)
    {
        if (!MaximizeButton.IsVisible || PresentationSource.FromVisual(MaximizeButton) is null)
        {
            return false;
        }

        var packed = (int)(long)position;
        var point = MaximizeButton.PointFromScreen(new Point((short)packed, (short)(packed >> 16)));
        return point.X >= 0 && point.Y >= 0 && point.X < MaximizeButton.ActualWidth && point.Y < MaximizeButton.ActualHeight;
    }
}
