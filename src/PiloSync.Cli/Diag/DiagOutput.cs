namespace PiloSync.Cli;

public sealed class DiagOutput
{
    private readonly TextWriter file, screen;
    private readonly string home;
    private readonly object gate = new();
    private string user = "";
    private int traces, omitted;
    public DiagOutput(TextWriter file, TextWriter screen, string home) { this.file = file; this.screen = screen; this.home = home; }
    public static string Redact(string line, string home, string user)
    {
        if (!string.IsNullOrEmpty(home)) line = line.Replace(home.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), "~", OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        if (!string.IsNullOrEmpty(user)) line = line.Replace(user, "<user>", StringComparison.Ordinal);
        return line;
    }
    public static string DefaultPath(string desktop, string current, DateTime now) => Path.Combine(!string.IsNullOrWhiteSpace(desktop) && Directory.Exists(desktop) ? desktop : current, $"PiloSync-diag-{now:yyyyMMdd-HHmmss}.txt");
    public static string Result(bool success, string stage, string reason) => success ? "結果：成功" : $"結果：失敗（段階：{stage}）{reason}";
    public void SetUser(string value) { lock (gate) user = value; }
    public void Write(string line)
    {
        lock (gate) { string safe = Redact(line, home, user); file.WriteLine(safe); file.Flush(); screen.WriteLine(safe); screen.Flush(); }
    }
    public void Trace(string line) { lock (gate) { if (traces++ < 400) Write(line); else omitted++; } }
    public void FinishTrace() { lock (gate) Write($"トレース省略 {omitted} 行"); }
}
