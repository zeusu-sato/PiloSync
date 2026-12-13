namespace PiloSync.Cli;

public static class SyncNotice
{
    public static string Body(string user, bool restore, SyncOutcome outcome, string reason) => outcome switch
    {
        SyncOutcome.UnregisteredDevice => Strings.Notify.Unregistered,
        SyncOutcome.Success => string.Format(restore ? Strings.Notify.RestoreSuccess : Strings.Notify.Success, user),
        SyncOutcome.Warning => string.Format(restore ? Strings.Notify.RestoreWarning : Strings.Notify.Warning, user, reason),
        _ => string.Format(restore ? Strings.Notify.RestoreFailed : Strings.Notify.Failed, user, reason),
    };
}
