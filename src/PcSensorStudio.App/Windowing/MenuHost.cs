using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;

namespace PcSensorStudio.App.Windowing;

/// <summary>
/// Affiche un menu contextuel depuis une fenêtre qui ne prend jamais le premier plan (widget, icône près de l'horloge).
/// </summary>
/// <remarks>
/// Un menu WPF a besoin que l'application soit au premier plan : sinon il se referme aussitôt ouvert, ou ne se
/// referme plus quand on clique ailleurs. Une petite fenêtre invisible (hors écran, absente de Alt+Tab) est donc
/// activée le temps que le menu est ouvert. Windows autorise cette activation juste après un clic de l'utilisateur.
/// </remarks>
internal static class MenuHost
{
    private static Window? _host;

    public static void Show(ContextMenu menu)
    {
        var host = _host ??= CreateHost();
        host.Show();
        host.Activate();
        NativeMethods.SetForegroundWindow(new WindowInteropHelper(host).Handle);

        menu.PlacementTarget = host;
        menu.Placement = PlacementMode.MousePoint;
        menu.Closed += (_, _) => host.Hide();
        menu.IsOpen = true;
    }

    private static Window CreateHost()
    {
        var host = new Window
        {
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ShowInTaskbar = false,
            ResizeMode = ResizeMode.NoResize,
            Width = 1,
            Height = 1,
            Left = -32000,
            Top = -32000,
            Title = "PcSensorStudio.Menu",
        };
        host.SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(host).Handle;
            var style = NativeMethods.GetExStyle(handle);
            NativeMethods.SetExStyle(handle, (style | NativeMethods.WsExToolWindow) & ~NativeMethods.WsExAppWindow);
        };
        return host;
    }
}
