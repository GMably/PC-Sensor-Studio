using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using PcSensorStudio.App.Infrastructure;

namespace PcSensorStudio.App.Windowing;

/// <summary>
/// Icône de l'application dans la zone de notification (près de l'horloge).
/// </summary>
/// <remarks>
/// <para>Implémentée directement avec <c>Shell_NotifyIcon</c> (interface version 4) plutôt qu'avec Windows Forms :
/// aucune dépendance supplémentaire, et le menu est un menu WPF qui suit le thème de l'application.</para>
/// <para>Si l'Explorateur Windows redémarre, la zone de notification est recréée vide : l'icône est alors
/// ajoutée de nouveau (message « TaskbarCreated »).</para>
/// </remarks>
internal sealed class TrayIcon : IDisposable
{
    private const uint IconId = 1;
    private const uint CallbackMessage = NativeMethods.WmApp + 1;

    private const uint NimAdd = 0;
    private const uint NimModify = 1;
    private const uint NimDelete = 2;
    private const uint NimSetVersion = 4;
    private const uint NotifyIconVersion4 = 4;

    private const uint NifMessage = 0x01;
    private const uint NifIcon = 0x02;
    private const uint NifTip = 0x04;
    private const uint NifInfo = 0x10;
    private const uint NifShowTip = 0x80;
    private const uint NiifInfo = 0x1;
    private const uint NiifWarning = 0x2;
    private const uint NiifNoSound = 0x10;

    private const int NinSelect = 0x0400;
    private const int NinKeySelect = 0x0401;

    private readonly HwndSource _window;
    private readonly uint _taskbarCreatedMessage;
    private IntPtr _icon;
    private string _toolTip = "PC Sensor Studio";
    private bool _disposed;

    public TrayIcon(Stream iconStream)
    {
        // Fenêtre invisible qui reçoit les clics sur l'icône. Ce n'est pas une fenêtre « message seulement » :
        // celles-ci ne reçoivent pas le message diffusé au redémarrage de l'Explorateur.
        _window = new HwndSource(new HwndSourceParameters("PcSensorStudio.Tray")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0,
            ExtendedWindowStyle = (int)NativeMethods.WsExToolWindow,
        });
        _window.AddHook(WndProc);
        _taskbarCreatedMessage = NativeMethods.RegisterWindowMessage("TaskbarCreated");
        _icon = LoadSmallIcon(iconStream);
        IsCreated = Add();
    }

    /// <summary>Clic gauche (ou Entrée) sur l'icône.</summary>
    public event EventHandler? Activated;

    /// <summary>Crée le menu affiché au clic droit (recréé à chaque ouverture pour refléter l'état actuel).</summary>
    public Func<ContextMenu>? MenuFactory { get; set; }

    /// <summary>Indique si l'icône a pu être ajoutée (faux si la zone de notification n'existe pas).</summary>
    public bool IsCreated { get; private set; }

    /// <summary>Infobulle affichée au survol (127 caractères au plus).</summary>
    public string ToolTip
    {
        get => _toolTip;
        set
        {
            if (_toolTip == value)
            {
                return;
            }

            _toolTip = value;
            var data = CreateData(NifTip | NifShowTip);
            NativeMethods.ShellNotifyIcon(NimModify, ref data);
        }
    }

    /// <summary>
    /// Affiche une notification Windows liée à l'icône (titre : 63 caractères au plus, message : 255).
    /// </summary>
    /// <param name="title">Titre.</param>
    /// <param name="message">Message.</param>
    /// <param name="warning">Icône d'avertissement (sinon : information), avec le son habituel de Windows.</param>
    public void ShowNotification(string title, string message, bool? warning = null)
    {
        var data = CreateData(NifInfo);
        NotifyIconData.Write(data.InfoTitle, title);
        NotifyIconData.Write(data.Info, message);
        data.InfoFlags = warning switch
        {
            true => NiifWarning,
            false => NiifInfo | NiifNoSound,
            null => NiifNoSound,
        };
        NativeMethods.ShellNotifyIcon(NimModify, ref data);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        var data = CreateData(0);
        NativeMethods.ShellNotifyIcon(NimDelete, ref data);
        if (_icon != IntPtr.Zero)
        {
            NativeMethods.DestroyIcon(_icon);
            _icon = IntPtr.Zero;
        }

        _window.RemoveHook(WndProc);
        _window.Dispose();
    }

    private bool Add()
    {
        var data = CreateData(NifMessage | NifIcon | NifTip | NifShowTip);
        if (!NativeMethods.ShellNotifyIcon(NimAdd, ref data))
        {
            AppLog.Info("Zone de notification indisponible : icône non ajoutée.");
            return false;
        }

        data.TimeoutOrVersion = NotifyIconVersion4;
        NativeMethods.ShellNotifyIcon(NimSetVersion, ref data);
        return true;
    }

    private NotifyIconData CreateData(uint flags)
    {
        var data = new NotifyIconData
        {
            Size = Marshal.SizeOf<NotifyIconData>(),
            Hwnd = _window.Handle,
            Id = IconId,
            Flags = flags,
            CallbackMessage = CallbackMessage,
            Icon = _icon,
        };
        NotifyIconData.Write(data.Tip, _toolTip);
        return data;
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == CallbackMessage)
        {
            // Version 4 : l'événement est dans le mot de poids faible de lParam.
            var notification = (int)(lParam.ToInt64() & 0xFFFF);
            switch (notification)
            {
                case NinSelect:
                case NinKeySelect:
                    Activated?.Invoke(this, EventArgs.Empty);
                    break;
                case NativeMethods.WmContextMenu:
                    ShowMenu();
                    break;
            }

            handled = true;
        }
        else if (message == _taskbarCreatedMessage && _taskbarCreatedMessage != 0)
        {
            IsCreated = Add();
        }

        return IntPtr.Zero;
    }

    private void ShowMenu()
    {
        if (MenuFactory?.Invoke() is { } menu)
        {
            MenuHost.Show(menu);
        }
    }
    /// <summary>Charge l'image de l'icône la plus adaptée à la taille des petites icônes (selon l'échelle d'affichage).</summary>
    private static IntPtr LoadSmallIcon(Stream iconStream)
    {
        using var buffer = new MemoryStream();
        iconStream.CopyTo(buffer);
        var bytes = buffer.ToArray();

        var size = NativeMethods.GetSystemMetricsForDpi(NativeMethods.SmCxSmIcon, NativeMethods.GetDpiForSystem());
        if (size <= 0)
        {
            size = 16;
        }

        // En-tête ICO : 6 octets, puis une entrée de 16 octets par image (largeur, hauteur, …, taille, position).
        var count = BitConverter.ToUInt16(bytes, 4);
        var best = -1;
        var bestSize = 0;
        for (var i = 0; i < count; i++)
        {
            var entrySize = bytes[6 + (16 * i)] is var w && w == 0 ? 256 : bytes[6 + (16 * i)];
            var better = best < 0
                || (entrySize >= size && (bestSize < size || entrySize < bestSize))
                || (bestSize < size && entrySize > bestSize);
            if (better)
            {
                best = i;
                bestSize = entrySize;
            }
        }

        if (best < 0)
        {
            return IntPtr.Zero;
        }

        var entry = 6 + (16 * best);
        var length = BitConverter.ToInt32(bytes, entry + 8);
        var offset = BitConverter.ToInt32(bytes, entry + 12);
        var image = bytes.AsSpan(offset, length).ToArray();
        return NativeMethods.CreateIconFromResourceEx(image, (uint)image.Length, true, 0x00030000, size, size, 0);
    }
}
