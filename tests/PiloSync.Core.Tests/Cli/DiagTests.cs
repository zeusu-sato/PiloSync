using PiloSync.Cli;
using Xunit;

namespace PiloSync.Core.Tests;

public class DiagTests
{
    [Fact]
    public void TimeoutStopsOnlyBeforeADeviceClaimsTheSession()
    {
        int claimed = 0;
        using var stop = new CancellationTokenSource();
        Assert.True(DiagCommand.TryClaim(ref claimed));
        DiagCommand.Timeout(ref claimed, stop);
        Assert.False(stop.IsCancellationRequested);
        Assert.False(DiagCommand.TryClaim(ref claimed));

        claimed = 0;
        DiagCommand.Timeout(ref claimed, stop);
        Assert.True(stop.IsCancellationRequested);
        Assert.False(DiagCommand.TryClaim(ref claimed));
    }
    [Fact]
    public void RedactsHomeAndUserWithoutChangingEmptyValues()
    {
        Assert.Equal("~/data/<user>", DiagOutput.Redact("/home/example/data/Alice", "/home/example", "Alice"));
        Assert.Equal("unchanged", DiagOutput.Redact("unchanged", "", ""));
    }
    [Fact]
    public void TraceIsLimitedAndOtherLinesAreRetained()
    {
        using var file = new StringWriter(); using var screen = new StringWriter();
        var output = new DiagOutput(file, screen, "");
        for (int i = 0; i < 405; i++) output.Trace($"trace {i}");
        output.Write("diagnostic"); output.FinishTrace();
        Assert.Equal(402, file.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.Contains("トレース省略 5 行", file.ToString());
        Assert.DoesNotContain("trace 400", file.ToString());
        Assert.Equal(file.ToString(), screen.ToString());
    }
    [Fact]
    public void FormatsResultAndDefaultFilename()
    {
        Assert.Equal("結果：成功", DiagOutput.Result(true, "", ""));
        Assert.Equal("結果：失敗（段階：時間切れ）理由", DiagOutput.Result(false, "時間切れ", "理由"));
        Assert.Equal(Path.Combine(Path.GetTempPath(), "PiloSync-diag-20261101-020304.txt"), DiagOutput.DefaultPath("", Path.GetTempPath(), new DateTime(2026, 11, 1, 2, 3, 4)));
        Assert.Equal(CommandKind.Command, CommandLine.Classify(["diag"]));
    }
}
