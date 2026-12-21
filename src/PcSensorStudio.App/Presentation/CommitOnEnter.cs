using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PcSensorStudio.Core.Formatting;

namespace PcSensorStudio.App.Presentation;

/// <summary>
/// Champ de nombre validé par la touche Entrée (ou en le quittant), et non à chaque frappe : pour taper « 1200 », la valeur
/// ne doit pas passer par 1, 12 puis 120. Un clic choisit tout le texte, les flèches haut et bas ajoutent ou retirent 1
/// (10 avec Maj), Échap annule. Une saisie illisible est remplacée par la valeur actuelle.
/// </summary>
public static class CommitOnEnter
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(CommitOnEnter), new PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox box)
        {
            return;
        }

        box.PreviewKeyDown -= OnPreviewKeyDown;
        box.PreviewMouseLeftButtonDown -= OnPreviewMouseLeftButtonDown;
        box.GotKeyboardFocus -= OnGotKeyboardFocus;
        box.LostKeyboardFocus -= OnLostKeyboardFocus;
        if (e.NewValue is true)
        {
            box.PreviewKeyDown += OnPreviewKeyDown;
            box.PreviewMouseLeftButtonDown += OnPreviewMouseLeftButtonDown;
            box.GotKeyboardFocus += OnGotKeyboardFocus;
            box.LostKeyboardFocus += OnLostKeyboardFocus;
        }
    }

    private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var box = (TextBox)sender;
        switch (e.Key)
        {
            case Key.Enter:
                Commit(box);
                break;

            case Key.Escape when box.GetBindingExpression(TextBox.TextProperty) is { IsDirty: true } binding:
                binding.UpdateTarget();
                break;

            case Key.Up or Key.Down:
                var step = (Keyboard.Modifiers & ModifierKeys.Shift) == 0 ? 1 : 10;
                box.Text = NumberInput.Nudge(box.Text, e.Key == Key.Up ? step : -step);
                Commit(box);
                break;

            default:
                return;
        }

        box.SelectAll();
        e.Handled = true;
    }

    /// <summary>Le premier clic choisit tout le texte : la nouvelle valeur se tape directement par-dessus.</summary>
    private static void OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var box = (TextBox)sender;
        if (!box.IsKeyboardFocusWithin)
        {
            box.Focus();
            e.Handled = true;
        }
    }

    private static void OnGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => ((TextBox)sender).SelectAll();

    private static void OnLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => Commit((TextBox)sender);

    private static void Commit(TextBox box)
    {
        // Champ seulement parcouru, sans rien écrire : la valeur exacte (12,4 affiché « 12 ») ne doit pas être arrondie.
        if (box.GetBindingExpression(TextBox.TextProperty) is { IsDirty: true } binding)
        {
            // La valeur retenue peut différer de la saisie (limites, texte illisible) : on affiche celle qui s'applique.
            binding.UpdateSource();
            binding.UpdateTarget();
        }
    }
}
