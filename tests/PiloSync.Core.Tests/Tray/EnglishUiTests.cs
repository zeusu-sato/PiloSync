using System.Globalization;
using PiloSync.Cli;
using PiloSync.Protocol;
using Xunit;

namespace PiloSync.Core.Tests;

public sealed class EnglishUiTests : IDisposable
{
    private readonly CultureInfo previous = CultureInfo.CurrentUICulture;
    public EnglishUiTests() => CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
    public void Dispose() => CultureInfo.CurrentUICulture = previous;

    [Theory]
    [InlineData("v2026.1213x", null, "PiloSync v2026.1213x")]
    [InlineData("v2026.1213x", "1213x", "PiloSync v2026.1213x")]
    [InlineData("v2026.1213x", "1212a", "PiloSync 1212a / cli v2026.1213x")]
    [InlineData(null, null, "PiloSync Development build")]
    public void Versions(string? tag, string? launcher, string expected) => Assert.Equal(expected, TrayHost.FormatVersion(tag, launcher, "Development build"));
    [Fact]
    public void NewMenuTextHasEnglishResources()
    {
        var resources = new System.Resources.ResourceManager("PiloSync.Cli.Strings.Tray", typeof(TrayHost).Assembly);
        var english = CultureInfo.GetCultureInfo("en-US");
        Assert.Equal("Switch back to HotSync Manager", resources.GetString("SwitchBack", english));
        Assert.Equal("Open Install Folder", resources.GetString("OpenInstall", english));
        Assert.Equal("Open Backup Folder", resources.GetString("OpenBackup", english));
        Assert.Equal("Paused", resources.GetString("Paused", english));
        Assert.Equal("Resumed", resources.GetString("Resumed", english));
    }

    [Fact]
    public void UsbDriverStatusUsesEnglish()
    {
        var status = new TrayStatus();
        Assert.Equal("PiloSync: Ready / USB driver blocked by memory integrity", status.Snapshot(usbDriver: UsbDriverStatus.MemoryIntegrity).Text);
        Assert.Equal("PiloSync: Ready / USB driver missing", status.Snapshot(usbDriver: UsbDriverStatus.Missing).Text);
        Assert.Equal("PiloSync: Paused / Installing USB driver", status.Snapshot(true, usbDriver: UsbDriverStatus.Installing).Text);
    }
    [Fact]
    public void TooltipSingleAndMultiple()
    {
        var status = new TrayStatus();
        Assert.Equal("PiloSync: Ready", status.Snapshot().Text);
        Assert.Equal("PiloSync: Paused / Restore Prism next", status.Snapshot(true, "Prism").Text);
        using var first = status.Begin("Vx");
        Assert.Equal("PiloSync: Vx syncing", status.Snapshot().Text);
        first.Report(new(SyncPhase.Backup, 12, 36, "Pokemon Red"));
        Assert.Equal("PiloSync: Vx Backing up 12/36 Pokemon Red", status.Snapshot().Text);
        first.Report(new(SyncPhase.Install, 2, 0, "A.pdb"));
        Assert.Equal("PiloSync: Vx Installing #2 A.pdb", status.Snapshot().Text);
        using var second = status.Begin("Z22"); second.Report(new(SyncPhase.Restore, 1, 20, "Data"));
        Assert.Equal("PiloSync: 2 devices syncing / Vx Install #2 / Z22 Restore 1/20", status.Snapshot().Text);
    }
    [Fact]
    public void TooltipIsTruncated()
    {
        var status = new TrayStatus(); using var session = status.Begin(new string('a', 200));
        string text = status.Snapshot().Text; Assert.Equal(TrayStatus.TextLimit, text.Length); Assert.EndsWith("…", text);
    }
    [Fact]
    public void NotificationBodies()
    {
        Assert.Equal("Vx: Succeeded", SyncNotice.Body("Vx", false, SyncOutcome.Success, ""));
        Assert.Equal("Vx: Restore succeeded", SyncNotice.Body("Vx", true, SyncOutcome.Success, ""));
        Assert.Equal("Vx: Failed. Disconnected", SyncNotice.Body("Vx", false, SyncOutcome.Failed, "Disconnected"));
        Assert.StartsWith("Vx: Succeeded, but some items couldn't be written.", SyncNotice.Body("Vx", false, SyncOutcome.Warning, "x"));
        Assert.Equal("This device has no name. To restore it, right-click the tray icon and choose Restore Device…", SyncNotice.Body("", false, SyncOutcome.UnregisteredDevice, "ignored"));
    }
}
