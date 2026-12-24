using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Presentation;
using PcSensorStudio.App.Services;
using PcSensorStudio.App.Widgets;
using PcSensorStudio.Core.Configuration;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Appearance;

/// <summary>
/// Thèmes personnalisés : liste, choix et éditeur. Les couleurs s'appliquent en direct à toute l'application ;
/// l'enregistrement suit peu après la dernière modification.
/// </summary>
public sealed class CustomThemesViewModel : ObservableObject, IDisposable
{
    private readonly ThemeManager _themes;
    private readonly SettingsService _settings;
    private readonly DispatcherTimer _previewTimer;
    private readonly DispatcherTimer _saveTimer;
    private ThemeCard? _active;
    private ThemeColor _selectedColor;
    private string _name = string.Empty;
    private bool _applying;

    public CustomThemesViewModel(ThemeManager themes, SettingsService settings)
    {
        _themes = themes;
        _settings = settings;

        // Pendant un glissement dans le sélecteur, le thème n'est réappliqué que quelques fois par seconde.
        _previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _previewTimer.Tick += (_, _) => Preview();
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _saveTimer.Tick += (_, _) => SaveNow();

        Colors =
        [
            new ThemeColor(this, L.T("Fond"), L.T("Fond de la fenêtre"), t => t.Background, (t, c) => t with { Background = c }),
            new ThemeColor(this, L.T("Panneaux"), L.T("Cartes, menus et messages"), t => t.Panel, (t, c) => t with { Panel = c }),
            new ThemeColor(this, L.T("Texte"), L.T("Tous les textes ; les nuances plus discrètes en sont déduites"), t => t.Text, (t, c) => t with { Text = c }),
            new ThemeColor(this, L.T("Boutons"), L.T("Boutons, sélection et interrupteurs"), t => t.Button, (t, c) => t with { Button = c }),
            new ThemeColor(this, L.T("Accent"), L.T("Logo et détails mis en valeur"), t => t.Accent, (t, c) => t with { Accent = c }),
            new ThemeColor(this, L.T("Fond des widgets"), L.T("Widgets du bureau réglés sur « Comme l'application »"), t => t.WidgetBackground, (t, c) => t with { WidgetBackground = c }),
        ];
        _selectedColor = Colors[0];

        CreateCommand = new RelayCommand(Create, () => Cards.Count < AppSettings.MaxCustomThemes);
        DeleteCommand = new RelayCommand(Delete);
        FixTextCommand = new RelayCommand(() => Change(t => t.WithReadableText()));

        _themes.ThemeChanged += OnThemeChanged;
        Reload();
    }

    public ObservableCollection<ThemeCard> Cards { get; } = [];

    /// <summary>Carte du thème utilisé ; aucune si c'est un thème intégré.</summary>
    public ThemeCard? SelectedCard
    {
        get => _active;
        set
        {
            // La liste envoie « aucune » quand elle est rechargée : ce n'est pas un choix de l'utilisateur.
            if (value is not null && value != _active)
            {
                SaveNow();
                Use(value.Theme);
            }
        }
    }

    /// <summary>Couleurs modifiables du thème.</summary>
    public IReadOnlyList<ThemeColor> Colors { get; }

    /// <summary>Un thème personnalisé est utilisé : son éditeur est affiché.</summary>
    public bool IsEditing => _active is not null;

