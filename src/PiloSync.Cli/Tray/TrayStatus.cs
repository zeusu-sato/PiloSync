using PiloSync.Protocol;

namespace PiloSync.Cli;

public sealed class TrayStatus
{
    public const int TextLimit = 127;
    private readonly object gate = new();
    private readonly List<Session> sessions = [];
    public Session Begin(string name) { lock (gate) { var session = new Session(this, name); sessions.Add(session); return session; } }
    public (string Text, int Count) Snapshot(bool paused = false, string? restoreAccount = null, bool prefix = true, UsbDriverStatus usbDriver = UsbDriverStatus.None)
    {
        lock (gate)
        {
            string text;
            if (paused) text = Strings.Status.Paused;
            else if (sessions.Count == 0) text = Strings.Status.Idle;
            else if (sessions.Count == 1) text = Describe(sessions[0], false);
            else text = string.Format(Strings.Status.Multiple, sessions.Count, string.Join(" / ", sessions.Select(s => Describe(s, true))));
            if (restoreAccount is not null) text = string.Format(Strings.Status.WithRestore, text, restoreAccount);
            if (usbDriver != UsbDriverStatus.None) text += " / " + (usbDriver == UsbDriverStatus.Installing ? Strings.Status.UsbInstalling : usbDriver == UsbDriverStatus.MemoryIntegrity ? Strings.Status.MemoryIntegrity : Strings.Status.UsbMissing);
            if (prefix) text = string.Format(Strings.Status.Line, text);
            if (text.Length > TextLimit)
            {
                int end = TextLimit - 1;
                if (char.IsHighSurrogate(text[end - 1]) && char.IsLowSurrogate(text[end])) end--;
                text = text[..end] + "…";
            }
            return (text, sessions.Count);
        }
    }
    private static string Describe(Session session, bool multiple)
    {
        if (session.Progress is not { } p) return string.Format(multiple ? Strings.Status.Starting : Strings.Status.Syncing, session.Name);
        string phase = p.Phase == SyncPhase.Restore ? (multiple ? Strings.Status.RestoreMultiple : Strings.Status.RestoreSingle) : p.Phase == SyncPhase.Install ? (multiple ? Strings.Status.InstallMultiple : Strings.Status.InstallSingle) : (multiple ? Strings.Status.BackupMultiple : Strings.Status.BackupSingle);
        string count = p.Total == 0 ? string.Format(Strings.Status.CountOrdinal, p.Index) : $"{p.Index}/{p.Total}";
        return $"{session.Name} {phase} {count}" + (multiple ? "" : $" {p.Name}");
    }
    public sealed class Session(TrayStatus owner, string name) : IDisposable
    {
        internal string Name = name;
        internal SyncProgress? Progress;
        public void Rename(string name) { lock (owner.gate) Name = name; }
        public void Report(SyncProgress progress) { lock (owner.gate) Progress = progress; }
        public void Dispose() { lock (owner.gate) owner.sessions.Remove(this); }
    }
}
