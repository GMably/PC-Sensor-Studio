using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Windowing;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Services;

/// <summary>
/// Volume général de Windows, le même que celui de l'icône près de l'horloge. Windows prévient à chaque changement (touches
/// du clavier, autre application) : rien n'est relu en boucle.
/// </summary>
public sealed class SystemVolume : ObservableObject
{
    private static SystemVolume? _shared;

    private readonly IAudioOutput _output;
    private readonly Dispatcher _dispatcher;
    private double _level;
    private bool _isMuted;
    private bool _isAvailable;
    private int _refreshScheduled;

    internal SystemVolume(IAudioOutput output, Dispatcher dispatcher)
    {
        _output = output;
        _dispatcher = dispatcher;
        _output.Changed += OnOutputChanged;
        Refresh();
    }

    /// <summary>Volume partagé par tous les widgets, ouvert au premier qui s'en sert.</summary>
    public static SystemVolume Shared => _shared ??= new SystemVolume(OutputFactory(), Application.Current.Dispatcher);

    /// <summary>Sortie audio utilisée (remplacée pendant les tests, pour ne pas toucher au son du PC).</summary>
    internal static Func<IAudioOutput> OutputFactory { get; set; } = () => new AudioOutput();

    /// <summary>Une sortie audio est disponible.</summary>
    public bool IsAvailable => _isAvailable;

    public bool IsMuted => _isMuted;

    /// <summary>Niveau entre 0 et 1.</summary>
    public double Level => _level;

    public string Text => !_isAvailable ? "Aucune sortie audio"
        : _isMuted ? "Son coupé"
        : string.Create(CultureInfo.CurrentCulture, $"Volume  {VolumeLevel.Percent(_level)}");

    /// <summary>Haut-parleur barré, ou avec plus ou moins d'ondes selon le niveau.</summary>
    public string Glyph => _isMuted ? "\uE74F" : VolumeLevel.Percent(_level) switch
    {
        0 => "\uE992",
        <= 34 => "\uE993",
        <= 67 => "\uE994",
        _ => "\uE995",
    };

    public string MuteText => _isMuted ? "Remettre le son" : "Couper le son";

    /// <summary>Monte ou baisse le volume de quelques points. Monter remet aussi le son s'il est coupé.</summary>
    public void Step(int steps)
    {
        Refresh();
        Set(VolumeLevel.Step(_level, steps), unmute: steps > 0);
    }

    /// <summary>Règle le volume à un niveau précis (0 à 1) et remet le son s'il est coupé.</summary>
    public void Set(double level) => Set(level, unmute: true);

    public void ToggleMute()
    {
        Refresh();
        if (_isAvailable)
        {
            _output.SetMuted(!_isMuted);
            Refresh();
        }
    }

    /// <summary>Relit le volume. Retrouve aussi une sortie audio qui avait disparu.</summary>
    public void Refresh()
    {
        var isAvailable = _output.TryRead(out var level, out var isMuted);
        if (isAvailable != _isAvailable || isMuted != _isMuted || level != _level)
        {
            (_isAvailable, _isMuted, _level) = (isAvailable, isMuted, level);
            OnPropertyChanged(string.Empty);
        }
    }

    /// <summary>Libère la sortie audio à la fermeture de l'application.</summary>
    internal static void Close()
    {
        _shared?._output.Dispose();
        _shared = null;
    }

    private void Set(double level, bool unmute)
    {
        if (!_isAvailable)
        {
            return;
        }

        _output.SetLevel(level);
        if (unmute && _isMuted)
        {
            _output.SetMuted(false);
        }

        Refresh();
    }

    private void OnOutputChanged(object? sender, EventArgs e)
    {
        // Regroupé : tirer le curseur de Windows envoie des dizaines de changements par seconde.
        if (Interlocked.Exchange(ref _refreshScheduled, 1) == 0)
        {
            _dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                Volatile.Write(ref _refreshScheduled, 0);
                Refresh();
            });
        }
    }
}
