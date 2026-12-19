using System.Windows.Controls;
using System.Windows.Input;

namespace PcSensorStudio.App.Profiles;

/// <summary>Section « Profils ».</summary>
public partial class ProfilesView : UserControl
{
    public ProfilesView()
    {
        InitializeComponent();
    }

    /// <summary>Entrée dans le champ du nom : enregistre le profil.</summary>
    private void OnNameKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is ProfilesViewModel viewModel && viewModel.SaveCommand.CanExecute(null))
        {
            NameBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            viewModel.SaveCommand.Execute(null);
            e.Handled = true;
        }
    }
}
