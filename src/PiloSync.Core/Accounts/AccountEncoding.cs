using System.Text;
using System.Runtime.InteropServices;
using PiloSync.Protocol;
namespace PiloSync.Core;

public static class AccountEncoding
{
    private const string FileName = "PiloSync-Encoding.txt";
    [DllImport("kernel32.dll")]
    private static extern uint GetACP();
    public static Encoding Read(AccountStore store, PalmAccount account, Func<uint>? getAnsiCodePage = null)
    {
        try { return PalmText.FromName(File.ReadAllText(Path.Combine(store.GetUserFolder(account), FileName)).Trim()) ?? PalmText.Encoding; }
        catch (FileNotFoundException) { return DefaultEncoding(getAnsiCodePage); }
        catch (DirectoryNotFoundException) { return DefaultEncoding(getAnsiCodePage); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { return PalmText.Encoding; }
    }
    private static Encoding DefaultEncoding(Func<uint>? getAnsiCodePage) =>
        (getAnsiCodePage?.Invoke() ?? (OperatingSystem.IsWindows() ? GetACP() : 932)) == 932 ? PalmText.Encoding : PalmText.PalmLatin;
    public static void Write(AccountStore store, PalmAccount account, Encoding encoding)
    {
        string folder = store.GetUserFolder(account);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, FileName), PalmText.NameOf(encoding) ?? "cp932", new UTF8Encoding(false));
    }
}
