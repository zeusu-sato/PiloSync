using System.Globalization;
using PiloSync.Cli;
using Xunit;

namespace PiloSync.Core.Tests;

public sealed partial class HotSyncSessionTests
{
    private string EnglishNotice(FakePalmRegistry registry, RestoreRequest? restore, string user)
    {
        var previous = CultureInfo.CurrentUICulture; string? body = null;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            Assert.False(HotSyncSession.Run(new(new Device()), registry, _ => { }, () => { }, restore: restore, schedulePath: Path.Combine(root, "schedule.json"),
                completed: (_, reason, outcome) => body = SyncNotice.Body(user, restore is not null, outcome, reason)));
        }
        finally { CultureInfo.CurrentUICulture = previous; }
        return body!;
    }
    [Fact]
    public void FailureReasonIsEnglishWhenUsersDatIsMissing() =>
        Assert.Equal($"User: Failed. users.dat not found: {root}", EnglishNotice(new FakePalmRegistry { DataPath = root }, null, "User"));
    [Fact]
    public void FailureReasonIsEnglishWhenRestoreAccountIsMissing() =>
        Assert.Equal("User: Restore failed. The specified account doesn't exist.", EnglishNotice(Registry(), new("Nobody"), "User"));
}
