using System.Text;
namespace PiloSync.Protocol;

public static class PalmText
{
    static PalmText() { System.Text.Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); Encoding = System.Text.Encoding.GetEncoding(932); }
    public static Encoding Encoding { get; }
    public static Encoding PalmLatin { get; } = new PalmLatinEncoding();
    public static Encoding? FromName(string? name) => name?.ToLowerInvariant() switch { "cp932" => Encoding, "palmlatin" => PalmLatin, _ => null };
    public static string? NameOf(Encoding encoding) => encoding is PalmLatinEncoding ? "palmlatin" : encoding?.CodePage == 932 ? "cp932" : null;
    public static string Decode(ReadOnlySpan<byte> bytes) => Decode(bytes, Encoding);
    public static string Decode(ReadOnlySpan<byte> bytes, Encoding encoding) { int end = bytes.IndexOf((byte)0); return encoding.GetString(end < 0 ? bytes : bytes[..end]); }
    public static byte[] Encode(string text) => Encode(text, Encoding);
    public static byte[] Encode(string text, Encoding encoding) => encoding.GetBytes(text);
}
