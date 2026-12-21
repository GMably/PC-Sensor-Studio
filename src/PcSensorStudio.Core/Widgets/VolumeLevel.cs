namespace PcSensorStudio.Core.Widgets;

/// <summary>Calculs du widget de volume. Un niveau va de 0 (silence) à 1 (maximum).</summary>
public static class VolumeLevel
{
    /// <summary>Niveau affiché, comme dans Windows : un nombre entier de 0 à 100.</summary>
    public static int Percent(double level) =>
        double.IsFinite(level) ? (int)Math.Round(Math.Clamp(level, 0, 1) * 100, MidpointRounding.AwayFromZero) : 0;

    /// <summary>Niveau après quelques crans de molette : un point par cran, sur un nombre entier.</summary>
    public static double Step(double level, int steps) => Math.Clamp(Percent(level) + steps, 0, 100) / 100.0;

    /// <summary>Niveau correspondant à un point de la barre, arrondi à un nombre entier.</summary>
    public static double At(double x, double width) => width > 0 ? Percent(x / width) / 100.0 : 0;
}

/// <summary>
/// Transforme les mouvements de la molette en crans. Une molette précise ou un pavé tactile envoie des fractions de cran :
/// elles s'additionnent.
/// </summary>
public sealed class WheelSteps
{
    private const int Notch = 120;
    private int _rest;

    /// <summary>Ajoute un mouvement et renvoie le nombre de crans complets (négatif vers le bas).</summary>
    public int Add(int delta)
    {
        if (Math.Sign(delta) != Math.Sign(_rest))
        {
            _rest = 0;
        }

        _rest += delta;
        var steps = _rest / Notch;
        _rest %= Notch;
        return steps;
    }
}
