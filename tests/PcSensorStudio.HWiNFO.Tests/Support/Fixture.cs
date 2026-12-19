using System.Buffers.Binary;

namespace PcSensorStudio.HWiNFO.Tests.Support;

/// <summary>Accès à la capture réelle de la mémoire partagée de HWiNFO.</summary>
internal static class Fixture
{
    private static readonly Lazy<byte[]> Capture = new(() =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "hwinfo-sm2-capture.bin")));

    /// <summary>Copie modifiable de la capture.</summary>
    public static byte[] LoadCapture() => (byte[])Capture.Value.Clone();

    public static void WriteInt64(byte[] data, int offset, long value) =>
        BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(offset), value);

    public static void WriteUInt32(byte[] data, int offset, uint value) =>
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(offset), value);

    public static void WriteDouble(byte[] data, int offset, double value) =>
        BinaryPrimitives.WriteDoubleLittleEndian(data.AsSpan(offset), value);

    public static uint ReadUInt32(byte[] data, int offset) =>
        BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset));
}
