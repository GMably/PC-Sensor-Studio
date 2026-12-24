using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows.Input;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Services;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.App.Settings;

/// <summary>
/// Section « Paramètres » : état de la connexion HWiNFO, diagnostic et fréquence d'actualisation.
/// </summary>
public sealed class SettingsViewModel : ObservableObject, IDisposable
{
    private static readonly int[] IntervalChoicesMs = [500, 1000, 2000, 5000];

    private readonly SensorHub _hub;
    private readonly SettingsService _settings;
    private readonly StartupRegistration _startup;
    private StartupState _startupState;

    public SettingsViewModel(SensorHub hub, SettingsService settings, StartupRegistration startup, AppUpdater updater, Action<string?> changeLanguage)
    {
        _hub = hub;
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
    }

    private void OnHubPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => Refresh();

    /// <summary>Mise à jour depuis GitHub.</summary>
    public UpdateViewModel Update { get; }

    /// <summary>Celle de Windows, puis chaque langue sous son propre nom.</summary>
    public IReadOnlyList<LanguageOption> LanguageOptions { get; }

    public IReadOnlyList<IntervalOption> IntervalOptions { get; }

    public ICommand OpenSettingsFolderCommand { get; }

    public ICommand OpenLogFolderCommand { get; }

    public SourceState State => _hub.Status.State;

    public string StatusMessage => _hub.Status.Message;

    public string? StatusDetail => _hub.Status.Detail;

    public string InterfaceVersion => _hub.Snapshot?.Source.InterfaceVersion ?? "—";

    public string DeviceCount => _hub.Snapshot?.Devices.Count.ToString(CultureInfo.CurrentCulture) ?? "—";

    public string ReadingCount => _hub.Snapshot?.Readings.Count.ToString(CultureInfo.CurrentCulture) ?? "—";

    public string SourcePollingPeriod => _hub.Snapshot?.Source.SourcePollingPeriod is { } period
        ? string.Create(CultureInfo.CurrentCulture, $"{period.TotalMilliseconds:0} ms")
        : "—";

    public string LastSourceUpdate => _hub.Snapshot?.Source.SourceTimestamp is { } time && time != DateTimeOffset.MinValue
        ? time.ToLocalTime().ToString("HH:mm:ss", CultureInfo.CurrentCulture)
        : "—";

    public string ReadDuration => _hub.Snapshot?.Source.ReadDuration is { } duration
        ? string.Create(CultureInfo.CurrentCulture, $"{duration.TotalMilliseconds:0.00} ms")
        : "—";

    public string SettingsFilePath => _settings.FilePath;

    private void Refresh()
    {
        OnPropertyChanged(nameof(State));
        OnPropertyChanged(nameof(StatusMessage));
        OnPropertyChanged(nameof(StatusDetail));
        OnPropertyChanged(nameof(InterfaceVersion));
        OnPropertyChanged(nameof(DeviceCount));
        OnPropertyChanged(nameof(ReadingCount));
        OnPropertyChanged(nameof(SourcePollingPeriod));
        OnPropertyChanged(nameof(LastSourceUpdate));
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
