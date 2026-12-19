using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Services;
using PcSensorStudio.Core.Configuration;

namespace PcSensorStudio.App.Appearance;

/// <summary>
/// Section « Apparence » : choix du thème de l'application (la personnalisation des widgets viendra en phase 3).
/// </summary>
public sealed class AppearanceViewModel(ThemeManager themes, SettingsService settings) : ObservableObject
{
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
