using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace PcSensorStudio.App.Presentation;

/// <summary>
/// Message ou demande de confirmation affiché dans la fenêtre principale (remplace les boîtes de dialogue de Windows).
/// </summary>
public partial class DialogOverlay : UserControl
{
    private TaskCompletionSource<bool>? _pending;
    private IInputElement? _previousFocus;

    public DialogOverlay() => InitializeComponent();

    /// <summary>Affiche le message. Retourne <c>true</c> si l'utilisateur confirme ; un nouveau message annule le précédent.</summary>
    /// <param name="title">Question ou titre.</param>
    /// <param name="message">Explication.</param>
    /// <param name="confirmText">Texte du bouton de confirmation.</param>
    /// <param name="isDanger">Action destructrice : bouton rouge.</param>
    /// <param name="canCancel">Affiche le bouton Annuler (faux pour une simple information).</param>
    public Task<bool> ShowAsync(string title, string message, string confirmText, bool isDanger, bool canCancel)
    {
        Close(false);

        TitleText.Text = title;
        MessageText.Text = message;
        ConfirmButton.Content = confirmText;
        ConfirmButton.SetResourceReference(StyleProperty, isDanger ? "DangerButton" : "AccentButton");
        CancelButton.Visibility = canCancel ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(this, title);

        var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending = pending;
        _previousFocus = Keyboard.FocusedElement;
        Visibility = Visibility.Visible;

        // Après la fermeture du menu qui a lancé l'action, sinon il reprendrait le clavier.
        // Annuler est choisi d'office : appuyer sur Entrée par réflexe ne supprime rien.
        FocusWhenActive(canCancel ? CancelButton : ConfirmButton, pending);
        return pending.Task;
    }

    /// <summary>Ferme le message avec la réponse donnée (sans effet si rien n'est affiché).</summary>
    public void Close(bool confirmed)
    {
        if (_pending is not { } pending)
        {
            return;
        }

        _pending = null;
        Visibility = Visibility.Collapsed;
        if (Window.GetWindow(this) is { IsActive: true })
        {
            _previousFocus?.Focus();
        }

        _previousFocus = null;
        pending.TrySetResult(confirmed);
    }

    /// <summary>
    /// Donne le clavier au bouton. Fenêtre en arrière-plan : attend que l'utilisateur y revienne, car prendre le
    /// clavier la ferait passer devant les autres applications.
    /// </summary>
    private void FocusWhenActive(Button button, TaskCompletionSource<bool> pending) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (_pending != pending || Window.GetWindow(this) is not { } window)
            {
                return;
            }

            if (window.IsActive)
            {
                button.Focus();
                return;
            }

            window.Activated += OnActivated;

            void OnActivated(object? sender, EventArgs e)
            {
                window.Activated -= OnActivated;
                FocusWhenActive(button, pending);
            }
        });

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close(false);
            e.Handled = true;
        }

        base.OnPreviewKeyDown(e);
    }

    private void OnConfirm(object sender, RoutedEventArgs e) => Close(true);

    private void OnCancel(object sender, RoutedEventArgs e) => Close(false);

    private void OnScrimClick(object sender, MouseButtonEventArgs e) => Close(false);
}
