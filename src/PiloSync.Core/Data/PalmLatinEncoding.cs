using System.Text;

namespace PiloSync.Protocol;

public sealed class PalmLatinEncoding : Encoding
{
    private static readonly char[] Table = BuildTable();
    private static char[] BuildTable()
    {
        var table = Enumerable.Range(0, 256).Select(i => (char)i).ToArray();
        const string special = "€\u0081‚ƒ„…†‡ˆ‰Š‹Œ\u008dŽ\u008f\u0090‘’“”•–—˜™š›œ\u009džŸ";
        special.CopyTo(0, table, 0x80, special.Length);
        return table;
    }
    public override int GetByteCount(char[] chars, int index, int count) => count;
    public override int GetCharCount(byte[] bytes, int index, int count) => count;
    public override int GetMaxByteCount(int charCount) => charCount;
    public override int GetMaxCharCount(int byteCount) => byteCount;
    public override int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex)
    {
        for (int i = 0; i < charCount; i++)
        {
            int value = Array.IndexOf(Table, chars[charIndex + i]);
            bytes[byteIndex + i] = value < 0 ? (byte)'?' : (byte)value;
        }
        return charCount;
    }
    public override int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex)
    {
        for (int i = 0; i < byteCount; i++) chars[charIndex + i] = Table[bytes[byteIndex + i]];
        return byteCount;
    }
}
