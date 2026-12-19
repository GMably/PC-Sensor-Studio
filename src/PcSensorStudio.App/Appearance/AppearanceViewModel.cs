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

    public AppearanceViewModel(ThemeManager themes, SettingsService settings, WidgetManager widgets)
    {
        this.themes = themes;
        this.settings = settings;
        this.widgets = widgets;
        themes.ThemeChanged += OnThemeChanged;

        WidgetThemes =
        [
            new AppearanceAction("Comme l'application", null, new RelayCommand(() => ApplyToAll(a => a with { Theme = WidgetTheme.Auto }))),
            new AppearanceAction("Sombre", null, new RelayCommand(() => ApplyToAll(a => a with { Theme = WidgetTheme.Dark }))),
            new AppearanceAction("Clair", null, new RelayCommand(() => ApplyToAll(a => a with { Theme = WidgetTheme.Light }))),
        ];
        Accents =
        [
            new AppearanceAction("Couleur de chaque catégorie", null, new RelayCommand(() => ApplyToAll(a => a with { Accent = null }))),
            .. WidgetAppearance.AccentColors.Select(c => new AppearanceAction(c, WidgetViewModel.BrushFor(c), new RelayCommand(() => ApplyToAll(a => a with { Accent = c })))),
        ];
        Backgrounds =
        [
            new AppearanceAction("Verre", null, new RelayCommand(() => ApplyToAll(a => a with { BackgroundOpacity = 1, ShowBorder = true }))),
            new AppearanceAction("Verre léger", null, new RelayCommand(() => ApplyToAll(a => a with { BackgroundOpacity = 0.55, ShowBorder = true }))),
            new AppearanceAction("Sans fond (texte seul)", null, new RelayCommand(() => ApplyToAll(a => a with { BackgroundOpacity = 0, ShowBorder = false }))),
        ];
        ResetCommand = new RelayCommand(() => ApplyToAll(_ => new WidgetAppearance()));
    }

    public IReadOnlyList<AppearanceAction> WidgetThemes { get; }

    public IReadOnlyList<AppearanceAction> Accents { get; }

    public IReadOnlyList<AppearanceAction> Backgrounds { get; }

    public ICommand ResetCommand { get; }

    public bool HasWidgets => widgets.Widgets.Count > 0;

    public void Dispose() => themes.ThemeChanged -= OnThemeChanged;

    public bool IsDark
    {
        get => themes.Current == AppTheme.Dark;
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
        get => themes.Current == AppTheme.Light;
        set
        {
            if (value)
            {
                Apply(AppTheme.Light);
            }
        }
    }

    private void ApplyToAll(Func<WidgetAppearance, WidgetAppearance> change)
    {
        foreach (var widget in widgets.Widgets.ToList())
        {
            widgets.Update(widget.Id, d => d with { Appearance = change(d.Appearance) });
        }
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(IsDark));
        OnPropertyChanged(nameof(IsLight));
    }

    private void Apply(AppTheme theme)
    {
        if (themes.Current == theme)
        {
            return;
        }

        themes.Apply(theme);
        settings.Update(s => s with { Theme = theme });
        OnPropertyChanged(nameof(IsDark));
        OnPropertyChanged(nameof(IsLight));
    }
}

/// <summary>Bouton d'apparence appliqué à tous les widgets (pastille de couleur si <see cref="Brush"/> est défini).</summary>
public sealed record AppearanceAction(string Title, Brush? Brush, ICommand Command);
