using System.Windows.Input;
using System.Windows.Media;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Services;
using PcSensorStudio.App.Widgets;
using PcSensorStudio.Core.Configuration;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Appearance;

/// <summary>
/// Section « Apparence » : thème de l'application et réglages d'apparence appliqués à tous les widgets d'un coup
/// (chaque widget se règle aussi un par un dans son éditeur).
/// </summary>
public sealed class AppearanceViewModel : ObservableObject, IDisposable
{
    private readonly ThemeManager themes;
    private readonly SettingsService settings;
    private readonly WidgetManager widgets;
    private bool _isCustomColorOpen;
    private string _customColor = WidgetAppearance.AccentColors[0];
    private IReadOnlyList<AppearanceAction> _usedColors = [];

    public AppearanceViewModel(ThemeManager themes, SettingsService settings, WidgetManager widgets)
    {
        this.themes = themes;
        this.settings = settings;
        this.widgets = widgets;
        MyThemes = new CustomThemesViewModel(themes, settings);
        Fonts = new FontsViewModel(() => ChangeAll(d => d.WithAppFont()));
        themes.ThemeChanged += OnThemeChanged;

        WidgetThemes =
        [
            new AppearanceAction(L.T("Comme l'application"), null, new RelayCommand(() => ApplyToAll(a => a with { Theme = WidgetTheme.Auto }))),
            new AppearanceAction(L.T("Sombre"), null, new RelayCommand(() => ApplyToAll(a => a with { Theme = WidgetTheme.Dark }))),
            new AppearanceAction(L.T("Clair"), null, new RelayCommand(() => ApplyToAll(a => a with { Theme = WidgetTheme.Light }))),
        ];
        Accents =
        [
            new AppearanceAction(L.T("Couleur de chaque catégorie"), null, new RelayCommand(() => ApplyToAll(a => a with { Accent = null }))),
            .. WidgetAppearance.AccentColors.Select(c => new AppearanceAction(c, WidgetViewModel.BrushFor(c), new RelayCommand(() => ApplyToAll(a => a with { Accent = c })))),
        ];
        Backgrounds =
        [
            new AppearanceAction(L.T("Verre"), null, new RelayCommand(() => ApplyToAll(a => a with { BackgroundOpacity = 1, ShowBorder = true }))),
            new AppearanceAction(L.T("Verre léger"), null, new RelayCommand(() => ApplyToAll(a => a with { BackgroundOpacity = 0.55, ShowBorder = true }))),
            new AppearanceAction(L.T("Sans fond (texte seul)"), null, new RelayCommand(() => ApplyToAll(a => a with { BackgroundOpacity = 0, ShowBorder = false }))),
        ];
        ResetCommand = new RelayCommand(() => ApplyToAll(_ => new WidgetAppearance()));
        ToggleCustomColorCommand = new RelayCommand(() => IsCustomColorOpen = !IsCustomColorOpen);
        ApplyCustomColorCommand = new RelayCommand(() => ApplyToAll(a => a with { Accent = CustomColor }));

        widgets.WidgetsChanged += OnWidgetsChanged;
        RefreshUsedColors();
    }

    /// <summary>Thèmes créés par l'utilisateur et leur éditeur.</summary>
    public CustomThemesViewModel MyThemes { get; }

    /// <summary>Police de l'application et polices ajoutées.</summary>
    public FontsViewModel Fonts { get; }

    /// <summary>Couleurs libres déjà utilisées par des widgets, pour les donner à tous d'un clic.</summary>
    public IReadOnlyList<AppearanceAction> UsedColors
    {
        get => _usedColors;
        private set => SetProperty(ref _usedColors, value);
    }

    /// <summary>Sélecteur de couleur libre ouvert.</summary>
    public bool IsCustomColorOpen
    {
        get => _isCustomColorOpen;
        set => SetProperty(ref _isCustomColorOpen, value);
    }

    /// <summary>Couleur réglée dans le sélecteur, appliquée à tous les widgets par <see cref="ApplyCustomColorCommand"/>.</summary>
    public string CustomColor
    {
        get => _customColor;
        set
        {
            if (ColorMath.TryParseHex(value, out var color) && SetProperty(ref _customColor, color))
            {
                OnPropertyChanged(nameof(CustomColorBrush));
            }
        }
    }

    public Brush CustomColorBrush => WidgetViewModel.BrushFor(_customColor) ?? Brushes.Transparent;

    public ICommand ToggleCustomColorCommand { get; }

    public ICommand ApplyCustomColorCommand { get; }

    public IReadOnlyList<AppearanceAction> WidgetThemes { get; }

    public IReadOnlyList<AppearanceAction> Accents { get; }

    public IReadOnlyList<AppearanceAction> Backgrounds { get; }

    public ICommand ResetCommand { get; }

    public bool HasWidgets => widgets.Widgets.Count > 0;

    public void Dispose()
    {
        MyThemes.Dispose();
        Fonts.Dispose();
        themes.ThemeChanged -= OnThemeChanged;
        widgets.WidgetsChanged -= OnWidgetsChanged;
    }

    public bool IsDark
    {
        get => themes.Custom is null && themes.Current == AppTheme.Dark;
        set
        {
            if (value)
            {
                Apply(AppTheme.Dark);
            }
        }
    }

    public bool IsLight
    {
        get => themes.Custom is null && themes.Current == AppTheme.Light;
        set
        {
            if (value)
            {
                Apply(AppTheme.Light);
            }
        }
    }

    private void ApplyToAll(Func<WidgetAppearance, WidgetAppearance> change) =>
        ChangeAll(d => d with { Appearance = change(d.Appearance) });

    private void ChangeAll(Func<WidgetDefinition, WidgetDefinition> change)
    {
        foreach (var widget in widgets.Widgets.ToList())
        {
            widgets.Update(widget.Id, change);
        }
    }

    private void OnWidgetsChanged(object? sender, EventArgs e)
    {
        RefreshUsedColors();
        OnPropertyChanged(nameof(HasWidgets));
    }

    private void RefreshUsedColors()
    {
        var colors = widgets.Widgets
            .Select(w => w.Definition.Appearance.Accent)
            .OfType<string>()
            .Where(c => !WidgetAppearance.AccentColors.Contains(c, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(12)
            .ToList();

        if (!colors.SequenceEqual(UsedColors.Select(u => u.Title), StringComparer.OrdinalIgnoreCase))
        {
            UsedColors = colors
                .Select(c => new AppearanceAction(c, WidgetViewModel.BrushFor(c), new RelayCommand(() => ApplyToAll(a => a with { Accent = c }))))
                .ToList();
        }
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(IsDark));
        OnPropertyChanged(nameof(IsLight));
    }

    private void Apply(AppTheme theme)
    {
        if (themes.Custom is null && themes.Current == theme)
        {
            return;
        }

        MyThemes.SaveNow();
        settings.Update(s => s.WithTheme(theme));
        themes.Apply(theme);
    }
}

/// <summary>Bouton d'apparence appliqué à tous les widgets (pastille de couleur si <see cref="Brush"/> est défini).</summary>
public sealed record AppearanceAction(string Title, Brush? Brush, ICommand Command);
