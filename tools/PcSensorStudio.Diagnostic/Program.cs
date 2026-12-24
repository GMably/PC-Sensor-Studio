using System.Text;
using PcSensorStudio.Core.Formatting;
using PcSensorStudio.Hardware;

Console.OutputEncoding = Encoding.UTF8;
Console.WriteLine("Lecture des capteurs pendant 13 secondes…");
using var reader = new HardwareReader((component, ex) => Console.WriteLine($"[!] {component} illisible : {ex.Message}"));
Console.WriteLine(reader.LowLevel switch
{
    LowLevelAccess.Available => "Pilote PawnIO : actif, tous les capteurs sont accessibles.",
    LowLevelAccess.AdministratorRequired => "Pilote PawnIO : présent, mais réservé aux administrateurs. Relancez depuis un terminal administrateur.",
    _ => "Pilote PawnIO : absent. Températures du processeur, carte mère et ventilateurs ne peuvent pas être lus.",
});
if (!Environment.IsPrivilegedProcess)
{
    Console.WriteLine("Droits administrateur : non. Windows refuse la lecture des disques.");
}

var snapshot = reader.Read();
// Les disques sont lus toutes les 10 secondes, et leur débit demande deux lectures.
for (var i = 0; i < 13; i++)
{
    Thread.Sleep(1000);
    snapshot = reader.Read();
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
