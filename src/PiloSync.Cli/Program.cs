using System.Text;
using PiloSync.Protocol;
using PiloSync.Serial;
using PiloSync.Usb;
using System.Diagnostics;

return Entry(args);

static int Entry(string[] args)
{
#if WINDOWS
    if (args.Length == 1 && args[0] == "--version") { Console.WriteLine($"PiloSync {PiloSync.Cli.TrayHost.Version}"); return 0; }
    if (PiloSync.Cli.CommandLine.Classify(args) == PiloSync.Cli.CommandKind.Tray)
    {
        try
        {
            if (args.Length == 0) args = ["tray"];
            var (baud, usbRead) = PiloSync.Cli.CommandLine.ParseTray(args);
            if (PiloSync.Cli.WindowlessProcess.GetConsoleWindow() != IntPtr.Zero) { PiloSync.Cli.WindowlessProcess.Start(Environment.ProcessPath ?? throw new InvalidOperationException("exe の場所が不明です"), args); return 0; }
            return PiloSync.Cli.TrayHost.Run((log, token) => ListenAll(log, token, baud, usbRead), PiloSync.Cli.CommandLine.ParseTrayInstall(args));
        }
        catch (Exception ex) { PiloSync.Cli.TrayHost.Crash(ex); Console.Error.WriteLine($"PiloSync: {ex.Message}"); return 1; }
    }
#else
    if (args.Length == 1 && args[0] == "--version") { Console.WriteLine($"PiloSync {typeof(PiloSync.Cli.CommandLine).Assembly.GetName().Version}"); return 0; }
    if (args.Length > 0 && args[0] is "tray" or "install-usb-driver" or "install-startup" or "uninstall-startup" or "migrate" or "serial-diag") { Console.Error.WriteLine("このコマンドは Windows 専用です"); return 1; }
    if (args.Length == 0) args = ["--help"];
#endif
    Console.OutputEncoding = Encoding.UTF8;
    var kind = PiloSync.Cli.CommandLine.Classify(args);
    if (kind is PiloSync.Cli.CommandKind.Help or PiloSync.Cli.CommandKind.Unknown) { PiloSync.Cli.CommandLine.Usage(Console.Out); return kind == PiloSync.Cli.CommandKind.Help ? 0 : 1; }
    return Run(args);
}

#if WINDOWS
static async Task ListenAll(Action<string> log, CancellationToken token, int baud, int usbRead)
{
    try { PiloSync.Cli.InitialSetup.Ensure(new PiloSync.Cli.PalmRegistry(), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), log); }
    catch (Exception ex) { log($"警告：初期設定に失敗しました：{ex.Message}"); }
    void Session(PalmConnection connection, string name)
    {
        PiloSync.Cli.TrayHost.TryClaimRestore(out var restore);
        PiloSync.Cli.TrayHost.Notify(PiloSync.Cli.Strings.Notify.StartTitle, name);
        log($"[{name}] 接続 ({connection.Protocol}{(connection.BaudRate > 0 ? $", {connection.BaudRate}bps" : "")})");
        string user = PiloSync.Cli.Strings.Notify.Unknown;
        var session = PiloSync.Cli.TrayHost.BeginSession(name);
        try
        {
            PiloSync.Cli.HotSyncSession.Run(connection.Dlp, new PiloSync.Cli.PalmRegistry(), log, connection.TryAbort,
                userKnown: name => { user = name.Length == 0 ? PiloSync.Cli.Strings.Notify.Unnamed : name; session.Rename(user); },
                completed: (ok, reason, outcome) => { if (ok && restore is null && outcome == PiloSync.Cli.SyncOutcome.Success) PiloSync.Cli.TrayHost.RecordBackup(); PiloSync.Cli.TrayHost.Notify(PiloSync.Cli.Strings.Notify.EndTitle, PiloSync.Cli.SyncNotice.Body(user, restore is not null, outcome, reason)); }, progress: session.Report, restore: restore, connection: name);
        }
        finally { session.Dispose(); }
    }
    await Task.WhenAll(PiloSync.Cli.ListenerSupervisor.Run(t => Task.Run(() => new SerialListener(log, Session, baud).Run(null, t)), log, token), PiloSync.Cli.ListenerSupervisor.Run(t => PiloSync.Cli.UsbListener.Run(Session, log, baud, t, null, () => { }, usbRead), log, token));
}

