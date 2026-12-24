using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Presentation;
using PcSensorStudio.App.Services;
using PcSensorStudio.App.Widgets;
using PcSensorStudio.Core.Configuration;
using PcSensorStudio.Core.Profiles;
using PcSensorStudio.Storage;

namespace PcSensorStudio.App.Profiles;

/// <summary>
/// Section « Profils » : enregistrer la disposition actuelle, appliquer un profil (personnel ou prêt à l'emploi),
/// exporter et importer des profils pour les partager entre plusieurs PC.
/// </summary>
public sealed class ProfilesViewModel : ObservableObject, IDisposable
{
    private static string FileFilter => L.T("Profil PC Sensor Studio") + " (*.json)|*.json";

    private readonly WidgetManager _widgets;
    private readonly SensorHub _hub;
    private readonly ThemeManager _themes;
    private readonly SettingsService _settings;
    private readonly JsonProfileStore _store;
    private string _newProfileName = string.Empty;
    private bool _includeTheme = true;
    private string? _message;
    private bool _messageIsError;
    private bool _templatesFromLiveData;

    public ProfilesViewModel(WidgetManager widgets, SensorHub hub, ThemeManager themes, SettingsService settings, JsonProfileStore store)
    {
        _widgets = widgets;
        _hub = hub;
        _themes = themes;
        _settings = settings;
        _store = store;

        SaveCommand = new RelayCommand(Save);
        ImportCommand = new RelayCommand(Import);
        OpenFolderCommand = new RelayCommand(OpenFolder);

        _hub.SnapshotUpdated += OnSnapshotUpdated;
        _widgets.WidgetsChanged += OnWidgetsChanged;
        RebuildTemplates();
        Reload();
    }

    public ObservableCollection<ProfileEntry> Profiles { get; } = [];

    public ObservableCollection<TemplateEntry> Templates { get; } = [];

    public bool HasProfiles => Profiles.Count > 0;

    public string CurrentSummary => L.T(
        "Disposition actuelle : {0}, {1}.",
        WidgetCountText(_widgets.Widgets.Count),
        ThemeText(_themes.Current, _themes.Custom));

    public string NewProfileName
    {
        get => _newProfileName;
        set => SetProperty(ref _newProfileName, value ?? string.Empty);
    }

    /// <summary>Enregistrer aussi le thème de l'application dans le profil.</summary>
    public bool IncludeTheme
    {
        get => _includeTheme;
        set => SetProperty(ref _includeTheme, value);
    }

    public string? Message
    {
        get => _message;
        private set => SetProperty(ref _message, value);
    }

    public bool MessageIsError
    {
        get => _messageIsError;
        private set => SetProperty(ref _messageIsError, value);
    }

    public ICommand SaveCommand { get; }

    public ICommand ImportCommand { get; }

    public ICommand OpenFolderCommand { get; }

    public void Dispose()
    {
        _hub.SnapshotUpdated -= OnSnapshotUpdated;
        _widgets.WidgetsChanged -= OnWidgetsChanged;
    }

    internal static string ThemeText(AppTheme theme, CustomTheme? custom) =>
        custom is not null ? L.T("thème « {0} »", custom.Name) : theme == AppTheme.Light ? L.T("thème clair") : L.T("thème sombre");

    internal static string WidgetCountText(int count) => count switch
    {
        0 => L.T("aucun widget"),
        1 => L.T("1 widget"),
        _ => L.T("{0} widgets", count),
    };

    internal async void Apply(WidgetProfile profile, string? fileName)
    {
        if (!await AppDialog.ConfirmAsync(
            L.T("Appliquer le profil « {0} » ?", profile.Name),
            L.T(
                "Vos widgets actuels seront remplacés par ceux du profil ({0}). Pour les garder, enregistrez-les d'abord comme profil.",
                WidgetCountText(profile.Widgets.Count)),
            L.T("Appliquer")))
        {
            return;
        }

        _widgets.ReplaceAll(profile.InstantiateWidgets());
        if (profile.CustomTheme is { } custom)
        {
            // Thème déjà présent, peut-être retouché depuis : la version de l'utilisateur est gardée.
            var wanted = _settings.Current.CustomThemes.FirstOrDefault(t => t.Id == custom.Id) ?? custom;
            _settings.Update(s => s.WithTheme(wanted));
            _themes.Apply(_settings.Current);
        }
        else if (profile.Theme is { } theme && (theme != _themes.Current || _themes.Custom is not null))
        {
            _settings.Update(s => s.WithTheme(theme));
            _themes.Apply(theme);
        }

        _settings.Update(s => s with { ActiveProfile = fileName });
        AppLog.Info($"Profil appliqué : {profile.Name}.");
        Show(L.T("Profil « {0} » appliqué.", profile.Name));
        Reload();
    }

