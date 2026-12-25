using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows.Input;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Services;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Hardware;

namespace PcSensorStudio.App.Settings;

/// <summary>
/// Section « Paramètres » : état de la lecture des capteurs, diagnostic et fréquence d'actualisation.
/// </summary>
public sealed class SettingsViewModel : ObservableObject, IDisposable
{
    private static readonly int[] IntervalChoicesMs = [500, 1000, 2000, 5000];

    private readonly SensorHub _hub;
    private readonly CombinedSensorSource _sensors;
    private readonly SettingsService _settings;
    private readonly StartupRegistration _startup;
    private StartupState _startupState;

    public SettingsViewModel(SensorHub hub, CombinedSensorSource sensors, DriverViewModel driver, SettingsService settings, StartupRegistration startup, AppUpdater updater, Action<string?> changeLanguage)
    {
        _hub = hub;
        _sensors = sensors;
        Driver = driver;
        _settings = settings;
        _startup = startup;
        _startupState = startup.State;
        Update = new UpdateViewModel(updater);

        IntervalOptions = IntervalChoicesMs
            .Select(ms => new IntervalOption(ms, ms == settings.Current.RefreshIntervalMs, OnIntervalSelected))
            .ToList();

        LanguageOptions = L.Languages
            .Select(l => new LanguageOption(l.Code, l.Name, l.Code == settings.Current.Language, changeLanguage))
            .Prepend(new LanguageOption(null, L.T("Celle de Windows"), settings.Current.Language is null, changeLanguage))
            .ToList();

        OpenSettingsFolderCommand = new RelayCommand(() => OpenFolder(Path.GetDirectoryName(_settings.FilePath)));
        OpenLogFolderCommand = new RelayCommand(() => OpenFolder(Path.GetDirectoryName(AppLog.FilePath)));
        OpenLibraryPageCommand = new RelayCommand(OpenLibraryPage);

        _hub.PropertyChanged += OnHubPropertyChanged;
        Refresh();
    }

    /// <summary>Lancement automatique au démarrage de Windows (en arrière-plan).</summary>
    public bool LaunchAtStartup
    {
        get => _startupState == StartupState.Enabled;
        set
        {
            if (value != LaunchAtStartup)
            {
                _startup.SetEnabled(value);
            }

            _startupState = _startup.State;
            OnPropertyChanged(nameof(LaunchAtStartup));
            OnPropertyChanged(nameof(StartupBlockedByWindows));
        }
    }

    /// <summary>Inscrit, mais désactivé dans les Paramètres Windows (Applications de démarrage).</summary>
    public bool StartupBlockedByWindows => _startupState == StartupState.DisabledByWindows;

    public void Dispose()
    {
        _hub.PropertyChanged -= OnHubPropertyChanged;
        Update.Dispose();
        Driver.Dispose();
    }

    private void OnHubPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => Refresh();

    /// <summary>Lecture du processeur, de la carte mère et des ventilateurs avec le pilote PawnIO.</summary>
    public DriverViewModel Driver { get; }

    /// <summary>Mise à jour depuis GitHub.</summary>
    public UpdateViewModel Update { get; }

    /// <summary>Celle de Windows, puis chaque langue sous son propre nom.</summary>
    public IReadOnlyList<LanguageOption> LanguageOptions { get; }

    public IReadOnlyList<IntervalOption> IntervalOptions { get; }

    public ICommand OpenSettingsFolderCommand { get; }

    public ICommand OpenLogFolderCommand { get; }

    /// <summary>Ouvre la page de LibreHardwareMonitor dans le navigateur.</summary>
    public ICommand OpenLibraryPageCommand { get; }

    /// <summary>Bibliothèque qui lit les capteurs, avec sa version. Un nom propre : il ne se traduit pas.</summary>
    public string LibraryName => $"LibreHardwareMonitor {HardwareReader.LibraryVersion}";

    public SourceState State => _hub.Status.State;

    public string StatusMessage => _hub.Status.Message;

    /// <summary>Précision de l'état. Inutile quand HWiNFO donne les capteurs qu'elle dit absents.</summary>
    public string? StatusDetail => _hub.Status.IsLive && _sensors.ExtraStatus is { IsLive: true } ? null : _hub.Status.Detail;

