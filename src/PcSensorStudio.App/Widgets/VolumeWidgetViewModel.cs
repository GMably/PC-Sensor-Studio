using System.Windows.Media;
using PcSensorStudio.App.Services;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Widgets;

/// <summary>Volume de Windows : une barre et son niveau, à régler à la molette.</summary>
public sealed class VolumeWidgetViewModel(WidgetDefinition definition) : WidgetViewModel(definition)
{
    public SystemVolume Volume { get; } = SystemVolume.Shared;

    public double PanelWidth => PanelLayout.CleanWidth(Definition.Width);

    public double PanelHeight => PanelLayout.CleanHeight(Definition.Height);

    /// <summary>Couleur choisie pour la barre (null : celle du texte).</summary>
    public Brush? BarBrush => BrushFor(Definition.Appearance.Accent);

    public bool HasBarBrush => BarBrush is not null;

    public override bool IsEmpty => false;
}
