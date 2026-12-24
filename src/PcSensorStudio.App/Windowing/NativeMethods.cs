using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PcSensorStudio.App.Windowing;

/// <summary>
/// Appels Windows (user32, shell32) utilisés par la zone de notification et les fenêtres de widgets.
/// </summary>
/// <remarks>Constantes et structures reprises de <c>WinUser.h</c> et <c>shellapi.h</c> (SDK Windows 10.0.26100).</remarks>
internal static partial class NativeMethods
{
    public const int GwlExStyle = -20;
    public const long WsExTransparent = 0x00000020;
    public const long WsExTopmost = 0x00000008;
    public const long WsExToolWindow = 0x00000080;
    public const long WsExAppWindow = 0x00040000;
    public const long WsExNoActivate = 0x08000000;

    public const int WmWindowPosChanging = 0x0046;
    public const int WmMoving = 0x0216;
    public const int WmEnterSizeMove = 0x0231;
    public const int WmContextMenu = 0x007B;
    public const int WmMouseActivate = 0x0021;
    public const int WmNcHitTest = 0x0084;
    public const int WmNcMouseMove = 0x00A0;
    public const int WmNcLButtonDown = 0x00A1;
    public const int WmNcLButtonUp = 0x00A2;
    public const int WmNcLButtonDoubleClick = 0x00A3;
    public const int WmNcMouseLeave = 0x02A2;
    public const int HtMaxButton = 9;
    public const int WmApp = 0x8000;
    public const int MaNoActivate = 3;

    public const uint SwpNoSize = 0x0001;
    public const uint SwpNoMove = 0x0002;
    public const uint SwpNoZOrder = 0x0004;
    public const uint SwpNoActivate = 0x0010;
    public const uint SwpNoOwnerZOrder = 0x0200;

    public static readonly IntPtr HwndTop = IntPtr.Zero;
    public static readonly IntPtr HwndBottom = new(1);
    public static readonly IntPtr HwndTopmost = new(-1);
    public static readonly IntPtr HwndNoTopmost = new(-2);

    public const uint MonitorDefaultToNull = 0;
    public const uint MonitorDefaultToNearest = 2;
    public const uint MonitorDefaultToPrimary = 1;
    public const uint MonitorInfoPrimary = 1;

    private const uint EventSystemForeground = 0x0003;
    private const uint WinEventSkipOwnProcess = 0x0002;

    public const int SwHide = 0;
    public const int SwShowNoActivate = 8;

    public const int SmCxSmIcon = 49;
    public const int VkShift = 0x10;

    private const uint GwHwndNext = 2;
    private const uint TmeLeave = 0x00000002;
    private const uint TmeNonClient = 0x00000010;

    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public readonly int Width => Right - Left;