    public ThemeColor? SelectedColor
    {
        get => _selectedColor;
        set
        {
            if (value is not null && value != _selectedColor)
            {
                _selectedColor = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PickerColor));
            }
        }
    }

    /// <summary>Couleur montrée par le sélecteur : celle de <see cref="SelectedColor"/>.</summary>
    public string? PickerColor
    {
        get => _active is null ? null : _selectedColor.Read(_active.Theme);
        set
        {
            if (ColorMath.TryParseHex(value, out var color))
            {
                Change(t => _selectedColor.Write(t, color));
            }
        }
    }

    public string Name
    {
        get => _name;
        set
        {
            // Le texte saisi est gardé tel quel (une espace finale est peut-être suivie d'un autre mot).
            if (SetProperty(ref _name, value ?? string.Empty))
            {
                Change(t => t with { Name = WidgetDefinition.CleanText(_name) ?? CustomTheme.DefaultName });
            }
        }
    }

    /// <summary>Le texte se lit mal sur au moins un des fonds choisis.</summary>
    public bool IsHardToRead => _active is { Theme.TextContrast: < CustomTheme.MinContrast };

    public ICommand CreateCommand { get; }

    public ICommand DeleteCommand { get; }

    public ICommand FixTextCommand { get; }

    internal CustomTheme? ActiveTheme => _active?.Theme;

    /// <summary>Enregistre tout de suite les modifications en attente.</summary>
    public void SaveNow()
    {
        if (!_saveTimer.IsEnabled || _active is not { } active)
        {
            return;
        }

        _saveTimer.Stop();
        _settings.Update(s => s.WithTheme(active.Theme));
    }

    public void Dispose()
    {
        if (_previewTimer.IsEnabled)
        {
            Preview();
        }

        SaveNow();
        _themes.ThemeChanged -= OnThemeChanged;
    }

    private void Create()
    {
        SaveNow();
        var names = Cards.Select(c => c.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var name = CustomTheme.DefaultName;
        for (var i = 2; names.Contains(name); i++)
        {
            name = $"{CustomTheme.DefaultName} {i}";
        }

        // Point de départ : les couleurs affichées en ce moment.
        Use((_active?.Theme ?? CustomTheme.From(_themes.Current)) with { Id = Guid.NewGuid(), Name = name });
    }

    private async void Delete()
    {
        if (_active is not { } card
            || !await AppDialog.ConfirmAsync(
                L.T("Supprimer le thème « {0} » ?", card.Name),
                L.T("L'application reprendra le thème sombre ou clair le plus proche. Cette action est définitive."),
                L.T("Supprimer"),
                isDanger: true))
        {
            return;
        }

        _previewTimer.Stop();
        _saveTimer.Stop();
        _settings.Update(s => s with { CustomThemes = [.. s.CustomThemes.Where(t => t.Id != card.Id)] });
        _themes.Apply(_settings.Current);
    }

    private void Use(CustomTheme theme)
    {
        _settings.Update(s => s.WithTheme(theme));
        _themes.Apply(_settings.Current);
    }

    private void Change(Func<CustomTheme, CustomTheme> change)
    {
        if (_active is not { } active)
        {
            return;
        }

        var theme = change(active.Theme);
        if (theme == active.Theme)
        {
            return;
        }

        active.Theme = theme;
        NotifyColors();
        _saveTimer.Stop();
        _saveTimer.Start();
        if (!_previewTimer.IsEnabled)
        {
            _previewTimer.Start();
        }
    }

    private void Preview()
    {
        _previewTimer.Stop();
        if (_active is not { } active)
        {
            return;
        }

        _applying = true;
        try
        {
            _themes.Apply(active.Theme);
        }
        finally
        {
            _applying = false;
        }
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        if (!_applying)
        {
            Reload();
        }
    }

    /// <summary>Reprend la liste enregistrée (thème choisi, créé, supprimé, ou apporté par un profil).</summary>
    private void Reload()
    {
        _previewTimer.Stop();
        _saveTimer.Stop();

        var themes = _settings.Current.CustomThemes;
        if (!Cards.Select(c => c.Id).SequenceEqual(themes.Select(t => t.Id)))
        {
            Cards.Clear();
            foreach (var theme in themes)
            {
                Cards.Add(new ThemeCard(theme));
            }
        }
        else
        {
            for (var i = 0; i < themes.Count; i++)
            {
                Cards[i].Theme = themes[i];
            }
        }

        _active = Cards.FirstOrDefault(c => c.Id == _themes.Custom?.Id);
        _name = _active?.Name ?? string.Empty;
        OnPropertyChanged(nameof(SelectedCard));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(IsEditing));
        NotifyColors();
    }

    private void NotifyColors()
    {
        foreach (var color in Colors)
        {
            color.Refresh();
        }

        OnPropertyChanged(nameof(PickerColor));
        OnPropertyChanged(nameof(IsHardToRead));
    }
}

/// <summary>Carte d'un thème personnalisé, avec son aperçu.</summary>
public sealed class ThemeCard(CustomTheme theme) : ObservableObject
{
    private CustomTheme _theme = theme;

    public Guid Id => _theme.Id;

    public CustomTheme Theme
    {
        get => _theme;
        set
        {
            if (SetProperty(ref _theme, value))
            {
                // Nom vide : toutes les propriétés (aperçu et nom) sont relues.
                OnPropertyChanged(string.Empty);
            }
        }
    }

    public string Name => _theme.Name;

    public Brush? Background => WidgetViewModel.BrushFor(_theme.Background);

    public Brush? Panel => WidgetViewModel.BrushFor(_theme.Panel);

    public Brush? Text => WidgetViewModel.BrushFor(_theme.Text);

    public Brush? Button => WidgetViewModel.BrushFor(_theme.Button);

    public Brush? Accent => WidgetViewModel.BrushFor(_theme.Accent);

    /// <summary>Nom lu par les lecteurs d'écran.</summary>
    public override string ToString() => L.T("Thème {0}", Name);
}

/// <summary>Une des couleurs modifiables d'un thème.</summary>
public sealed class ThemeColor(
    CustomThemesViewModel owner,
    string title,
    string description,
    Func<CustomTheme, string> read,
    Func<CustomTheme, string, CustomTheme> write) : ObservableObject
{
    public string Title => title;

    public string Description => description;

    public Brush? Brush => owner.ActiveTheme is { } theme ? WidgetViewModel.BrushFor(read(theme)) : null;

    internal string Read(CustomTheme theme) => read(theme);

    internal CustomTheme Write(CustomTheme theme, string color) => write(theme, color);

    internal void Refresh() => OnPropertyChanged(nameof(Brush));

    /// <summary>Nom lu par les lecteurs d'écran dans la liste.</summary>
    public override string ToString() => title;
}
