using PiloSync.Cli;
using Xunit;

namespace PiloSync.Core.Tests;

public sealed class SendToShortcutTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "PiloSyncSendTo-" + Guid.NewGuid().ToString("N"));
    private string Bin => Path.Combine(root, "bin");
    private string SendTo => Path.Combine(root, "SendTo");
    private string Own => Path.Combine(Bin, "PiloSync.exe");
    private string Other => Path.Combine(Bin, "Other.exe");
    public SendToShortcutTests()
    {
        Directory.CreateDirectory(Bin); Directory.CreateDirectory(SendTo);
        File.WriteAllBytes(Own, [0]); File.WriteAllBytes(Other, [0]);
    }
    public void Dispose() { try { Directory.Delete(root, true); } catch (IOException) { } }

    private string Link(string name, string target)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        string path = Path.Combine(SendTo, name + ".lnk");
        dynamic link = shell.CreateShortcut(path); link.TargetPath = target; link.Save();
        return path;
    }
    private string Target(string path)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        return ((dynamic)shell.CreateShortcut(path)).TargetPath;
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
}
