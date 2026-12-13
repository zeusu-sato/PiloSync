using System.Buffers.Binary;
using PiloSync.Cli;
using PiloSync.Protocol;
using Xunit;

namespace PiloSync.Core.Tests;

public sealed partial class HotSyncSessionTests
{
    [Fact]
    public async Task ConcurrentSessionsKeepEachAccountsEncoding()
    {
        byte[] japaneseUser = [0x82, 0xbd, 0x82, 0xc1, 0x82, 0xbf];
        byte[] latinUser = [0x4a, 0x6f, 0x73, 0xe9];
        byte[] japaneseDb = [0x83, 0x81, 0x83, 0x82, 0x92, 0xa0];
        byte[] latinDb = [0x41, 0x67, 0x65, 0x6e, 0x64, 0x61, 0x20, 0x43, 0x61, 0x66, 0xe9];
        var store = new AccountStore(root);
        store.Data.Users.Add(new() { Id = 300, Name = "たっち", Folder = "A" });
        store.Data.Users.Add(new() { Id = 301, Name = "José", Folder = "B" });
        store.Save();
        AccountEncoding.Write(store, store.Data.Users[0], PalmText.Encoding);
        Directory.CreateDirectory(Path.Combine(root, "B"));
        File.WriteAllText(Path.Combine(root, "B", "PiloSync-Encoding.txt"), "palmlatin");
        var registry = new FakePalmRegistry { DataPath = root, PcId = 123 };
        using var barrier = new Barrier(2);
        var a = new ConcurrentDevice(300, japaneseUser, japaneseDb, barrier);
        var b = new ConcurrentDevice(301, latinUser, latinDb, barrier);
        Task<bool> Run(ConcurrentDevice device) => Task.Factory.StartNew(() =>
            HotSyncSession.Run(new(device), registry, _ => { }, () => { }, schedulePath: Path.Combine(root, "schedule.json")),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        var first = Run(a); var second = Run(b);
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(30));
        Assert.True(await first); Assert.True(await second);
        Check(a, "A", "メモ帳", japaneseUser, japaneseDb, "CP932");
        Check(b, "B", "Agenda Café", latinUser, latinDb, "PalmLatin");
    }

    private void Check(ConcurrentDevice device, string folder, string db, byte[] userBytes, byte[] dbBytes, string encoding)
    {
        string account = Path.Combine(root, folder);
        byte[] pdb = File.ReadAllBytes(Path.Combine(account, "Backup", db + ".pdb"));
        Assert.Equal(dbBytes, pdb[..dbBytes.Length]);
        Assert.Equal(0, pdb[dbBytes.Length]);
        byte[] write = Assert.Single(device.Requests, r => r[0] == 0x11);
        Assert.Equal(userBytes, write[26..(26 + userBytes.Length)]);
        Assert.Equal(0, write[26 + userBytes.Length]);
        Assert.Contains(File.ReadAllLines(Path.Combine(account, "HotSync.log")),
            line => line.Contains("文字コード：") && line.Contains("使用=" + encoding));
    }

    private sealed class ConcurrentDevice(uint id, byte[] userName, byte[] dbName, Barrier barrier) : IPacketTransport
    {
        private byte[] request = [];
        private int lists;
        public List<byte[]> Requests { get; } = [];
        public void Send(ReadOnlySpan<byte> data) { request = data.ToArray(); Requests.Add(request); }
        public byte[] Receive()
        {
            byte cmd = request[0];
            switch (cmd)
            {
                case 0x12: return DlpFixtures.Reply(cmd, [5, 0x20, 0, 0, 0, 0, 0, 0, 0, 0]);
                case 0x38: return DlpFixtures.Reply(cmd, error: 5);
                case 0x10:
                    var user = new byte[31 + userName.Length];
                    BinaryPrimitives.WriteUInt32BigEndian(user, id);
                    user[28] = (byte)(userName.Length + 1); userName.CopyTo(user, 30);
                    return DlpFixtures.Reply(cmd, user);
                case 0x16:
                    if (++lists == 1 && !barrier.SignalAndWait(TimeSpan.FromSeconds(10))) throw new TimeoutException("Concurrent sessions did not meet");
                    if ((request[4] & 0x40) != 0) return DlpFixtures.Reply(cmd, error: 5);
                    var page = new byte[49 + dbName.Length]; page[3] = 1; page[4] = (byte)(45 + dbName.Length);
                    "DATATEST"u8.CopyTo(page.AsSpan(8)); dbName.CopyTo(page, 48);
                    return DlpFixtures.Reply(cmd, page);
                case 0x17: return DlpFixtures.Reply(cmd, [1]);
                case 0x2b: return DlpFixtures.Reply(cmd, [0, 0]);
                case 0x1b: case 0x1d: case 0x34: return DlpFixtures.Reply(cmd, error: 5);
                case 0x15: return DlpFixtures.Reply(cmd, new byte[30]);
                case 0x13: return DlpFixtures.Reply(cmd, DlpClient.EncodeDate(DateTime.Now));
                default: return DlpFixtures.Reply(cmd);
            }
        }
    }
}
