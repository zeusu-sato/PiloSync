using PiloSync.Cli;
using Xunit;

namespace PiloSync.Core.Tests;

[Collection("Accounts")]
public sealed class InitialSetupTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "PiloSync-setup-" + Guid.NewGuid().ToString("N"));
    private string Target => Path.Combine(AppFolder.Resolve(root), "Palm OS Desktop");
    public InitialSetupTests() => Directory.CreateDirectory(root);
    public void Dispose() => Directory.Delete(root, true);
    [Fact] public void RestoreRequiresAnExistingBackupFile()
    {
        var store = new AccountStore(root); Assert.False(TrayHost.HasBackups(store));
        store.Data.Users.Add(new() { Id = 1, Name = "User", Folder = "User" }); Assert.False(TrayHost.HasBackups(store));
        string backup = Path.Combine(root, "User", "Backup"); Directory.CreateDirectory(backup); Assert.False(TrayHost.HasBackups(store));
        File.WriteAllText(Path.Combine(backup, "data.pdb"), "test"); Assert.True(TrayHost.HasBackups(store));
    }
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void ExistingPathIsUnchangedEvenWithoutUsers(bool hasUsers)
    {
        string stock = Path.Combine(root, "stock"); Directory.CreateDirectory(stock);
        if (hasUsers) new AccountStore(stock).Save();
        var registry = new FakePalmRegistry { DataPath = stock }; var lines = new List<string>();
        InitialSetup.Ensure(registry, root, lines.Add);
        Assert.Equal(stock, registry.DataPath); Assert.Empty(lines); Assert.False(Directory.Exists(Target));
        Assert.Equal(hasUsers, File.Exists(Path.Combine(stock, "users.dat")));
    }
    [Fact]
    public void CreatesEmptyUsersOnce()
    {
        var registry = new FakePalmRegistry(); var lines = new List<string>();
        InitialSetup.Ensure(registry, root, lines.Add);
        Assert.Equal(Target, registry.DataPath);
        string path = Path.Combine(Target, "users.dat"); byte[] before = File.ReadAllBytes(path);
        Assert.Empty(UsersDat.Read(before).Users);
        Assert.Single(lines); Assert.StartsWith("初期設定を作成しました：", lines[0]);
        InitialSetup.Ensure(registry, root, lines.Add);
        Assert.Single(lines); Assert.Equal(before, File.ReadAllBytes(path));
    }
    [Fact]
    public void ExistingUsersWithoutPathAreUntouched()
    {
        Directory.CreateDirectory(Target); string path = Path.Combine(Target, "users.dat");
        byte[] before = [42, 17, 3]; File.WriteAllBytes(path, before);
        var registry = new FakePalmRegistry(); var lines = new List<string>();
        InitialSetup.Ensure(registry, root, lines.Add);
        Assert.Equal(Target, registry.DataPath); Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Empty(lines);
        Assert.Single(Directory.GetFiles(Target));
    }
    [Fact]
    public void RegistryWriteFailurePreservesCreatedUsers()
    {
        var registry = new FailingRegistry(); var lines = new List<string>();
        InitialSetup.Ensure(registry, root, lines.Add);
        Assert.Null(registry.DataPath); Assert.True(File.Exists(Path.Combine(Target, "users.dat")));
        Assert.Contains(lines, line => line.Contains("警告：") && line.Contains("書き込み失敗"));
        var retry = new FakePalmRegistry(); InitialSetup.Ensure(retry, root, lines.Add);
        Assert.Equal(Target, retry.DataPath); Assert.Empty(new AccountStore(Target).Data.Users);
    }
    [Fact]
    public void ScheduleMigratesUsingDefaultFolderWithoutCorePath()
    {
        Directory.CreateDirectory(Target);
        var store = new AccountStore(Target);
        store.Data.Users.Add(new() { Id = 300, Name = "User", Folder = "User" }); store.Save();
        string schedule = Path.Combine(root, "schedule.json"); File.WriteAllText(schedule, "{\"times\":[\"1:00\"]}");
        var registry = new FakePalmRegistry();
        Assert.Equal(0, ScheduleCommand.Run(["schedule", "off", "User"], schedule, TextWriter.Null, () => ScheduleCommand.Accounts(registry, root, _ => { })));
        Assert.Equal(Target, registry.DataPath);
        Assert.Equal(ScheduleDeviceState.Off, HotSyncSchedule.LoadSettings(schedule).StateFor("User"));
    }
    public sealed class FailingRegistry : IPalmRegistry
    {
        public string? DataPath { get => null; set => throw new IOException("書き込み失敗"); }
        public uint? StockPcId => null;
        public uint? PcId { get; set; }
        public MigrationRecord? Migration { get; set; }
        public uint? ReadInstallFlags(uint id) => null;
        public void WriteInstallFlags(uint id, uint flags) { }
    }
}
