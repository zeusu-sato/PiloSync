using System.Text;
using PiloSync.Protocol;
namespace PiloSync.Core;

public sealed record DeviceEncodingResult(uint? FeatureValue, string Hint, Encoding Detected);
public static class DeviceEncoding
{
    public static DeviceEncodingResult Detect(DlpClient dlp, uint? feature, byte[] userName)
    {
        if (feature is not (1 or 2 or 3 or 7)) return new(feature, feature is 4 or 5 or 8 ? "確認不要" : "未確認", PalmText.Encoding);
        var original = dlp.TextEncoding;
        try
        {
            dlp.TextEncoding = PalmText.PalmLatin;
            var names = dlp.ReadDBList().Select(db => db.Name).Where(name =>
                name.Contains("J-OS", StringComparison.OrdinalIgnoreCase) || name.Contains("JOS", StringComparison.OrdinalIgnoreCase) || HasKana(PalmText.Encode(name, PalmText.PalmLatin))).Take(3).ToArray();
            bool found = names.Length > 0 || HasKana(userName);
            return new(feature, found ? $"あり（{(names.Length > 0 ? string.Join("、", names) : "ユーザー名")}）" : "なし", found ? PalmText.Encoding : PalmText.PalmLatin);
        }
        catch (DlpException) { return new(feature, "未確認", PalmText.Encoding); }
        finally { dlp.TextEncoding = original; }
    }
    private static bool HasKana(byte[] bytes)
    {
        for (int i = 0; i + 1 < bytes.Length; i++)
            if ((bytes[i] == 0x82 && bytes[i + 1] is >= 0x9f and <= 0xf1) || (bytes[i] == 0x83 && bytes[i + 1] is >= 0x40 and <= 0x96)) return true;
        return false;
    }
}
