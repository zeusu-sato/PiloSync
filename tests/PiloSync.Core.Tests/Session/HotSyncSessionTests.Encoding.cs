using System.Buffers.Binary;
using PiloSync.Cli;
using PiloSync.Protocol;
using Xunit;

namespace PiloSync.Core.Tests;

public sealed partial class HotSyncSessionTests
{
    private sealed class EncodingDevice(uint feature, uint id, byte[] name, bool database = false) : IPacketTransport
    {
        private readonly Device fallback = new();
        private byte[] request = [];
        public List<byte[]> Requests { get; } = [];
        public void Send(ReadOnlySpan<byte> data) { request = data.ToArray(); Requests.Add(request); fallback.Send(data); }
        public byte[] Receive()
        {
            if (request[0] == 0x12) { var reply = DlpFixtures.VersionReply(); reply[reply.Length - 5] = 1; return reply; }
            if (request[0] == 0x38)
            {
                var value = new byte[4]; BinaryPrimitives.WriteUInt32BigEndian(value, feature);
                return DlpFixtures.Reply(0x38, value);
            }
            if (request[0] == 0x10)
            {
                var user = new byte[31 + name.Length]; BinaryPrimitives.WriteUInt32BigEndian(user, id);
                user[28] = (byte)(name.Length + 1); name.CopyTo(user, 30);
                return DlpFixtures.Reply(0x10, user);
            }
            if (request[0] == 0x16)
            {
                if (database && Requests.Count(r => r[0] == 0x16) > 1 && (request[4] & 0x40) == 0)
                {
                    byte[] page = DbFixtures.DatabasePage("Agenda Cafe"); page[^2] = 0xe9;
                    return DlpFixtures.Reply(0x16, page);
                }
                return DlpFixtures.Reply(0x16, error: 5);
            }
            return fallback.Receive();
        }
    }

    [Fact]
    public void ExistingAccountWithoutEncodingFileUsesSystemDefault()
    {
        var lines = new List<string>(); var device = new EncodingDevice(3, 300, "User"u8.ToArray());
        Assert.True(HotSyncSession.Run(new(device), Registry(), lines.Add, () => Assert.Fail("abort"), schedulePath: Path.Combine(root, "schedule.json")));
        Assert.False(File.Exists(Path.Combine(root, "User", "PiloSync-Encoding.txt")));
        Console.WriteLine(Assert.Single(lines, line => line.Contains("文字コード：")));
        var store = new AccountStore(root);
        string expected = AccountEncoding.Read(store, Assert.Single(store.Data.Users)) == PalmText.Encoding ? "CP932" : "PalmLatin";
        Assert.Contains(lines, line => line.Contains($"使用={expected}（既存アカウント）"));
    }
    [Fact]
    public void NewLatinAccountPreservesNameAndWritesLatinUserInfo()
    {
        var store = new AccountStore(root); store.Save();
        var device = new EncodingDevice(3, 999, [0x4a, 0x6f, 0x73, 0xe9]); var lines = new List<string>();
        Assert.True(HotSyncSession.Run(new(device), new FakePalmRegistry { DataPath = root, PcId = 123 }, lines.Add, () => Assert.Fail("abort"), schedulePath: Path.Combine(root, "schedule.json")));
        var account = Assert.Single(new AccountStore(root).Data.Users);
        Assert.Equal("José", account.Name);
        Assert.Equal("palmlatin", File.ReadAllText(Path.Combine(root, account.Folder, "PiloSync-Encoding.txt")));
        Console.WriteLine(Assert.Single(lines, line => line.Contains("文字コード：")));
        Assert.Contains(lines, line => line.Contains("判別=PalmLatin / 使用=PalmLatin（新しいアカウント）"));
        Assert.Contains(device.Requests.Where(r => r[0] == 0x11), r => r.AsSpan().IndexOf(new byte[] { 0x4a, 0x6f, 0x73, 0xe9, 0 }) >= 0);
    }
    [Fact]
    public void SecondSyncBacksUpDatabaseWithLatinName()
    {
        new AccountStore(root).Save();
        var registry = new FakePalmRegistry { DataPath = root, PcId = 123 };
        byte[] name = [0x4a, 0x6f, 0x73, 0xe9];
        Assert.True(HotSyncSession.Run(new(new EncodingDevice(3, 999, name)), registry, _ => { }, () => Assert.Fail("abort"), schedulePath: Path.Combine(root, "schedule.json")));
        var account = Assert.Single(new AccountStore(root).Data.Users);
        var device = new EncodingDevice(3, account.Id, name, database: true);
        Assert.True(HotSyncSession.Run(new(device), registry, _ => { }, () => Assert.Fail("abort"), schedulePath: Path.Combine(root, "schedule.json")));
        string path = Path.Combine(root, account.Folder, "Backup", "Agenda Café.pdb");
        byte[] bytes = File.ReadAllBytes(path);
        Assert.Contains((byte)0xe9, bytes[..32]);
        using var input = new MemoryStream(bytes);
        Assert.Equal("Agenda Café", PalmDbFile.Read(input, PalmText.PalmLatin).Name);
    }
    [Fact]
    public void NewAccountWithJapaneseFeatureUsesCp932()
    {
        new AccountStore(root).Save();
        var device = new EncodingDevice(5, 999, "User"u8.ToArray());
        Assert.True(HotSyncSession.Run(new(device), new FakePalmRegistry { DataPath = root, PcId = 123 }, _ => { }, () => Assert.Fail("abort"), schedulePath: Path.Combine(root, "schedule.json")));
        var account = Assert.Single(new AccountStore(root).Data.Users);
        Assert.Equal("cp932", File.ReadAllText(Path.Combine(root, account.Folder, "PiloSync-Encoding.txt")));
    }
}