    internal async void Overwrite(StoredProfile stored)
    {
        if (!await AppDialog.ConfirmAsync(
            L.T("Remplacer le profil « {0} » ?", stored.Profile.Name),
            L.T("Son contenu sera remplacé par la disposition actuelle ({0}).", WidgetCountText(_widgets.Widgets.Count)),
            L.T("Remplacer")))
        {
            return;
        }

        Try(() =>
        {
            var profile = stored.Profile with
            {
                UpdatedAt = DateTimeOffset.Now,
                Theme = stored.Profile.Theme is null ? null : _themes.Current,
                CustomTheme = stored.Profile.Theme is null ? null : _themes.Custom,
                Language = L.Current,
                Widgets = _widgets.Snapshot(),
            };
            _store.Save(profile, stored.FilePath);
            _settings.Update(s => s with { ActiveProfile = stored.FileName });
            Show(L.T("Profil « {0} » mis à jour.", profile.Name));
        });
        Reload();
    }

    internal void Export(WidgetProfile profile)
    {
        var dialog = new SaveFileDialog
        {
            Title = L.T("Exporter le profil"),
            Filter = FileFilter,
            FileName = SafeFileName(profile.Name) + ".json",
            AddExtension = true,
            OverwritePrompt = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dialog.ShowDialog(Application.Current.MainWindow) == true)
        {
            Try(() =>
            {
                JsonProfileStore.Export(profile, dialog.FileName);
                Show(L.T("Profil exporté : {0}", dialog.FileName));
            });
        }
    }

    internal async void Delete(StoredProfile stored)
    {
        if (!await AppDialog.ConfirmAsync(
            L.T("Supprimer le profil « {0} » ?", stored.Profile.Name),
            L.T("Vos widgets actuels ne sont pas modifiés."),
            L.T("Supprimer"),
            isDanger: true))
        {
            return;
        }

        Try(() =>
        {
            _store.Delete(stored);
            if (string.Equals(_settings.Current.ActiveProfile, stored.FileName, StringComparison.OrdinalIgnoreCase))
            {
                _settings.Update(s => s with { ActiveProfile = null });
            }

            Show(L.T("Profil « {0} » supprimé.", stored.Profile.Name));
        });
        Reload();
    }

