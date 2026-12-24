using LibreHardwareMonitor.Hardware;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Hardware;

/// <summary>
/// Composant tel que lu, avant conversion. Ne dépend d'aucun matériel : les tests en fabriquent. Son identifiant reste le même
/// après un redémarrage.
/// </summary>
internal sealed record RawDevice(string Id, string Name, SensorCategory Category, IReadOnlyList<RawSensor> Sensors);

/// <summary>Capteur tel que lu, dans l'unité de LibreHardwareMonitor. NaN : illisible.</summary>
internal readonly record struct RawSensor(SensorType Type, int Index, string Name, double Value);
