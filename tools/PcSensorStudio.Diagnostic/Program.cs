using System.Text;
using PcSensorStudio.Core.Formatting;
using PcSensorStudio.Hardware;

Console.OutputEncoding = Encoding.UTF8;
Console.WriteLine("Lecture des capteurs pendant 13 secondes…");
using var reader = new HardwareReader((component, ex) => Console.WriteLine($"[!] {component} illisible : {ex.Message}"));
var snapshot = reader.Read(TimeSpan.FromSeconds(1));
// Les disques sont relus toutes les 10 secondes.
for (var i = 0; i < 13; i++)
{
    Thread.Sleep(1000);
    snapshot = reader.Read(TimeSpan.FromSeconds(1));
}

foreach (var device in snapshot.Devices)
{
    Console.WriteLine();
    Console.WriteLine($"{device.Name} — {device.Category} — {device.Key}");
    Console.WriteLine($"  {"Libellé",-44}{"Valeur",12} {"Unité",-6}{"Min",12}{"Moyenne",12}{"Max",12}  Identifiant");
    foreach (var r in snapshot.Readings.Where(r => r.DeviceIndex == device.Index))
    {
        Console.WriteLine($"  {r.Label,-44}{Text(r.Value),12} {r.Unit,-6}{Text(r.Minimum),12}{Text(r.Average),12}{Text(r.Maximum),12}  {r.Key}");

        string Text(double value) => ValueFormatter.FormatValue(value, r.Unit);
    }
}

Console.WriteLine();
Console.WriteLine($"{snapshot.Readings.Count} capteurs, {snapshot.Devices.Count} composants, lus en {snapshot.Source.ReadDuration.TotalMilliseconds:0} ms (disques à part).");
