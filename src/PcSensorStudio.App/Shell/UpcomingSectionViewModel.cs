namespace PcSensorStudio.App.Shell;

/// <summary>
/// Section pas encore développée : indique honnêtement ce qui viendra et dans quelle phase.
/// </summary>
public sealed class UpcomingSectionViewModel(string phase, string description, IReadOnlyList<string> features)
{
    public string Phase { get; } = phase;

    public string Description { get; } = description;

    public IReadOnlyList<string> Features { get; } = features;
}
