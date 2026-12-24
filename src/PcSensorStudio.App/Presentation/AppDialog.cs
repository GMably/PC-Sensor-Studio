using System.Windows;
using PcSensorStudio.App.Widgets;

namespace PcSensorStudio.App.Presentation;

/// <summary>
/// Demandes de confirmation et messages d'erreur, affichés dans la fenêtre principale.
/// </summary>
public static class AppDialog
{
    private static DialogOverlay? Overlay => (Application.Current?.MainWindow as Shell.MainWindow)?.Dialogs;

    /// <summary>
    /// Demande une confirmation. Ouvre la fenêtre principale si besoin (menu d'un widget du bureau).
    /// Retourne <c>false</c> si l'utilisateur annule ou ferme la fenêtre.
    /// </summary>
    public static Task<bool> ConfirmAsync(string title, string message, string confirmText, bool isDanger = false)
    {
        WidgetMenu.OpenMainWindow?.Invoke();
        return Overlay?.ShowAsync(title, message, confirmText, isDanger, canCancel: true) ?? Task.FromResult(false);
    }

    /// <summary>Affiche une erreur dans la fenêtre principale. Retourne <c>false</c> si elle n'est pas ouverte.</summary>
    public static bool TryShowError(string title, string message)
    {
        if (Overlay is not { IsLoaded: true } overlay)
        {
            return false;
        }

        _ = overlay.ShowAsync(title, message, L.T("Fermer"), isDanger: false, canCancel: false);
        return true;
    }
}
