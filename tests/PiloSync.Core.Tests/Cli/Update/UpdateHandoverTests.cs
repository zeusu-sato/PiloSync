using PiloSync.Cli.Update;
using Xunit;

namespace PiloSync.Core.Tests.Cli;

public class UpdateHandoverTests
{
    private sealed class Platform : IUpdateHandoverPlatform
    {
        public bool ThrowRestore, Restored, Stopped;
        public ReadyResult Result = new(ReadyStatus.Timeout);
        public TimeSpan Timeout;
        public int Starts;
        public string? Updated, Failed;
        public void ResetReady() { }
        public void SetUpdatedFrom(string tag) => Updated = tag;
        public void ClearUpdatedFrom() => Updated = null;
        public void SetFailedTag(string tag) => Failed = tag;
        public object StartTray(string folder) { Starts++; return new object(); }
        public ReadyResult WaitReady(object process, TimeSpan timeout) { Timeout = timeout; return Result; }
        public void Stop(object process) => Stopped = true;
        public void Restore(string folder) { Restored = true; if (ThrowRestore) throw new IOException(); }
    }
    [Fact]
    public void ReadyKeepsUpdatedMarker()
    {
        var p = new Platform { Result = new(ReadyStatus.Ready) };
        Assert.True(new UpdateHandover(p).Run("folder", new("new", "", "staged"), "old", _ => { }));
        Assert.Equal("old", p.Updated);
        Assert.Equal(1, p.Starts);
        Assert.Equal(TimeSpan.FromSeconds(180), p.Timeout);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailureRestartsPreviousEvenWhenRestoreFails(bool throwRestore)
    {
        var p = new Platform { ThrowRestore = throwRestore };
        Assert.False(new UpdateHandover(p).Run("folder", new("new", "", "staged"), "old", _ => { }));
        Assert.True(p.Restored); Assert.True(p.Stopped); Assert.Equal(2, p.Starts);
        Assert.Equal("new", p.Failed); Assert.Null(p.Updated);
    }
    [Theory]
    [InlineData(ReadyStatus.Timeout, 0, "更新の入れ替え: 新しい版が 180 秒以内に準備完了を知らせませんでした")]
    [InlineData(ReadyStatus.Exited, 1, "更新の入れ替え: 新しい版が終了しました 終了コード 1")]
    public void FailureLogsReason(ReadyStatus status, int exitCode, string expected)
    {
        var platform = new Platform { Result = new(status, exitCode) };
        var messages = new List<string>();
        Assert.False(new UpdateHandover(platform).Run("folder", new("new", "", "staged"), "old", messages.Add));
        Assert.Contains(expected, messages);
        Assert.Equal(TimeSpan.FromSeconds(180), platform.Timeout);
    }
}
