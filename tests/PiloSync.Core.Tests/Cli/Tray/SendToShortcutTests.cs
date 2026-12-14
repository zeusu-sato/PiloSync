using PiloSync.Cli;
using Xunit;

namespace PiloSync.Core.Tests;

public sealed class SendToShortcutTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "PiloSyncSendTo-" + Guid.NewGuid().ToString("N"));
    private readonly System.Globalization.CultureInfo previous = System.Globalization.CultureInfo.CurrentUICulture;
    private string Bin => Path.Combine(root, "bin");
    private string SendTo => Path.Combine(root, "SendTo");
    private string Own => Path.Combine(Bin, "PiloSync.exe");
    private string Other => Path.Combine(Bin, "Other.exe");
    public SendToShortcutTests()
    {
        System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo("ja-JP");
        Directory.CreateDirectory(Bin); Directory.CreateDirectory(SendTo);
        File.WriteAllBytes(Own, [0]); File.WriteAllBytes(Other, [0]);
    }
    public void Dispose() { System.Globalization.CultureInfo.CurrentUICulture = previous; try { Directory.Delete(root, true); } catch (IOException) { } }

    private string Link(string name, string target)
    {
        string path = Path.Combine(SendTo, name + ".lnk");
        SendToShortcut.Write(path, target, Bin, target + ",0", "");
        return path;
    }
    private static string Target(string path) => SendToShortcut.ReadTarget(path);

    [Fact] public void ExistsAndRemoveOnlyAffectOurShortcut()
    {
        string current = SendToShortcut.Paths(Bin, SendTo).Shortcut;
        Assert.False(SendToShortcut.Exists(Bin, SendTo));
        Link(Path.GetFileNameWithoutExtension(current), Other);
        Assert.False(SendToShortcut.Exists(Bin, SendTo)); SendToShortcut.Remove(Bin, SendTo); Assert.True(File.Exists(current));
        File.Delete(current); SendToShortcut.Create(Bin, SendTo);
        Assert.True(SendToShortcut.Exists(Bin, SendTo)); SendToShortcut.Remove(Bin, SendTo); Assert.False(File.Exists(current));
    }

    [Fact]
    public void RemovesOldAndOtherLanguageShortcutsToPiloSync()
    {
        string[] names = ["PiloSync（Palm にインストール）", "PiloSync - Install to Palm"];
        foreach (string name in names) Link(name, Own);
        string created = SendToShortcut.Create(Bin, SendTo);
        Assert.All(names, name => Assert.False(File.Exists(Path.Combine(SendTo, name + ".lnk"))));
        Assert.Equal(Own, Target(created), ignoreCase: true);
    }
    [Fact]
    public void KeepsOldShortcutsToOtherApplications()
    {
        string legacy = Link("PiloSync（Palm にインストール）", Other), english = Link("PiloSync - Install to Palm", Other);
        string created = SendToShortcut.Create(Bin, SendTo);
        Assert.True(File.Exists(legacy)); Assert.True(File.Exists(english));
        Assert.Equal(Own, Target(created), ignoreCase: true);
    }
    [Fact]
    public void KeepsOtherApplicationShortcutWithCurrentName()
    {
        string current = SendToShortcut.Paths(Bin, SendTo).Shortcut;
        Link(Path.GetFileNameWithoutExtension(current), Other);
        Assert.Throws<IOException>(() => SendToShortcut.Create(Bin, SendTo));
        Assert.Equal(Other, Target(current), ignoreCase: true);
    }
    [Fact]
    public void SavesAndReadsNamesOutsideTheAnsiCodePage()
    {
        string path = Link("PiloSync ภาษาไทย Ωψ", Own);
        Assert.True(File.Exists(path));
        Assert.Equal(Own, Target(path), ignoreCase: true);
    }
}
