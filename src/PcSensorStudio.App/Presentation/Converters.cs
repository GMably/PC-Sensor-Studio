using System.Globalization;
using System.Windows;
using System.Windows.Data;
using PcSensorStudio.Core.Formatting;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.App.Presentation;

/// <summary>Catégorie → pinceau de couleur.</summary>
public sealed class CategoryBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is SensorCategory category ? Palette.ForCategory(category) : Palette.ForCategory(SensorCategory.Other);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>État de la source → pinceau de couleur.</summary>
public sealed class StateBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is SourceState state ? Palette.ForState(state) : Palette.ForState(SourceState.Starting);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Booléen → visibilité. Avec le paramètre « invert », la logique est inversée.</summary>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var visible = value is true;
        if (parameter is "invert")
        {
            visible = !visible;
        }

        return visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Objet → visibilité : visible s'il n'est pas nul.</summary>
public sealed class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is null ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Texte → visibilité : visible si le texte n'est pas vide.</summary>
public sealed class TextToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        string.IsNullOrWhiteSpace(value as string) ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>
/// Nombre → texte modifiable avec son unité, donnée en paramètre (« 14 px » ; « % » : 0,85 → « 85 % »). Au retour, l'unité est
/// facultative ; un texte illisible ne change rien.
/// </summary>
public sealed class MeasureConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var number = System.Convert.ToDouble(value, CultureInfo.InvariantCulture);
        var text = (parameter is "%" ? number * 100 : number).ToString("0.###", CultureInfo.CurrentCulture);
        return parameter is string { Length: > 0 } unit ? $"{text} {unit}" : text;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (!NumberInput.TryParse(value as string, out var number))
        {
            return Binding.DoNothing;
        }

        number = parameter is "%" ? number / 100 : number;
        return targetType == typeof(int) ? (int)Math.Clamp(Math.Round(number), int.MinValue, int.MaxValue) : number;
    }
}

/// <summary>Plusieurs booléens → visibilité : visible seulement s'ils sont tous vrais.</summary>
public sealed class AllTrueToVisibilityConverter : IMultiValueConverter
{
    public object Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values.All(v => v is true) ? Visibility.Visible : Visibility.Collapsed;

    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
