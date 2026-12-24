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

        Assert.Equal(expected, DiskReader.Temperature(answer));
        Assert.Equal(double.NaN, DiskReader.Temperature(answer.AsSpan(0, 20)));
    }

    [Fact]
    public void Un_disque_garde_son_identifiant_quand_Windows_le_renumerote()
    {
        var description = Description("KINGSTON SNV2S1000G   ", "  0026_B768");

        Assert.Equal("KINGSTON SNV2S1000G", DiskReader.Describe(description, 0, 47).Name);
        Assert.Equal(DiskReader.Describe(description, 0, 47).Id, DiskReader.Describe(description, 3, 47).Id);
        Assert.NotEqual(DiskReader.Describe(description, 0, 47).Id, DiskReader.Describe(Description("KINGSTON SNV2S1000G", "0026_B769"), 0, 47).Id);
    }

    [Fact]
    public void Un_disque_sans_nom_ni_numero_de_serie_est_quand_meme_distingue()
    {
        Assert.Equal(("Disk 2", "/disk/2"), (DiskReader.Describe(new byte[40], 2, 40).Name, DiskReader.Describe(new byte[40], 2, 40).Id));

        // Position du texte au-delà de la réponse : ignorée.
        var corrupted = new byte[40];
        corrupted.AsSpan(12, 16).Fill(0xFF);
        Assert.Equal("Disk 1", DiskReader.Describe(corrupted, 1, 40).Name);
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