#endif
static int Restore(string[] args)
{
    var options = PiloSync.Cli.CommandLine.ParseRestore(args);
    var registry = new PiloSync.Cli.PalmRegistry();
    string dataPath = PiloSync.Cli.InitialSetup.Ensure(registry, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Console.WriteLine);
    if (!File.Exists(Path.Combine(dataPath, "users.dat"))) throw new ArgumentException($"users.dat not found: {dataPath}");
    var store = new PiloSync.Core.AccountStore(dataPath);
    if (!store.Data.Users.Any(a => a.Name == options.AccountName)) throw new ArgumentException("失敗：指定したアカウントがありません");
    using var file = options.LogPath is null ? null : new StreamWriter(options.LogPath, true, new UTF8Encoding(false));
    object gate = new();
    void Log(string line) { lock (gate) { Console.WriteLine(line); file?.WriteLine(line); file?.Flush(); } }
    using var stop = new CancellationTokenSource(); int claimed = 0, exitCode = 1;
    ConsoleCancelEventHandler cancel = (_, e) => { e.Cancel = true; stop.Cancel(); }; Console.CancelKeyPress += cancel;
    try
    {
        void Session(PalmConnection connection, string name)
        {
            if (Interlocked.CompareExchange(ref claimed, 1, 0) != 0)
            {
                Log($"[{name}] 復元は別の端末で実行中のため、この端末は何もしません");
                try { connection.Dlp.EndOfSync(); } catch { connection.TryAbort(); } return;
            }
            try
            {
                Log($"[{name}] 接続 ({connection.Protocol})");
                PiloSync.Cli.HotSyncSession.Run(connection.Dlp, registry, Log, connection.TryAbort,
                    completed: (ok, _, _) => exitCode = ok ? 0 : 1, restore: new(options.AccountName, options.DryRun), connection: name);
            }
            finally { stop.Cancel(); }
        }
        Log($"次に HotSync した端末に {options.AccountName} のバックアップを書き戻します。端末の中身は上書きされます" + (options.DryRun ? "（--dry-run：確認だけ）" : ""));
        var waits = new List<Task>();
        if (!options.UsbOnly) waits.Add(Task.Run(() => new SerialListener(Log, Session, options.Baud, options.Trace ? Log : null).Run(options.Ports, stop.Token)));
        if (!options.SerialOnly) waits.Add(PiloSync.Cli.UsbListener.Run(Session, Log, options.Baud, stop.Token, options.Trace ? Log : null, () => { }, options.UsbRead));
        try { Task.WhenAll(waits).GetAwaiter().GetResult(); } catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        return exitCode;
    }
    finally { stop.Cancel(); Console.CancelKeyPress -= cancel; }
}

