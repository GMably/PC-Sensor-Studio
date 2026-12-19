using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Storage;

/// <summary>
/// Enregistre la liste des widgets (type, position, échelle, capteurs, comportement) dans un fichier JSON.
/// </summary>
public sealed class JsonWidgetStore
{
    /// <summary>Version du format du fichier, pour les migrations futures.</summary>
    public const int CurrentSchemaVersion = 1;

    public JsonWidgetStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = filePath;
    }

    public string FilePath { get; }

    /// <summary>Message décrivant le dernier problème de lecture, s'il y en a eu un.</summary>
    public string? LastLoadProblem { get; private set; }

    /// <summary>Vrai si aucun fichier n'existait encore au dernier chargement (premier démarrage).</summary>
    public bool WasMissing { get; private set; }

    public IReadOnlyList<WidgetDefinition> Load()
    {
        WasMissing = !File.Exists(FilePath);
        var document = JsonFile.Load<WidgetsDocument>(FilePath, out var problem);
        LastLoadProblem = problem;

        return (document?.Widgets ?? [])
            .Where(w => w is not null)
            .Select(w => w.Normalize())
            .GroupBy(w => w.Id)
            .Select(g => g.First())
            .ToList();
    }

    public void Save(IEnumerable<WidgetDefinition> widgets)
    {
        ArgumentNullException.ThrowIfNull(widgets);
        JsonFile.Save(FilePath, new WidgetsDocument
        {
            SchemaVersion = CurrentSchemaVersion,
            Widgets = widgets.Select(w => w.Normalize()).ToList(),
        });
    }

    private sealed class WidgetsDocument
    {
        public int SchemaVersion { get; set; }

        public List<WidgetDefinition>? Widgets { get; set; }
    }
}
