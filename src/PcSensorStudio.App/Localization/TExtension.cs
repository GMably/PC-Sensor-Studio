using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;
using PcSensorStudio.Core.Localization;

namespace PcSensorStudio.App.Localization;

/// <summary>
/// Texte traduit dans une vue : <c>Text="{l:T 'Annuler'}"</c>. Il change tout seul avec la langue de l'application.
/// </summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TExtension(string text) : MarkupExtension
{
    /// <summary>Texte français, clé des fichiers de traduction.</summary>
    [ConstructorArgument("text")]
    public string Text { get; } = text;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        // « StringFormat » d'une liaison n'accepte qu'un texte simple : il est relu quand la vue est recréée.
        if (serviceProvider.GetService(typeof(IProvideValueTarget)) is IProvideValueTarget { TargetObject: BindingBase })
        {
            return L.T(Text);
        }

        return new Binding(nameof(LanguageSignal.Version))
        {
            Source = LanguageSignal.Instance,
            Mode = BindingMode.OneWay,
            Converter = TextConverter.Instance,
            ConverterParameter = Text,
        }.ProvideValue(serviceProvider);
    }

    private sealed class TextConverter : IValueConverter
    {
        public static TextConverter Instance { get; } = new();

        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => L.T((string)parameter!);

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}

/// <summary>Prévient les vues que la langue a changé.</summary>
internal sealed class LanguageSignal : INotifyPropertyChanged
{
    private LanguageSignal() => L.Changed += (_, _) =>
    {
        Version++;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Version)));
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    public static LanguageSignal Instance { get; } = new();

    public int Version { get; private set; }
}
