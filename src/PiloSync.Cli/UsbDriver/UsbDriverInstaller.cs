using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;

namespace PiloSync.Cli.UsbDriver;

public enum UsbDriverResult { Installed, Cancelled, DownloadFailed, InstallFailed }

public sealed class UsbDriverInstaller
{
    public const string DownloadUrl = "https://palmdb.net/content/files/tools-drivers/aceeca-usb-drivers/DVR_WINX64_USB_GN4-GN5_20110322.zip";
    public const string JapaneseGuideUrl = "https://github.com/zeusu-sato/PiloSync/blob/main/README.ja.md#usb-%E3%83%89%E3%83%A9%E3%82%A4%E3%83%90%E3%83%BC";
    public const string EnglishGuideUrl = "https://github.com/zeusu-sato/PiloSync#usb-driver";
    private const string ZipHash = "2E92E45498232EFA8D2B4897373B72C022DAA00C817368D4F00FA525C5798A88";
    private static readonly IReadOnlyDictionary<string, string> Hashes = new Dictionary<string, string>
    {
        ["AceecaUSBDx64.cat"] = "F0D0FDBD74082C6DEA153ED613BCD0F7D1F5BF25FC1B4952A2CE11EE8885ECCF",
        ["AceecaUSBDx64.inf"] = "A1EA67193CBEFA0DEC25AE4DBBEDD1CED6D3E23B58373EE0FFF9806B6EBEA8F4",
        ["AceecaUSBDx64.sys"] = "0EC3E2B1C288702360C34433819D014522CEE01BA482A4E4546C8D056C151565"
    };
    private readonly Func<Task<byte[]>> download;
    private readonly Func<ProcessStartInfo, int> start;
    private readonly string directory, zipHash;
    private readonly IReadOnlyDictionary<string, string> hashes;

    public UsbDriverInstaller(Func<Task<byte[]>>? download = null, Func<ProcessStartInfo, int>? start = null,
        string? directory = null, string? zipHash = null, IReadOnlyDictionary<string, string>? hashes = null)
    {
        this.download = download ?? DownloadAsync;
        this.start = start ?? Start;
        this.directory = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PiloSync", "UsbDriver");
        this.zipHash = zipHash ?? ZipHash;
        this.hashes = hashes ?? Hashes;
    }

    public static string GuideUrl => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ja" ? JapaneseGuideUrl : EnglishGuideUrl;

    public static bool IsInstalled(string? infDirectory = null)
    {
        string path = infDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF");
        if (!Directory.Exists(path)) return false;
        foreach (string file in Directory.EnumerateFiles(path, "oem*.inf"))
        {
            try { if (File.ReadAllText(file).Contains("AceecaUSBDx64.sys", StringComparison.OrdinalIgnoreCase)) return true; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return false;
    }

    public async Task<UsbDriverResult> InstallAsync(Action<string> log)
    {
        byte[] zip;
        try
        {
            zip = await download();
            if (!Matches(zip, zipHash)) throw new InvalidDataException("zip の SHA-256 が一致しません");
        }
        catch (Exception ex) { log($"USB ドライバーの取得に失敗しました: {ex.Message}"); return UsbDriverResult.DownloadFailed; }
        var written = new List<string>();
        try
        {
            Directory.CreateDirectory(directory);
            using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
            foreach (var pair in hashes)
            {
                var entries = archive.Entries.Where(e => e.FullName == pair.Key).ToArray();
                if (entries.Length != 1 || pair.Key.Contains('/') || pair.Key.Contains('\\')) throw new InvalidDataException($"ファイルが不正です: {pair.Key}");
                string path = Path.GetFullPath(Path.Combine(directory, pair.Key));
                written.Add(path);
                using (var input = entries[0].Open()) using (var output = File.Create(path)) input.CopyTo(output);
                if (!Matches(File.ReadAllBytes(path), pair.Value)) throw new InvalidDataException($"SHA-256 が一致しません: {pair.Key}");
            }
        }
        catch (Exception ex)
        {
            foreach (string path in written) { try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            log($"USB ドライバーの展開・検証に失敗しました: {ex.Message}"); return UsbDriverResult.InstallFailed;
        }
        try
        {
            string system = !Environment.Is64BitProcess && Environment.Is64BitOperatingSystem
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Sysnative") : Environment.SystemDirectory;
            var info = new ProcessStartInfo(Path.Combine(system, "pnputil.exe"), $"/add-driver \"{Path.GetFullPath(Path.Combine(directory, "AceecaUSBDx64.inf"))}\" /install")
            { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
            int code = start(info);
            log($"USB ドライバーの導入: 終了コード {code}");
            return code is 0 or 3010 or 1641 or 259 ? UsbDriverResult.Installed : UsbDriverResult.InstallFailed;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { log("USB ドライバーの導入はキャンセルされました"); return UsbDriverResult.Cancelled; }
        catch (Exception ex) { log($"USB ドライバーの導入に失敗しました: {ex.Message}"); return UsbDriverResult.InstallFailed; }
    }

    private static bool Matches(byte[] bytes, string expected) => Convert.ToHexString(SHA256.HashData(bytes)).Equals(expected, StringComparison.OrdinalIgnoreCase);
    private static async Task<byte[]> DownloadAsync()
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("PiloSync/" + (typeof(UsbDriverInstaller).Assembly.GetName().Version?.ToString(3) ?? "1.0.0"));
        using var response = await client.GetAsync(DownloadUrl);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync();
    }
    private static int Start(ProcessStartInfo info) { using var process = Process.Start(info) ?? throw new InvalidOperationException("pnputil を起動できません"); process.WaitForExit(); return process.ExitCode; }
}
