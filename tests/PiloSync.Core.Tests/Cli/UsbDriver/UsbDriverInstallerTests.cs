using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using PiloSync.Cli.UsbDriver;
using Xunit;

namespace PiloSync.Core.Tests;

public sealed class UsbDriverInstallerTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "pilosync-driver-" + Guid.NewGuid().ToString("N"));
    private static readonly string[] Names = ["AceecaUSBDx64.cat", "AceecaUSBDx64.inf", "AceecaUSBDx64.sys"];
    private static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data));
    private static (byte[] zip, Dictionary<string, string> hashes) Package()
    {
        using var memory = new MemoryStream();
        var hashes = new Dictionary<string, string>();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, true))
        {
            foreach (string name in Names.Concat(["extra.pdf", "USBPort.dll", "../escape"]))
            {
                byte[] data = Encoding.UTF8.GetBytes(name);
                using var stream = archive.CreateEntry(name).Open(); stream.Write(data);
                if (Names.Contains(name)) hashes[name] = Hash(data);
            }
        }
        return (memory.ToArray(), hashes);
    }
    private UsbDriverInstaller Installer(byte[] zip, Dictionary<string, string> hashes, Func<ProcessStartInfo, int>? start = null, string? zipHash = null) =>
        new(() => Task.FromResult(zip), start ?? (_ => 0), directory, zipHash ?? Hash(zip), hashes);

    [Fact]
    public async Task ZipMismatchStopsBeforeExtraction()
    {
        var (zip, hashes) = Package(); bool started = false;
        var result = await Installer(zip, hashes, _ => { started = true; return 0; }, new string('0', 64)).InstallAsync(_ => { });
        Assert.Equal(UsbDriverResult.DownloadFailed, result); Assert.False(started); Assert.False(Directory.Exists(directory));
    }
    [Fact]
    public async Task FileMismatchCleansExtractedFiles()
    {
        var (zip, hashes) = Package(); hashes[Names[1]] = new string('0', 64);
        var result = await Installer(zip, hashes).InstallAsync(_ => { });
        Assert.Equal(UsbDriverResult.InstallFailed, result); Assert.Empty(Directory.GetFiles(directory));
    }
    [Theory]
    [InlineData(0, UsbDriverResult.Installed)] [InlineData(3010, UsbDriverResult.Installed)]
    [InlineData(1641, UsbDriverResult.Installed)] [InlineData(259, UsbDriverResult.InstallFailed)]
    [InlineData(1, UsbDriverResult.InstallFailed)]
    public async Task ExtractsOnlyRequiredFilesAndChecksExitCode(int code, UsbDriverResult expected)
    {
        var (zip, hashes) = Package(); ProcessStartInfo? info = null; var logs = new List<string>();
        var result = await Installer(zip, hashes, value => { info = value; return code; }).InstallAsync(logs.Add);
        Assert.Equal(expected, result); Assert.Equal(Names.Order(), Directory.GetFiles(directory).Select(Path.GetFileName).Order());
        Assert.NotNull(info); Assert.True(info.UseShellExecute); Assert.Equal("runas", info.Verb);
        Assert.Equal(ProcessWindowStyle.Hidden, info.WindowStyle); Assert.Contains(Path.GetFullPath(Path.Combine(directory, Names[1])), info.Arguments);
        Assert.Contains(logs, line => line.Contains(code.ToString(CultureInfo.InvariantCulture)));
    }
    [Fact]
    public async Task CancellationIsReported()
    {
        var (zip, hashes) = Package();
        Assert.Equal(UsbDriverResult.Cancelled, await Installer(zip, hashes, _ => throw new Win32Exception(1223)).InstallAsync(_ => { }));
    }
    [Fact]
    public async Task HttpFailureIsReported()
    {
        var logs = new List<string>();
        var installer = new UsbDriverInstaller(() => throw new HttpRequestException("HTTP 404"), directory: directory);
        Assert.Equal(UsbDriverResult.DownloadFailed, await installer.InstallAsync(logs.Add)); Assert.Contains("404", Assert.Single(logs));
    }
    [Fact]
    public void InstalledDetectionChecksOemFilesCaseInsensitively()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "other.inf"), "AceecaUSBDx64.sys");
        File.WriteAllText(Path.Combine(directory, "oem1.inf"), "unrelated");
        Assert.False(UsbDriverInstaller.IsInstalled(directory));
        File.WriteAllText(Path.Combine(directory, "oem2.inf"), "ACEECAUSBDX64.SYS");
        Assert.True(UsbDriverInstaller.IsInstalled(directory));
    }
    [Theory] [InlineData("ja-JP", UsbDriverInstaller.JapaneseGuideUrl)] [InlineData("en-US", UsbDriverInstaller.EnglishGuideUrl)]
    public void GuideUsesUiCulture(string culture, string expected)
    {
        var previous = CultureInfo.CurrentUICulture;
        try { CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture); Assert.Equal(expected, UsbDriverInstaller.GuideUrl); }
        finally { CultureInfo.CurrentUICulture = previous; }
    }
    public void Dispose() { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
}