    /// <summary>Ajoute les capteurs de HWiNFO à ceux que l'application lit elle-même.</summary>
    public bool UseHwinfo
    {
        get => _sensors.IsExtraEnabled;
        set
        {
            _sensors.IsExtraEnabled = value;
            _settings.Update(s => s with { UseHwinfo = value });
            Refresh();
        }
    }

    public SourceState? HwinfoState => _sensors.ExtraStatus?.State;

    public string? HwinfoMessage => _sensors.ExtraStatus?.Message;

    public string? HwinfoDetail => _sensors.ExtraStatus?.Detail;

    public string DeviceCount => _hub.Snapshot?.Devices.Count.ToString(CultureInfo.CurrentCulture) ?? "—";

    public string ReadingCount => _hub.Snapshot?.Readings.Count.ToString(CultureInfo.CurrentCulture) ?? "—";

    public string LastUpdate => _hub.Snapshot?.Source.Timestamp is { } time
        ? time.ToLocalTime().ToString("HH:mm:ss", CultureInfo.CurrentCulture)
        : "—";

    public string ReadDuration => _hub.Snapshot?.Source.ReadDuration is { } duration
        ? string.Create(CultureInfo.CurrentCulture, $"{duration.TotalMilliseconds:0} ms")
        : "—";

    public string SettingsFilePath => _settings.FilePath;

    private void Refresh()
    {
        Driver.Refresh();
        OnPropertyChanged(nameof(State));
        OnPropertyChanged(nameof(StatusMessage));
        OnPropertyChanged(nameof(StatusDetail));
        OnPropertyChanged(nameof(UseHwinfo));
        OnPropertyChanged(nameof(HwinfoState));
        OnPropertyChanged(nameof(HwinfoMessage));
        OnPropertyChanged(nameof(HwinfoDetail));
        OnPropertyChanged(nameof(DeviceCount));
        OnPropertyChanged(nameof(ReadingCount));
        OnPropertyChanged(nameof(LastUpdate));
        OnPropertyChanged(nameof(ReadDuration));
    }

    private void OnIntervalSelected(IntervalOption option)
    {
        foreach (var other in IntervalOptions)
        {
            if (!ReferenceEquals(other, option))
            {
                other.IsSelected = false;
            }
        }

        _hub.Interval = TimeSpan.FromMilliseconds(option.Milliseconds);
        _settings.Update(s => s with { RefreshIntervalMs = option.Milliseconds });
    }

    private static void OpenLibraryPage()
    {
        try
        {
            Process.Start(new ProcessStartInfo(HardwareReader.LibraryUrl.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            AppLog.Error("Ouverture de la page de LibreHardwareMonitor impossible.", ex);
        }
    }

    private static void OpenFolder(string? folder)
    {
        if (string.IsNullOrEmpty(folder))
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            AppLog.Error($"Ouverture du dossier impossible : {folder}", ex);
        }
    }
}

/// <summary>Choix de langue (<paramref name="code"/> vide : celle de Windows).</summary>
public sealed class LanguageOption(string? code, string label, bool isSelected, Action<string?> onSelected) : ObservableObject
{
    private bool _isSelected = isSelected;

    public string Label { get; } = label;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value) && value)
            {
                onSelected(code);
            }
        }
    }
}

/// <summary>Choix de fréquence d'actualisation.</summary>
public sealed class IntervalOption : ObservableObject
{
    private readonly Action<IntervalOption> _onSelected;
    private bool _isSelected;

    public IntervalOption(int milliseconds, bool isSelected, Action<IntervalOption> onSelected)
    {
        Milliseconds = milliseconds;
        _isSelected = isSelected;
        _onSelected = onSelected;
        Label = milliseconds < 1000
            ? string.Create(CultureInfo.CurrentCulture, $"{milliseconds / 1000.0:0.#} s")
            : string.Create(CultureInfo.CurrentCulture, $"{milliseconds / 1000} s");
    }

    public int Milliseconds { get; }

    public string Label { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value) && value)
            {
                _onSelected(this);
            }
        }
    }
}