        public readonly int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WindowPos
    {
        public IntPtr Hwnd;
        public IntPtr HwndInsertAfter;
        public int X;
        public int Y;
        public int Cx;
        public int Cy;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrackMouse
    {
        public int Size;
        public uint Flags;
        public IntPtr Hwnd;
        public uint HoverTime;
    }

    public delegate bool MonitorEnumProc(IntPtr monitor, IntPtr hdc, ref Rect rect, IntPtr data);

    public delegate void WinEventProc(IntPtr hook, uint eventId, IntPtr hwnd, int objectId, int childId, uint thread, uint time);

    /// <summary>
    /// Prévient, sur le fil appelant, quand une fenêtre d'un autre programme devient active. L'appelant garde
    /// <paramref name="callback"/> en vie jusqu'à <see cref="UnhookWinEvent"/>.
    /// </summary>
    public static IntPtr WatchForeground(WinEventProc callback) =>
        SetWinEventHook(EventSystemForeground, EventSystemForeground, IntPtr.Zero, callback, 0, 0, WinEventSkipOwnProcess);

    [LibraryImport("user32.dll")]
    private static partial IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEventProc callback, uint process, uint thread, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UnhookWinEvent(IntPtr hook);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindowVisible(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ShowWindow(IntPtr hwnd, int command);

    /// <summary>Demande à Windows de prévenir (WM_NCMOUSELEAVE) quand la souris quitte le cadre de la fenêtre.</summary>
    public static void TrackNonClientLeave(IntPtr hwnd)
    {
        var track = new TrackMouse { Size = Marshal.SizeOf<TrackMouse>(), Flags = TmeLeave | TmeNonClient, Hwnd = hwnd };
        _ = TrackMouseEvent(ref track);
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TrackMouseEvent(ref TrackMouse track);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    public static partial IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    public static partial IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetWindowRect(IntPtr hwnd, out Rect rect);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetTopWindow(IntPtr parent);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetWindow(IntPtr hwnd, uint command);

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string? title);

    [LibraryImport("user32.dll")]
    public static partial short GetKeyState(int key);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetCursorPos(out Point point);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetForegroundWindow(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool AllowSetForegroundWindow(int processId);

    [LibraryImport("user32.dll")]
    public static partial IntPtr MonitorFromRect(ref Rect rect, uint flags);

    [LibraryImport("user32.dll")]
    public static partial IntPtr MonitorFromPoint(Point point, uint flags);

    [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

    [LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial uint RegisterWindowMessage(string name);

    [LibraryImport("user32.dll")]
    public static partial uint GetDpiForSystem();

    [LibraryImport("shcore.dll")]
    private static partial int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);

    [LibraryImport("user32.dll")]
    public static partial int GetSystemMetricsForDpi(int index, uint dpi);

    [LibraryImport("user32.dll")]
    public static partial IntPtr CreateIconFromResourceEx(
        [In] byte[] data,
        uint size,
        [MarshalAs(UnmanagedType.Bool)] bool icon,
        uint version,
        int width,
        int height,
        uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyIcon(IntPtr icon);

    [LibraryImport("shell32.dll", EntryPoint = "Shell_NotifyIconW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ShellNotifyIcon(uint message, ref NotifyIconData data);

    public static long GetExStyle(IntPtr hwnd) => GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();

    public static void SetExStyle(IntPtr hwnd, long style) => SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(style));

    public static bool IsTopmost(IntPtr hwnd) => (GetExStyle(hwnd) & WsExTopmost) != 0;

    /// <summary>
    /// Fenêtre derrière laquelle se placer pour être juste au-dessus de la plus haute des fenêtres
    /// <paramref name="targets"/>. <see cref="HwndTop"/> si seules des fenêtres « au premier plan » la précèdent.
    /// </summary>
    public static IntPtr PlaceAbove(IReadOnlyCollection<IntPtr> targets, IntPtr self)
    {
        var previous = IntPtr.Zero;
        foreach (var hwnd in WindowsFromTop())
        {
            if (targets.Contains(hwnd))
            {
                break;
            }

            if (hwnd != self)
            {
                previous = hwnd;
            }
        }

        return previous == IntPtr.Zero || IsTopmost(previous) ? HwndTop : previous;
    }

    /// <summary>La plus basse des fenêtres <paramref name="targets"/> dans l'ordre d'affichage (zéro : aucune).</summary>
    public static IntPtr Lowest(IReadOnlyCollection<IntPtr> targets)
    {
        var lowest = IntPtr.Zero;
        foreach (var hwnd in WindowsFromTop())
        {
            if (targets.Contains(hwnd))
            {
                lowest = hwnd;
            }
        }

        return lowest;
    }

    /// <summary>Fenêtres de la plus haute à la plus basse.</summary>
    public static IEnumerable<IntPtr> WindowsFromTop()
    {
        // L'ordre peut changer pendant le parcours : la limite évite de tourner en rond.
        var hwnd = GetTopWindow(IntPtr.Zero);
        for (var i = 0; i < 10_000 && hwnd != IntPtr.Zero; i++)
        {
            yield return hwnd;
            hwnd = GetWindow(hwnd, GwHwndNext);
        }
    }

    /// <summary>Barres des tâches de Windows, la principale en premier puis de gauche à droite. Vide pendant un redémarrage de l'Explorateur.</summary>
    public static IReadOnlyList<(IntPtr Handle, PcSensorStudio.Core.Widgets.PixelRect Bounds)> Taskbars()
    {
        var bars = new List<(IntPtr, PcSensorStudio.Core.Widgets.PixelRect)>();
        foreach (var name in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
        {
            for (var bar = FindWindowEx(IntPtr.Zero, IntPtr.Zero, name, null); bar != IntPtr.Zero; bar = FindWindowEx(IntPtr.Zero, bar, name, null))
            {
                if (GetWindowRect(bar, out var rect))
                {
                    bars.Add((bar, new(rect.Left, rect.Top, rect.Right, rect.Bottom)));
                }
            }
        }

        // La principale est la première trouvée ; Windows donne les autres dans l'ordre des fenêtres, qui change.
        return [.. bars.Take(1), .. bars.Skip(1).OrderBy(b => b.Item2.Left).ThenBy(b => b.Item2.Top)];
    }

    /// <summary>Bord gauche de la zone de l'horloge et des icônes dans la barre des tâches principale.</summary>
    public static int? ClockAreaLeft(IntPtr taskbar) =>
        FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null) is var area && area != IntPtr.Zero && GetWindowRect(area, out var rect) ? rect.Left : null;

    /// <summary>Zone de travail (écran sans la barre des tâches) de l'écran principal, en pixels.</summary>
    public static Rect PrimaryWorkArea()
    {
        var monitor = MonitorFromPoint(default, MonitorDefaultToPrimary);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return GetMonitorInfo(monitor, ref info) ? info.Work : new Rect { Right = 1920, Bottom = 1080 };
    }

    /// <summary>Rectangles complets des écrans connectés, en pixels.</summary>
    public static IReadOnlyList<PcSensorStudio.Core.Widgets.PixelRect> MonitorRects() =>
        AllMonitors().Select(m => new PcSensorStudio.Core.Widgets.PixelRect(m.Monitor.Left, m.Monitor.Top, m.Monitor.Right, m.Monitor.Bottom)).ToList();

    /// <summary>Points par pouce d'un écran (96 : échelle d'affichage de 100 %).</summary>
    public static double DpiAt(Rect screen) =>
        GetDpiForMonitor(MonitorFromRect(ref screen, MonitorDefaultToPrimary), 0, out var dpi, out _) == 0 && dpi > 0 ? dpi : 96;

    /// <summary>Tous les écrans connectés : zone complète, zone de travail et écran principal.</summary>
    public static IReadOnlyList<MonitorInfo> AllMonitors()
    {
        var monitors = new List<MonitorInfo>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr handle, IntPtr _, ref Rect _, IntPtr _) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (GetMonitorInfo(handle, ref info))
            {
                monitors.Add(info);
            }

            return true;
        }, IntPtr.Zero);
        return monitors;
    }
}

/// <summary>Texte UTF-16 de longueur fixe (128 caractères), sans code unsafe.</summary>
[InlineArray(128)]
internal struct FixedText128
{
    private ushort _element;
}

/// <summary>Texte UTF-16 de longueur fixe (256 caractères).</summary>
[InlineArray(256)]
internal struct FixedText256
{
    private ushort _element;
}

/// <summary>Texte UTF-16 de longueur fixe (64 caractères).</summary>
[InlineArray(64)]
internal struct FixedText64
{
    private ushort _element;
}

/// <summary>Structure <c>NOTIFYICONDATAW</c> de <c>shellapi.h</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NotifyIconData
{
    public int Size;
    public IntPtr Hwnd;
    public uint Id;
    public uint Flags;
    public uint CallbackMessage;
    public IntPtr Icon;
    public FixedText128 Tip;
    public uint State;
    public uint StateMask;
    public FixedText256 Info;
    public uint TimeoutOrVersion;
    public FixedText64 InfoTitle;
    public uint InfoFlags;
    public Guid Item;
    public IntPtr BalloonIcon;

    /// <summary>Copie un texte dans un champ de longueur fixe, tronqué si nécessaire, terminé par un zéro.</summary>
    public static void Write(Span<ushort> target, string text)
    {
        target.Clear();
        var length = Math.Min(text.Length, target.Length - 1);
        for (var i = 0; i < length; i++)
        {
            target[i] = text[i];
        }
    }
}
