using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Presentation;
using PcSensorStudio.App.Services;

namespace PcSensorStudio.App.Appearance;

/// <summary>Cadre « Police » : choix de la police de l'application, ajout et retrait de polices.</summary>
public sealed class FontsViewModel : ObservableObject, IDisposable
{
    private bool _isBrowsing;
    private string _search = string.Empty;
    private string? _selectedInstalled;

    /// <param name="useForAllWidgets">Donne la police de l'application à tous les widgets.</param>
    public FontsViewModel(Action useForAllWidgets)
    {
        AddFilesCommand = new RelayCommand(AddFiles);
        BrowseCommand = new RelayCommand(() => IsBrowsing = !IsBrowsing);
        AddInstalledCommand = new RelayCommand(AddInstalled, () => SelectedInstalled is not null);
        RemoveCommand = new RelayCommand(Remove);
        UseForAllWidgetsCommand = new RelayCommand(useForAllWidgets);
        FontLibrary.Changed += OnFontsChanged;
        Options = FontLibrary.Options(DefaultTitle);
    }

    private static string DefaultTitle => L.T("Segoe UI Variable (par défaut)");

    public IReadOnlyList<FontOption> Options { get; private set; }

    public FontOption? Selected
    {
        get => Options.FirstOrDefault(f => string.Equals(f.Name, FontLibrary.AppFont, StringComparison.OrdinalIgnoreCase)) ?? Options[0];
        set
        {
            // La liste envoie « aucune » quand elle est rechargée : ce n'est pas un choix de l'utilisateur.
            if (value is not null)
            {
                FontLibrary.SetAppFont(value.Name);
            }
        }
    }

    /// <summary>La police choisie a été ajoutée par l'utilisateur : elle peut être retirée.</summary>
    public bool CanRemove => FontLibrary.IsAdded(FontLibrary.AppFont);

    /// <summary>Liste des polices de Windows ouverte.</summary>
    public bool IsBrowsing
    {
        get => _isBrowsing;
        set
        {
            if (SetProperty(ref _isBrowsing, value))
            {
                OnPropertyChanged(nameof(InstalledFonts));
            }
        }
    }

    public string Search
    {
        get => _search;
        set
        {
            if (SetProperty(ref _search, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(InstalledFonts));
            }
        }
    }

    /// <summary>Polices de Windows qui correspondent à la recherche.</summary>
    public IReadOnlyList<string> InstalledFonts => _isBrowsing
        ? [.. FontLibrary.InstalledFonts.Where(f => f.Contains(_search.Trim(), StringComparison.CurrentCultureIgnoreCase))]
        : [];

    public string? SelectedInstalled
    {
        get => _selectedInstalled;
        set => SetProperty(ref _selectedInstalled, value);
    }

    public ICommand AddFilesCommand { get; }

    public ICommand BrowseCommand { get; }

    public ICommand AddInstalledCommand { get; }

    public ICommand RemoveCommand { get; }

    public ICommand UseForAllWidgetsCommand { get; }

    public void Dispose() => FontLibrary.Changed -= OnFontsChanged;

    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (FontImportException ex)
        {
            AppLog.Error("Ajout de police refusé.", ex);
            AppDialog.TryShowError(L.T("Cette police n'a pas pu être ajoutée"), ex.Message);
        }
    }

    private void AddFiles()
    {
        var dialog = new OpenFileDialog
        {
            Title = L.T("Ajouter une police"),
            Filter = L.T("Polices") + " (*.ttf;*.otf;*.ttc)|*.ttf;*.otf;*.ttc",
            CheckFileExists = true,
            Multiselect = true,
        };
        if (dialog.ShowDialog(Application.Current.MainWindow) == true)
        {
            Try(() => FontLibrary.SetAppFont(FontLibrary.AddFiles(dialog.FileNames)[0]));
        }
    }

    private void AddInstalled()
    {
        if (SelectedInstalled is { } name)
        {
            Try(() =>
            {
                FontLibrary.AddInstalled(name);
                FontLibrary.SetAppFont(name);
                IsBrowsing = false;
            });
        }
    }

    private async void Remove()
    {
        if (FontLibrary.AppFont is { } name
            && await AppDialog.ConfirmAsync(
                L.T("Retirer la police « {0} » ?", name),
                L.T("Les textes qui l'utilisent reprendront la police par défaut. Une police installée dans Windows y reste."),
                L.T("Retirer"),
                isDanger: true))
        {
            FontLibrary.Remove(name);
        }
    }

    private void OnFontsChanged(object? sender, EventArgs e)
    {
        Options = FontLibrary.Options(DefaultTitle);
        OnPropertyChanged(nameof(Options));
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(CanRemove));
    }
}
