using System.Buffers.Binary;
using System.Text;

namespace PcSensorStudio.Hardware.Tests;

public sealed class DiskReaderTests
{
    [Theory]
    [InlineData(1, 47, 47)]
    [InlineData(1, 0, double.NaN)]
    [InlineData(1, short.MinValue, double.NaN)]
    [InlineData(0, 47, double.NaN)]
    public void Seule_une_temperature_annoncee_est_gardee(ushort count, short celsius, double expected)
    {
        var answer = new byte[40];
        BinaryPrimitives.WriteUInt16LittleEndian(answer.AsSpan(12), count);
        BinaryPrimitives.WriteInt16LittleEndian(answer.AsSpan(26), celsius);

        Assert.Equal(expected, Assert.Single(DiskReader.Temperatures(answer)).Value);
        Assert.Equal(double.NaN, Assert.Single(DiskReader.Temperatures(answer.AsSpan(0, 20))).Value);
    }

    [Fact]
    public void Les_temperatures_des_puces_suivent_celle_du_disque_sans_doublon()
    {
        // Quatre annoncées (l'une deux fois), une cinquième hors de la réponse.
        var answer = new byte[24 + (4 * 16)];
        BinaryPrimitives.WriteUInt16LittleEndian(answer.AsSpan(12), 5);
        foreach (var (position, index, celsius) in new[] { (0, 0, 41), (1, 1, 42), (2, 1, 99), (3, 5, 33) })
        {
            BinaryPrimitives.WriteUInt16LittleEndian(answer.AsSpan(24 + (position * 16)), (ushort)index);
            BinaryPrimitives.WriteInt16LittleEndian(answer.AsSpan(26 + (position * 16)), (short)celsius);
        }

        Assert.Equal(
            [("Drive Temperature", 41), ("Drive Temperature 2", 42), ("Drive Temperature 6", 33)],
            DiskReader.Temperatures(answer).Select(t => (t.Name, t.Value)));
    }

    [Fact]
    public void L_activite_se_mesure_entre_deux_releves()
    {
        // En deux secondes : 4 Mio lus, 1 Mio écrit, repos la moitié du temps, lectures simultanées de 3 secondes au total.
        var before = Counters(read: 1L << 30, written: 0, readTime: 0, writeTime: 0, idle: 0, time: 10);
        var now = Counters((1L << 30) + 4194304, 1048576, 30_000_000, 5_000_000, 10_000_000, 20_000_010);

        var activity = DiskReader.Activity(before, now).ToDictionary(s => s.Name, s => s.Value);

        Assert.Equal((100, 25, 50), (activity["Read Activity"], activity["Write Activity"], activity["Total Activity"]));
        Assert.Equal((2097152, 524288), (activity["Read Rate"], activity["Write Rate"]));
        Assert.Equal(1.0039, activity["Read Total"], 4);

        // Premier relevé, disque absent ou compteurs repartis de zéro : aucune activité inventée.
        Assert.All(DiskReader.Activity(null, now).Take(5), s => Assert.Equal(double.NaN, s.Value));
        Assert.All(DiskReader.Activity(now, before).Take(5), s => Assert.Equal(double.NaN, s.Value));
        Assert.All(DiskReader.Activity(null, null), s => Assert.Equal(double.NaN, s.Value));
    }