    private static string SafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
        return safe.Length == 0 ? "profil" : safe;
    }

    private void Save()
    {
        var name = Core.Widgets.WidgetDefinition.CleanText(_newProfileName);
        if (name is null)
        {
            Show(L.T("Donnez un nom au profil (par exemple « Jeux » ou « Travail »)."), isError: true);
            return;
        }

        Try(() =>
        {
            var now = DateTimeOffset.Now;
            var stored = _store.Save(new WidgetProfile
            {
                Name = name,
                CreatedAt = now,
                UpdatedAt = now,
                Theme = _includeTheme ? _themes.Current : null,
                CustomTheme = _includeTheme ? _themes.Custom : null,
                Language = L.Current,
                Widgets = _widgets.Snapshot(),
            });
            _settings.Update(s => s with { ActiveProfile = stored.FileName });
            NewProfileName = string.Empty;
            Show(L.T("Profil « {0} » enregistré ({1}).", name, WidgetCountText(stored.Profile.Widgets.Count)));
        });
        Reload();
    }

    private void Import()
    {
        var dialog = new OpenFileDialog
        {
            Title = L.T("Importer un profil"),
            Filter = FileFilter,
            CheckFileExists = true,
            Multiselect = false,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dialog.ShowDialog(Application.Current.MainWindow) != true)
        {
            return;
        }

        try
        {
            var stored = _store.Import(dialog.FileName);
            Show(L.T("Profil « {0} » importé ({1}). Cliquez sur « Appliquer » pour l'utiliser.", stored.Profile.Name, WidgetCountText(stored.Profile.Widgets.Count)));
        }
        catch (ProfileImportException ex)
        {
            Show(L.T("Import impossible : {0}", ex.Message), isError: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Show(L.T("Import impossible : {0}", ex.Message), isError: true);
        }

        Reload();
    }

    private void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(_store.Directory);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(_store.Directory) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Show(L.T("Ouverture du dossier impossible : {0}", ex.Message), isError: true);
        }
    }

    private void Reload()
    {
        var active = _settings.Current.ActiveProfile;
        Profiles.Clear();
        foreach (var stored in _store.List())
        {
            Profiles.Add(new ProfileEntry(stored, this, string.Equals(stored.FileName, active, StringComparison.OrdinalIgnoreCase)));
        }

        foreach (var problem in _store.LastListProblems)
        {
            AppLog.Error($"Profil ignoré : {problem}");
        }

        OnPropertyChanged(nameof(HasProfiles));
        OnPropertyChanged(nameof(CurrentSummary));
    }

    private void RebuildTemplates()
    {
        _templatesFromLiveData = _hub.Snapshot is not null;
        Templates.Clear();
        foreach (var profile in ProfileTemplates.Create(_hub.Snapshot))
        {
            Templates.Add(new TemplateEntry(profile, this));
        }
    }

    private void OnSnapshotUpdated(object? sender, EventArgs e)
    {
        // Les profils prêts à l'emploi sont composés d'après les capteurs détectés : on les recompose
        // dès que HWiNFO fournit ses premières données.
        if (!_templatesFromLiveData && _hub.Snapshot is not null)
        {
            RebuildTemplates();
        }
    }

    private void OnWidgetsChanged(object? sender, EventArgs e) => OnPropertyChanged(nameof(CurrentSummary));

    private void Show(string message, bool isError = false)
    {
        MessageIsError = isError;
        Message = message;
    }

    private void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Error("Opération sur un profil impossible.", ex);
            Show(L.T("Opération impossible : {0}", ex.Message), isError: true);
        }
    }
}

/// <summary>Profil enregistré, dans la liste.</summary>
public sealed class ProfileEntry
{
    public ProfileEntry(StoredProfile stored, ProfilesViewModel owner, bool isActive)
    {
        Stored = stored;
        IsActive = isActive;
        ApplyCommand = new RelayCommand(() => owner.Apply(stored.Profile, stored.FileName));
        OverwriteCommand = new RelayCommand(() => owner.Overwrite(stored));
        ExportCommand = new RelayCommand(() => owner.Export(stored.Profile));
        DeleteCommand = new RelayCommand(() => owner.Delete(stored));
    }

    public StoredProfile Stored { get; }

    public string Name => Stored.Profile.Name;

    public bool IsActive { get; }

    public string Summary
    {
        get
        {
            var profile = Stored.Profile;
            var parts = new List<string> { ProfilesViewModel.WidgetCountText(profile.Widgets.Count) };
            if (profile.Theme is { } theme)
            {
                parts.Add(ProfilesViewModel.ThemeText(theme, profile.CustomTheme));
            }

            if (profile.UpdatedAt != default)
            {
                parts.Add(L.T("modifié le {0}", profile.UpdatedAt.LocalDateTime.ToString(L.T("d MMMM yyyy à HH:mm"), L.Culture)));
            }

            return string.Join(" · ", parts);
        }
    }

    public ICommand ApplyCommand { get; }

    public ICommand OverwriteCommand { get; }

    public ICommand ExportCommand { get; }

    public ICommand DeleteCommand { get; }
}

/// <summary>Profil prêt à l'emploi.</summary>
public sealed class TemplateEntry(WidgetProfile profile, ProfilesViewModel owner)
{
    public string Name => profile.Name;

    public string Description => profile.Description ?? string.Empty;

    public string Summary => ProfilesViewModel.WidgetCountText(profile.Widgets.Count);

    public ICommand ApplyCommand { get; } = new RelayCommand(() => owner.Apply(profile, null));

    public ICommand ExportCommand { get; } = new RelayCommand(() => owner.Export(profile));
}
