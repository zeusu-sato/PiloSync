using PiloSync.Protocol;
using Xunit;
using static PiloSync.Core.Tests.DlpFixtures;

namespace PiloSync.Core.Tests;

[Collection("Accounts")]
public class DeviceEncodingTests
{
    [Theory]
    [InlineData(5u, "確認不要")]
    [InlineData(8u, "確認不要")]
    [InlineData(4u, "確認不要")]
    [InlineData(null, "未確認")]
    [InlineData(99u, "未確認")]
    public void JapaneseAndUnknownFeatures(uint? feature, string hint)
    {
        var dlp = new DlpClient(new Fake(_ => throw new Exception("Unexpected request")));
        var result = DeviceEncoding.Detect(dlp, feature, []);
        Assert.Equal(hint, result.Hint);
        Assert.Same(PalmText.Encoding, result.Detected);
    }

    [Theory]
    [InlineData("4A2D4F5320466F6E74", "J-OS Font")]
    [InlineData("82A082A2", null)]
    public void DatabaseHintsSelectJapanese(string hex, string? expected)
    {
        byte[] name = Convert.FromHexString(hex);
        var page = new byte[49 + name.Length]; page[3] = 1; page[4] = (byte)(45 + name.Length);
        name.CopyTo(page, 48);
        var dlp = new DlpClient(new Fake(_ => Reply(0x16, page)));
        var result = DeviceEncoding.Detect(dlp, 3, []);
        Assert.Same(PalmText.Encoding, result.Detected);
        Assert.Contains(expected ?? PalmText.Decode(name, PalmText.PalmLatin), result.Hint);
        Assert.Same(PalmText.Encoding, dlp.TextEncoding);
    }

    [Fact]
    public void DatabaseErrorRestoresEncoding()
    {
        var dlp = new DlpClient(new Fake(_ => Reply(0x16, error: 3))) { TextEncoding = PalmText.Encoding };
        var result = DeviceEncoding.Detect(dlp, 3, []);
        Assert.Equal("未確認", result.Hint);
        Assert.Same(PalmText.Encoding, dlp.TextEncoding);
    }

    [Fact]
    public void InvalidAccountFolderDoesNotBreakNameMatching()
    {
        string root = Path.Combine(Path.GetTempPath(), "PiloSync-encoding-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var store = new AccountStore(root);
            store.Data.Users.Add(new() { Id = 300, Name = "Bad", Folder = ".." });
            store.Data.Users.Add(new() { Id = 301, Name = "User", Folder = "User" });
            store.Save();
            var loaded = new AccountStore(root);
            var result = loaded.Resolve("User"u8.ToArray(), 0, PalmText.PalmLatin);
            Assert.Equal(AccountResolutionKind.NameMatch, result.Kind);
            Assert.Equal(301u, result.Account!.Id);
        }
        finally { Directory.Delete(root, true); }
    }
}