    [Fact]
    public void La_sante_d_un_SSD_vient_de_son_journal()
    {
        var answer = new byte[48 + 512];
        BinaryPrimitives.WriteInt32LittleEndian(answer.AsSpan(24), 40);
        var log = answer.AsSpan(48);
        BinaryPrimitives.WriteUInt16LittleEndian(log[1..], 317);
        (log[0], log[3], log[5]) = (4, 98, 3);
        BinaryPrimitives.WriteUInt64LittleEndian(log[48..], 2097152);

        var health = DiskReader.Health(answer).ToDictionary(s => s.Name, s => s.Value);

        Assert.Equal((97, 98, 1), (health["Drive Remaining Life"], health["Drive Available Spare"], health["Drive Warning"]));
        Assert.Equal((1000, 0), (health["Total Host Writes"], health["Total Host Reads"]));

        // Usure au-delà de la garantie : la norme va jusqu'à 255 %.
        log[5] = 255;
        Assert.Equal(0, DiskReader.Health(answer)[0].Value);

        // Journal vide, réponse coupée, position hors de la réponse ou disque sans journal.
        log.Clear();
        Assert.All(DiskReader.Health(answer), s => Assert.Equal(double.NaN, s.Value));
        Assert.All(DiskReader.Health(answer.AsSpan(0, 300)), s => Assert.Equal(double.NaN, s.Value));
        answer.AsSpan(24, 4).Fill(0xFF);
        Assert.All(DiskReader.Health(answer), s => Assert.Equal(double.NaN, s.Value));
        Assert.All(DiskReader.Health(null), s => Assert.Equal(double.NaN, s.Value));
    }

    [Fact]
    public void Le_journal_d_un_SSD_donne_sa_temperature_quand_Windows_la_refuse()
    {
        // Relevé d'un Crucial P1 : 35 °C pour l'ensemble, puces 1, 2 et 5 présentes.
        var answer = new byte[48 + 512];
        BinaryPrimitives.WriteInt32LittleEndian(answer.AsSpan(24), 40);
        var log = answer.AsSpan(48);
        foreach (var (position, celsius) in new[] { (1, 35), (200, 35), (202, 34), (208, 43) })
        {
            BinaryPrimitives.WriteUInt16LittleEndian(log[position..], (ushort)(celsius + 273));
        }

        Assert.Equal(
            [("Drive Temperature", 0, 35), ("Drive Temperature 2", 1, 35), ("Drive Temperature 3", 2, 34), ("Drive Temperature 6", 5, 43)],
            DiskReader.LogTemperatures(answer).Select(t => (t.Name, t.Index, t.Value)));

        // Journal vide ou disque sans journal : aucune température inventée (-273 °C).
        log.Clear();
        Assert.Equal(double.NaN, Assert.Single(DiskReader.LogTemperatures(answer)).Value);
        Assert.Equal(double.NaN, Assert.Single(DiskReader.LogTemperatures(null)).Value);
    }

    [Fact]
    public void Un_disque_garde_son_identifiant_quand_Windows_le_renumerote()
    {
        var description = Description("KINGSTON SNV2S1000G   ", "  0026_B768");

        Assert.Equal("KINGSTON SNV2S1000G", DiskReader.Describe(description, 0, []).Name);
        Assert.Equal(DiskReader.Describe(description, 0, []).Id, DiskReader.Describe(description, 3, []).Id);
        Assert.NotEqual(DiskReader.Describe(description, 0, []).Id, DiskReader.Describe(Description("KINGSTON SNV2S1000G", "0026_B769"), 0, []).Id);
    }

    [Fact]
    public void Un_disque_sans_nom_ni_numero_de_serie_est_quand_meme_distingue()
    {
        Assert.Equal(("Disk 2", "/disk/2"), (DiskReader.Describe(new byte[40], 2, []).Name, DiskReader.Describe(new byte[40], 2, []).Id));

        // Position du texte au-delà de la réponse : ignorée.
        var corrupted = new byte[40];
        corrupted.AsSpan(12, 16).Fill(0xFF);
        Assert.Equal("Disk 1", DiskReader.Describe(corrupted, 1, []).Name);
    }

    private static byte[] Counters(long read, long written, long readTime, long writeTime, long idle, long time)
    {
        var bytes = new byte[88];
        foreach (var (position, value) in new[] { (0, read), (8, written), (16, readTime), (24, writeTime), (32, idle), (56, time) })
        {
            BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(position), value);
        }

        return bytes;
    }

    private static byte[] Description(string model, string serial)
    {
        var bytes = new byte[40 + model.Length + 1 + serial.Length + 1];
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(24), 40 + model.Length + 1);
        Encoding.ASCII.GetBytes(model, bytes.AsSpan(40));
        Encoding.ASCII.GetBytes(serial, bytes.AsSpan(40 + model.Length + 1));
        return bytes;
    }
}
