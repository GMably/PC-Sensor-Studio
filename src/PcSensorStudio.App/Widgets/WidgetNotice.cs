using System.Globalization;
using PcSensorStudio.App.Presentation;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.App.Widgets;

/// <summary>Message affiché sur un widget dont les capteurs ne sont pas à jour (ou sont simulés).</summary>
/// <param name="Title">Message.</param>
/// <param name="Detail">Raison et heure de la coupure.</param>
/// <param name="ToolTip">Explication complète, avec la marche à suivre.</param>
/// <param name="IsLoss">Le contact avec HWiNFO est coupé.</param>
public sealed record WidgetNotice(string Title, string? Detail, string ToolTip, bool IsLoss)
{
    public static WidgetNotice Simulated =>
        new(L.T("Valeurs simulées"), null, L.T("Valeurs simulées : désactivez « Simuler les capteurs » pour revoir les vraies."), IsLoss: false);

    /// <summary>Message correspondant à l'état de HWiNFO (null : tout va bien).</summary>
    public static WidgetNotice? For(SensorSnapshot? snapshot, SourceStatus status, ContactTracker contact)
    {
        if (contact.IsLost)
        {
            var reason = Palette.ShortTextOf(status.State);
            return new WidgetNotice(
                contact.LostSince is null ? L.T("Pas de contact avec HWiNFO") : L.T("Contact perdu avec HWiNFO"),
                contact.LostSince is { } since ? L.T("{0} depuis {1}", reason, since.ToString("HH:mm", L.Culture)) : reason,
                status.Detail is null ? status.Message : $"{status.Message}\n{status.Detail}",
                IsLoss: true);
        }

        return snapshot is null || !status.IsLive ? new WidgetNotice(L.T("Connexion à HWiNFO…"), null, status.Message, IsLoss: false) : null;
    }
}
