using PiloSync.Protocol;
using Xunit;
using static PiloSync.Core.Tests.DlpFixtures;

namespace PiloSync.Core.Tests;

public class TextEncodingTests
{
    [Fact]
    public void FeatureUsesVersionAndWireFormat()
    {
        var fake = new Fake(req => req[0] == 0x12 ? VersionReply() : Reply(0x38, [0, 0, 0, 3]));
        var dlp = new DlpClient(fake); dlp.ReadSysInfo();
        Assert.Equal(3u, dlp.ReadFeature("psys", 11));
        Assert.Equal(Convert.FromHexString("3801200670737973000B"), fake.Requests[1]);
        var missing = new Fake(req => req[0] == 0x12 ? VersionReply() : Reply(0x38, error: 5));
        var dlpMissing = new DlpClient(missing); dlpMissing.ReadSysInfo(); Assert.Null(dlpMissing.ReadFeature("psys", 11));
        var old = new Fake(req => req[0] == 0x12 ? Reply(0x12, new byte[10]) : throw new Exception());
        var dlpOld = new DlpClient(old); dlpOld.ReadSysInfo(); Assert.Null(dlpOld.ReadFeature("psys", 11)); Assert.Single(old.Requests);
    }
    [Fact]
    public void LatinNamesAndUserWriteUseClientEncoding()
    {
        byte[] page = new byte[60]; page[3] = 1; page[4] = 56; "Agenda Caf"u8.CopyTo(page.AsSpan(48)); page[58] = 0xe9;
        byte[] user = new byte[35]; user[28] = 5; new byte[] { 0x4a, 0x6f, 0x73, 0xe9 }.CopyTo(user, 30);
        var fake = new Fake(req => req[0] switch { 0x16 => Reply(0x16, page), 0x10 => Reply(0x10, user), _ => Reply(req[0]) });
        var dlp = new DlpClient(fake) { TextEncoding = PalmText.PalmLatin };
        Assert.Equal("Agenda Café", Assert.Single(dlp.ReadDBList()).Name);
        var info = dlp.ReadUserInfo(); Assert.Equal("José", info.Name); dlp.WriteUserInfo(info);
        Assert.True(fake.Requests[2].AsSpan().IndexOf(Convert.FromHexString("4A6F73E900")) >= 0);
    }
    [Fact]
    public void FileRoundTripAndTidyKeepLatinName()
    {
        using var folder = new Folder(); var db = new PalmDbFile { Name = "Agenda Café", Type = "DATA", Creator = "TEST" };
        string name = BackupFileName.For(db.Name, false, db.Type, db.Creator); Assert.Equal("Agenda Café.pdb", name);
        string path = Path.Combine(folder.Path, name); using (var output = File.Create(path)) db.Write(output, PalmText.PalmLatin);
        Assert.Equal(db.Name, BackupTidy.Read(path, PalmText.PalmLatin).File.Name);
        Assert.Equal(0, BackupTidy.Run(folder.Path, Path.Combine(folder.Path, "archive"), _ => { }, deviceNames: new HashSet<string> { db.Name }, encoding: PalmText.PalmLatin));
        Assert.True(File.Exists(path));
    }
    [Fact]
    public void ConcurrentClientsKeepTheirEncodings()
    {
        byte[] user = new byte[35]; user[28] = 5; new byte[] { 0x4a, 0x6f, 0x73, 0xe9 }.CopyTo(user, 30);
        var latin = new DlpClient(new Fake(_ => Reply(0x10, user))) { TextEncoding = PalmText.PalmLatin };
        var japanese = new DlpClient(new Fake(_ => Reply(0x10, user)));
        string expected = PalmText.Decode(user.AsSpan(30), PalmText.Encoding);
        Parallel.Invoke(() => { for (int i = 0; i < 1000; i++) Assert.Equal("José", latin.ReadUserInfo().Name); },
            () => { for (int i = 0; i < 1000; i++) Assert.Equal(expected, japanese.ReadUserInfo().Name); });
        Assert.Same(PalmText.PalmLatin, PalmText.FromName("palmlatin")); Assert.Equal("cp932", PalmText.NameOf(PalmText.Encoding)); Assert.Null(PalmText.FromName("unknown"));
    }
}
