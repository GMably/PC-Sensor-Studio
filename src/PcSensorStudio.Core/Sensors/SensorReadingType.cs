namespace PcSensorStudio.Core.Sensors;

/// <summary>
/// Nature physique d'un relevé, telle qu'exposée par la source de capteurs.
/// </summary>
public enum SensorReadingType
{
    None,
    Temperature,
    Voltage,
    Fan,
    Current,
    Power,
    Clock,
    Usage,
    Other,
}
