using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace PcSensorStudio.App.Windowing;

/// <summary>
/// Effets de fenêtre fournis par le compositeur de Windows 11 (DWM) : fond Mica, mode sombre, coins arrondis.
/// </summary>
/// <remarks>
/// Les constantes viennent de <c>dwmapi.h</c> (SDK Windows 10.0.26100). Le fond système (Mica) n'existe qu'à partir
/// de Windows 11 22H2 (build 22621) : en dessous, ou si l'appel échoue, la fenêtre garde un fond opaque.
/// </remarks>
internal static partial class WindowEffects
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaSystemBackdropType = 38;
    private const int DwmsbtMainWindow = 2;   // Mica
    private const int DwmwcpRound = 2;
    private const int FrameHeight = 10000;    // Plus haut que n'importe quelle fenêtre

    /// <summary>Active le fond Mica. Retourne <c>false</c> si le système ne le permet pas.</summary>
    public static bool TryEnableMica(Window window, bool dark)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621))
        {
            return false;
        }

        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero || HwndSource.FromHwnd(handle) is not { CompositionTarget: { } target })
        {
            return false;
        }

        // Le contenu WPF doit laisser voir le fond fourni par DWM.
        target.BackgroundColor = Colors.Transparent;
        SetDarkMode(window, dark);

        var corner = DwmwcpRound;
        _ = DwmSetWindowAttribute(handle, DwmwaWindowCornerPreference, ref corner, sizeof(int));

        // Cadre prolongé depuis le bas, sur toute la hauteur : depuis le haut, Windows dessinerait aussi ses boutons.
        var margins = new Margins { Bottom = FrameHeight };
        if (DwmExtendFrameIntoClientArea(handle, ref margins) < 0)
        {
            return false;
        }

        var backdrop = DwmsbtMainWindow;
        return DwmSetWindowAttribute(handle, DwmwaSystemBackdropType, ref backdrop, sizeof(int)) >= 0;
    }

    /// <summary>Place la fenêtre derrière toutes les autres, sans l'activer.</summary>
    public static void SendToBack(Window window) =>
        NativeMethods.SetWindowPos(
            new WindowInteropHelper(window).Handle,
            NativeMethods.HwndBottom,
            0,
            0,
            0,
            0,
            NativeMethods.SwpNoMove | NativeMethods.SwpNoSize | NativeMethods.SwpNoActivate);

    /// <summary>Indique à DWM si la fenêtre est sombre (teinte du fond Mica et du cadre).</summary>
    public static void SetDarkMode(Window window, bool dark)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var value = dark ? 1 : 0;
        _ = DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref value, sizeof(int));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Margins
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins margins);
}
