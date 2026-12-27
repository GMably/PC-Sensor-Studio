using System.Globalization;
using PcSensorStudio.App.Presentation;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.App.Widgets;

/// <summary>Message affiché sur un widget dont les capteurs ne sont pas à jour (ou sont simulés).</summary>
/// <param name="Title">Message.</param>
/// <param name="Detail">Raison et heure de la coupure.</param>
/// <param name="ToolTip">Explication complète, avec la marche à suivre.</param>
/// <param name="IsLoss">Les capteurs ne sont plus lus.</param>
public sealed record WidgetNotice(string Title, string? Detail, string ToolTip, bool IsLoss)
{
    /// <summary>D'autres valeurs du widget restent à jour : le message ne doit pas les couvrir.</summary>
    public bool IsPartial { get; init; }

    public static WidgetNotice Simulated =>
        new(L.T("Valeurs simulées"), null, L.T("Valeurs simulées : désactivez « Simuler les capteurs » pour revoir les vraies."), IsLoss: false);

    /// <summary>Message correspondant à l'état de la lecture (null : tout va bien).</summary>
    public static WidgetNotice? For(SensorSnapshot? snapshot, SourceStatus status, ContactTracker contact)
    {
        if (contact.IsLost)
        {
            return Loss(L.T("Capteurs illisibles"), status, contact);
        }

        return snapshot is null || !status.IsLive ? new WidgetNotice(L.T("Lecture des capteurs…"), null, status.Message, IsLoss: false) : null;
    }

    /// <summary>Message d'un widget auquel il manque des capteurs, si HWiNFO est coupé (null sinon).</summary>
    public static WidgetNotice? ForHwinfo(SourceStatus? status, ContactTracker contact, bool isPartial) =>
        status is not null && contact.IsLost
            ? Loss(contact.LostSince is null ? L.T("Pas de contact avec HWiNFO") : L.T("Contact perdu avec HWiNFO"), status, contact) with { IsPartial = isPartial }
            : null;

    private static WidgetNotice Loss(string title, SourceStatus status, ContactTracker contact)
    {
        var reason = Palette.ShortTextOf(status.State);
        return new WidgetNotice(
            title,
            contact.LostSince is { } since ? L.T("{0} depuis {1}", reason, since.ToString("HH:mm", L.Culture)) : reason,
            status.Detail is null ? status.Message : $"{status.Message}\n{status.Detail}",
            IsLoss: true);
    }
}