static int Run(string[] args)
{
    try
    {
#if WINDOWS
        if (args.FirstOrDefault() == "install-usb-driver") return PiloSync.Cli.UsbDriverCommand.Run(args);
#endif
        if (args.FirstOrDefault() == "tidy-backup") return PiloSync.Cli.TidyBackupCommand.Run(args, new PiloSync.Cli.PalmRegistry(), Console.Out);
        if (args.FirstOrDefault() == "schedule") return PiloSync.Cli.ScheduleCommand.Run(args, PiloSync.Core.HotSyncSchedule.DefaultPath, Console.Out, () => PiloSync.Cli.ScheduleCommand.Accounts(new PiloSync.Cli.PalmRegistry(), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Console.WriteLine));
#if WINDOWS
        if (!PiloSync.Cli.TrayHost.IsRunning())
        {
            var handover = PiloSync.Cli.RenameHandover.Run(new PiloSync.Cli.HandoverEnvironment());
            foreach (string line in handover.Actions.Concat(handover.Warnings)) Console.WriteLine(line);
            if (handover.OldRunning && args.FirstOrDefault() is "listen" or "restore" or "diag") return 1;
        }
        if (args.Length > 0 && args[0] is "install-startup" or "uninstall-startup") return PiloSync.Cli.StartupCommand.Run(args[0] == "install-startup", args[1..], new PiloSync.Cli.StartupEnvironment(), Console.Out);
        if ((args.FirstOrDefault() is "listen" or "restore" or "diag") && PiloSync.Cli.TrayHost.IsRunning()) { Console.WriteLine("常駐の PiloSync が動いています。トレイから一時停止するか終了してください"); return 1; }
#endif
        if (args.FirstOrDefault() == "diag") return PiloSync.Cli.DiagCommand.Run(args);
        if (args.FirstOrDefault() == "restore") return Restore(args);
#if WINDOWS
        if (args.Length > 0 && args[0] == "serial-diag") return SerialDiagnostics.Run(args[1..]);
        if (args.Length > 0 && args[0] == "migrate") return PiloSync.Cli.MigrateCommand.Run(args[1..], new PiloSync.Cli.PalmRegistry(), Console.Out);
        foreach (var process in Process.GetProcessesByName("HotSync"))
        { using (process) Console.WriteLine("純正 HotSync Manager が起動中です。ポートを取り合うので終了してください"); }
#endif
        if (args.Length == 1 && args[0] == "list") return PiloSync.Cli.ListCommand.Run();
        if (args.Length == 0 || args[0] != "listen") { PiloSync.Cli.CommandLine.Usage(Console.Out); return 1; }
        string[]? ports = null;
        int baud = 115200, usbRead = 4096; bool once = false, serialOnly = false, usbOnly = false, trace = false; string? logPath = null, assign = null;
        for (int i = 1; i < args.Length; i++)
        {
            string Value() { if (i + 1 >= args.Length) throw new ArgumentException($"{args[i]} の値がありません"); return args[++i]; }
            switch (args[i])
            {
                case "--serial-only": serialOnly = true; break;
                case "--usb-only": usbOnly = true; break;
                case "--ports":
                    ports = Value().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                    if (ports.Length == 0 || ports.Any(p => !PiloSync.Cli.CommandLine.ValidPort(p))) throw new ArgumentException(OperatingSystem.IsWindows() ? "COM ポート名を指定してください" : "Specify a /dev/cu.* port."); break;
                case "--usb-read": usbRead = UsbByteChannel.NormalizeReadLimit(int.Parse(Value())); break;
                case "--baud": baud = int.Parse(Value()); break;
                case "--trace": trace = true; break;
                case "--once": once = true; break;
                case "--assign": assign = Value(); break;
                case "--log": logPath = Value(); break;
                default: throw new ArgumentException($"不明な引数: {args[i]}");
            }
        }
        if (serialOnly && usbOnly) throw new ArgumentException("--serial-only と --usb-only は同時に指定できません");
        if (!new[] { 9600, 19200, 38400, 57600, 115200 }.Contains(baud)) throw new ArgumentException("baud は 9600,19200,38400,57600,115200 のいずれかです");
        using var file = logPath == null ? null : new StreamWriter(logPath, true, new UTF8Encoding(false));
        object gate = new();
        void Log(string line) { lock (gate) { Console.WriteLine(line); file?.WriteLine(line); file?.Flush(); } }
        void Trace(string line) { lock (gate) { Console.WriteLine(line); file?.WriteLine(line); } }
        void Flush() { lock (gate) file?.Flush(); }
        using var stop = new CancellationTokenSource();
        ConsoleCancelEventHandler cancel = (_, e) => { e.Cancel = true; stop.Cancel(); }; Console.CancelKeyPress += cancel;
        try
        {
            void Session(PalmConnection connection, string name)
            {
                Log($"[{name}] 接続 ({connection.Protocol}{(connection.BaudRate > 0 ? $", {connection.BaudRate}bps" : "")})");
                try
                {
                    if (PiloSync.Cli.HotSyncSession.Run(connection.Dlp, new PiloSync.Cli.PalmRegistry(), Log, connection.TryAbort, assign, connection: name) && once) stop.Cancel();
                }
                catch { connection.TryAbort(); throw; }
                finally { Flush(); }
            }
            var listener = new SerialListener(Log, Session, baud, trace ? Trace : null);
            try { PiloSync.Cli.InitialSetup.Ensure(new PiloSync.Cli.PalmRegistry(), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Log); }
            catch (Exception ex) { Log($"警告：初期設定に失敗しました：{ex.Message}"); }
            Log($"待ち受け開始: USB={(!serialOnly ? "有効" : "無効")} / シリアル={(usbOnly ? "無効" : ports == null ? "全ポート" : string.Join(",", ports))} / 最大 {baud}bps / Ctrl+C で終了");
            var waits = new List<Task>();
            if (!usbOnly) waits.Add(Task.Run(() => listener.Run(ports, stop.Token)));
            if (!serialOnly) waits.Add(PiloSync.Cli.UsbListener.Run(Session, Log, baud, stop.Token, trace ? Trace : null, Flush, usbRead));
            try { Task.WhenAll(waits).GetAwaiter().GetResult(); }
            finally { stop.Cancel(); }
            return 0;
        }
        finally { Console.CancelKeyPress -= cancel; Flush(); }
    }
    catch (Exception ex) { Console.Error.WriteLine($"PiloSync: {ex.Message}"); return 1; }
}
