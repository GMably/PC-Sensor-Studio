using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace PcSensorStudio.App.Presentation;

/// <summary>
/// Zone du sélecteur de couleur (carré des nuances, barre des teintes). Un simple panneau n'est pas visible des
/// outils d'accessibilité (lecteurs d'écran) : celui-ci se présente comme un curseur, avec son nom.
/// </summary>
public sealed class ColorArea : Grid
{
    protected override AutomationPeer OnCreateAutomationPeer() => new ColorAreaAutomationPeer(this);

    private sealed class ColorAreaAutomationPeer(ColorArea owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Slider;

        protected override string GetClassNameCore() => nameof(ColorArea);

        protected override bool IsKeyboardFocusableCore() => Owner.Focusable;
    }
}
