using System.Runtime.InteropServices;
using System.Text;

namespace PcSensorStudio.HWiNFO.Interop;

/// <summary>
/// Décode les champs texte de longueur fixe (terminés par un octet nul) de la mémoire partagée.
/// </summary>
/// <remarks>
/// Les champs historiques sont dans la page de code ANSI du système (par exemple « °C » y est codé 0xB0) :
/// les lire en UTF-8 donne « �C ». Les champs UTF-8 ajoutés en v2 sont donc préférés lorsqu'ils existent.
/// </remarks>
internal static partial class HwinfoTextDecoder
{
    private static readonly Lazy<Encoding> AnsiEncoding = new(CreateAnsiEncoding);

    public static string DecodeUtf8(ReadOnlySpan<byte> field) => Encoding.UTF8.GetString(TrimAtNull(field));

    public static string DecodeAnsi(ReadOnlySpan<byte> field) => AnsiEncoding.Value.GetString(TrimAtNull(field));

    private static ReadOnlySpan<byte> TrimAtNull(ReadOnlySpan<byte> field)
    {
        var end = field.IndexOf((byte)0);
        return end < 0 ? field : field[..end];
    }

    private static Encoding CreateAnsiEncoding()
    {
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding((int)GetACP());
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            // Page de code inconnue : Latin-1 reste correct pour l'ASCII et pour « ° ».
            return Encoding.Latin1;
        }
    }

    [LibraryImport("kernel32.dll")]
    private static partial uint GetACP();
}
