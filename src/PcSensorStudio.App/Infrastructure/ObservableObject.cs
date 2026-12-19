using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace PcSensorStudio.App.Infrastructure;

/// <summary>
/// Base des modèles de vue : notification des changements de propriétés pour les liaisons WPF.
/// </summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    /// <summary>Modifie le champ et notifie, seulement si la valeur change réellement.</summary>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
