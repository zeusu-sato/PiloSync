using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using PiloSync.Protocol;
using PiloSync.Cli.Update;
using Microsoft.Win32;

namespace PiloSync.Cli;

public static partial class TrayHost
{
    public static string Version => UpdateFetcher.CurrentTag ?? Strings.Tray.DevBuild;
    private const string MutexName = @"Local\PiloSync.Tray";
    private static NotifyIcon? icon;
    private static Control? dispatcher;
    private static readonly TrayStatus Status = new();
    private static readonly NextSyncRequest<RestoreRequest> NextSync = new();
    public static bool TryClaimRestore(out RestoreRequest? request) { bool claimed = NextSync.TryClaim(out request); if (claimed) Update(); return claimed; }
    private static Action? refresh;
    private static int pending;
    public static Session BeginSession(string name) { var session = new Session(Status.Begin(name)); Update(); return session; }
    public sealed class Session(TrayStatus.Session session) : IDisposable
    {
        public void Rename(string name) { session.Rename(name); Update(); }
        public void Report(SyncProgress progress) { session.Report(progress); Update(); }
        public void Dispose() { session.Dispose(); Update(); }
    }
    private static void Update()
    {
        if (Interlocked.Exchange(ref pending, 1) != 0) return;
        try
        {
            var control = dispatcher;
            if (control is null) { Interlocked.Exchange(ref pending, 0); return; }
            control.BeginInvoke((Action)(() => { Interlocked.Exchange(ref pending, 0); refresh?.Invoke(); }));
        }
        catch (InvalidOperationException) { Interlocked.Exchange(ref pending, 0); }
    }
    private static readonly object LogGate = new();
    public static string LogDirectory => Path.Combine(PiloSync.Core.AppFolder.Current, "Logs");
    private static string TodayLog => Path.Combine(LogDirectory, $"PiloSync-{DateTime.Now:yyyyMMdd}.log");
    [DllImport("kernel32.dll")] private static extern bool FreeConsole();
    [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
    public static bool IsRunning() { if (!Mutex.TryOpenExisting(MutexName, out var mutex)) return false; mutex.Dispose(); return true; }
    private static bool AcquireMutex(Mutex mutex, bool created, bool updating)
    {
        if (created) return true;
        if (!updating) return false;
        try { return mutex.WaitOne(TimeSpan.FromSeconds(30)); }
        catch (AbandonedMutexException) { return true; }
    }
    public static void Notify(string title, string message)
    {
        ShowNotification(title, message, false);
    }
    private static void Log(string text) { try { lock (LogGate) { Directory.CreateDirectory(LogDirectory); File.AppendAllText(TodayLog, text + Environment.NewLine, new UTF8Encoding(false)); } } catch (Exception ex) { Crash(ex); } }
    public static void Crash(Exception ex)
    {
        try { lock (LogGate) { Directory.CreateDirectory(LogDirectory); File.AppendAllText(Path.Combine(LogDirectory, $"crash-{DateTime.Now:yyyyMMdd-HHmmss}.log"), ex + Environment.NewLine, new UTF8Encoding(false)); } } catch { }
    }
    public static int Run(Func<Action<string>, CancellationToken, Task> listen, string[]? installFiles = null)
    {
        FreeConsole();
        using var mutex = new Mutex(true, MutexName, out bool created);
        installFiles ??= [];
        if (!created && installFiles.Length == 0)
        {
            try { created = AcquireMutex(mutex, false, UpdateHandover.ReadUpdatedFrom() is not null); }
            catch (Exception ex) { Log(ex.ToString()); }
        }
        if (!created && installFiles.Length > 0)
        {
            try { InstallPipe.Send(installFiles).GetAwaiter().GetResult(); return 0; }
            catch (Exception ex) { Log(ex.ToString()); MessageBox.Show(ex.Message, Strings.Tray.InstallHandoffFailed, MessageBoxButtons.OK, MessageBoxIcon.Error); return 1; }
        }
        if (!created) { Log("常駐版の起動: 失敗 既に起動中です"); try { using var signal = EventWaitHandle.OpenExisting(@"Local\PiloSync.Tray.Activate"); signal.Set(); } catch (WaitHandleCannotBeOpenedException) { } return 1; }
        using var activate = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\PiloSync.Tray.Activate");
        int result = 0;
        using var releaseRequest = new ManualResetEvent(false);
        using var released = new ManualResetEvent(false);
        using var finished = new ManualResetEvent(false);
        var thread = new Thread(() =>
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (_, e) => Crash(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (_, e) => Crash(e.ExceptionObject as Exception ?? new Exception(e.ExceptionObject.ToString()));
            TaskScheduler.UnobservedTaskException += (_, e) => { Crash(e.Exception); e.SetObserved(); };
            using var control = new Control(); dispatcher = control; control.CreateControl();
            using var menu = new ContextMenuStrip();
            int size = SystemInformation.SmallIconSize.Width;
            using var idle = TrayIcons.Create(size, 0, false);
            using var pausedIcon = TrayIcons.Create(size, 0, true);
            var frames = new List<System.Drawing.Icon>();
            using var timer = new System.Windows.Forms.Timer { Interval = 175 };
            using var trayIcon = new NotifyIcon { Icon = idle, Text = Status.Snapshot().Text, ContextMenuStrip = menu, Visible = true }; icon = trayIcon;
            var activation = ThreadPool.RegisterWaitForSingleObject(activate, (_, _) => Notify("PiloSync", Strings.Tray.AlreadyRunning), null, Timeout.Infinite, false);
            bool paused = false; int frame = 0;
            void Refresh()
            {
                var state = Status.Snapshot(paused, NextSync.Current?.AccountName, usbDriver: DriverState.Status); trayIcon.Text = state.Text;
                if (!paused && state.Count > 0)
                {
                    if (!timer.Enabled) { frame = 0; trayIcon.Icon = frames[frame]; timer.Start(); }
                }
                else { timer.Stop(); frame = 0; trayIcon.Icon = paused ? pausedIcon : idle; }
            }
            timer.Tick += (_, _) => { frame = (frame + 1) % TrayIcons.FrameCount; trayIcon.Icon = frames[frame]; };
            refresh = Refresh;
            CancellationTokenSource? stop = null; Task worker = Task.CompletedTask;
            using var pipeStop = new CancellationTokenSource();
            Task pipeWorker = Task.CompletedTask;
            CancellationTokenSource? updateStop = null;
            CancellationTokenSource? manualUpdateStop = null;
            var manualScheduler = new UpdateScheduler(new UpdateFetcher());
            Task updateWorker = Task.CompletedTask;
            string? currentTag = UpdateFetcher.CurrentTag;
            using var settingsKey = Registry.CurrentUser.CreateSubKey(@"Software\PiloSync");
            var settings = new UpdateSettings(settingsKey);
            bool updateEnabled = settings.Enabled;
            async Task<bool> TryInstall(StagedUpdate staged, CancellationToken token)
            {
                var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                try
                {
                    control.BeginInvoke((Action)(async () =>
                    {
                        try
                        {
                            if (token.IsCancellationRequested || !UpdateGate.CanInstall(Status.Snapshot().Count, paused, stop is not null, Application.OpenForms.Count + (GetActiveWindow() != IntPtr.Zero ? 1 : 0), menu.Visible)) { completion.TrySetResult(false); return; }
                            menu.Enabled = false;
                            paused = true; Refresh();
                            await Stop();
                            if (token.IsCancellationRequested || Status.Snapshot().Count != 0 || Application.OpenForms.Count != 0 || GetActiveWindow() != IntPtr.Zero) { Start(); menu.Enabled = true; completion.TrySetResult(false); return; }
                            try
                            {
                                // 待ち受け停止中は HotSync が始まらない。
                                UpdateInstaller.Install(AppContext.BaseDirectory, staged.Folder);
                            }
                            catch (Exception ex) { Log($"更新の入れ替え: 失敗 {ex.Message}"); Start(); menu.Enabled = true; completion.TrySetResult(false); return; }
                            pipeStop.Cancel();
                            try { await pipeWorker; } catch (Exception ex) { Log(ex.ToString()); }
                            trayIcon.Visible = false;
                            releaseRequest.Set();
                            await Task.Run(() => released.WaitOne());
                            try { await Task.Run(() => new UpdateHandover().Run(AppContext.BaseDirectory, staged, currentTag!, Log)); }
                            finally { completion.TrySetResult(true); Application.ExitThread(); }
                        }
                        catch (Exception ex) { Log(ex.ToString()); completion.TrySetException(ex); }
                    }));
                }
                catch (InvalidOperationException) { completion.TrySetResult(false); }
                return await completion.Task.WaitAsync(token);
            }
            void StartUpdates()
            {
                if (currentTag is null || !updateEnabled) return;
                updateStop = new CancellationTokenSource();
                var token = updateStop.Token;
                updateWorker = Task.Run(async () =>
                {
                    try { await new UpdateScheduler(new UpdateFetcher()).RunAsync(currentTag, () => updateEnabled, () => settings.FailedTag, TryInstall, Log, token); }
                    catch (OperationCanceledException) when (token.IsCancellationRequested) { }
                    catch (Exception ex) { Log(ex.ToString()); }
                });
            }
            bool Handover()
            {
                try
                {
                    var result = RenameHandover.Run(new HandoverEnvironment());
                    foreach (string line in result.Actions) Log(line);
                    foreach (string line in result.Warnings) { Log(line); Notify("PiloSync", result.OldRunning ? Strings.Tray.OldPalmSyncRunning : line); }
                    if (result.OldRunning) return false;
                }
                catch (Exception ex) { Log(ex.ToString()); Notify("PiloSync", ex.Message); }
                // Only a running old PalmSync blocks listening; other failures are logged as before.
                try { StartupCommand.MigrateRegistration(new StartupEnvironment()); } catch (Exception ex) { Log(ex.ToString()); }
                return true;
            }
            void Start() { if (!Handover()) { paused = true; Refresh(); return; } paused = false; Refresh(); stop = new(); worker = ListenerSupervisor.Run(t => listen(Log, t), Log, stop.Token); }
            async Task Stop() { stop?.Cancel(); await worker; stop?.Dispose(); stop = null; }
            void Open(string path) { try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch (Exception ex) { Log(ex.ToString()); Notify(Strings.Tray.CantOpen, ex.Message); } }
            AddDeviceActions(menu, () => paused, Refresh);
            AddUsbDriverActions(menu, trayIcon, Open);
            var deviceInstall = new ToolStripMenuItem(Strings.Tray.MenuInstall, null, (_, _) => SelectInstall([]));
            menu.Items.Insert(1, deviceInstall);
            menu.Opening += (_, _) =>
            {
                try { var store = new PiloSync.Core.AccountStore(InitialSetup.Ensure(new PalmRegistry(), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Log)); deviceInstall.Enabled = HasUsers(store.Data.Users.Count); deviceInstall.ToolTipText = deviceInstall.Enabled ? "" : Strings.Tray.FirstSyncRequired; }
                catch (Exception ex) { Log(ex.ToString()); deviceInstall.Enabled = false; }
            };
            var schedule = new ToolStripMenuItem(Strings.Tray.MenuSchedule, null, (_, _) => SelectSchedule());
            menu.Items.Insert(2, schedule);
            string? launcherVersion = Environment.GetEnvironmentVariable("PILOSYNC_LAUNCHER_VERSION");
            string versionText = FormatVersion(UpdateFetcher.CurrentTag, launcherVersion, Strings.Tray.DevBuild);
            Log($"{versionText} を起動");
            AddAssociationItems(menu);
            pipeWorker = Task.Run(() => InstallPipe.Listen(paths => control.BeginInvoke((Action)(() => SelectInstall(paths))), Log, pipeStop.Token));
            if (installFiles.Length > 0) control.BeginInvoke((Action)(() => SelectInstall(installFiles)));
            menu.Items.Add(Strings.Tray.MenuLog, null, (_, _) => { Log("ログを開きます"); Open(TodayLog); });
            menu.Items.Add(Strings.Tray.MenuDataFolder, null, (_, _) => { var path = InitialSetup.Ensure(new PalmRegistry(), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Log); Open(path); });
            var startup = new ToolStripMenuItem(Strings.Tray.MenuStartup); menu.Items.Add(startup);
            menu.Items.Add(new ToolStripMenuItem(versionText) { Enabled = false });
            if (currentTag is not null)
            {
                var autoUpdate = new ToolStripMenuItem(Strings.Tray.MenuAutoUpdate) { CheckOnClick = true, Checked = updateEnabled, ToolTipText = Strings.Tray.AutoUpdateTip };
                menu.ShowItemToolTips = true;
                menu.Items.Add(autoUpdate);
                var manualUpdate = new ToolStripMenuItem(Strings.Tray.MenuCheckUpdate);
                menu.Items.Add(manualUpdate);
                manualUpdate.Click += async (_, _) =>
                {
                    manualUpdate.Enabled = false;
                    using var checkStop = new CancellationTokenSource();
                    manualUpdateStop = checkStop;
                    try
                    {
                        var result = await Task.Run(() => manualScheduler.CheckNowAsync(currentTag, () => settings.FailedTag, TryInstall, Log, checkStop.Token));
                        if (result == ManualCheckResult.Latest) Notify("PiloSync", Strings.Tray.UpToDate);
                        else if (result == ManualCheckResult.Deferred) Notify("PiloSync", Strings.Tray.UpdateDeferred);
                        else if (result == ManualCheckResult.Failed) Notify("PiloSync", Strings.Tray.UpdateCheckFailed);
                    }
                    finally { manualUpdateStop = null; manualUpdate.Enabled = true; }
                };
                autoUpdate.CheckedChanged += (_, _) =>
                {
                    updateEnabled = autoUpdate.Checked;
                    settings.SetEnabled(updateEnabled);
                    Log($"自動アップデート: {(updateEnabled ? "オン" : "オフ")}");
                    if (updateEnabled) StartUpdates(); else updateStop?.Cancel();
                };
            }
            var environment = new StartupEnvironment();
            void RefreshStartup()
            {
                try { startup.Checked = StartupCommand.IsRegistered(environment.GetPiloSync(), [StartupEnvironment.LauncherExecutable, StartupEnvironment.CurrentExecutable]); }
                catch (Exception ex) { Log(ex.ToString()); Notify("PiloSync", string.Format(Strings.Tray.StartupFailed, ex.Message)); }
            }
            menu.Opening += (_, _) => RefreshStartup();
            startup.Click += async (_, _) =>
            {
                bool enable = !startup.Checked; startup.Enabled = false;
                try
                {
                    string message = await Task.Run(() =>
                    {
                        if (!enable) { StartupCommand.DisableRegistration(environment); return Strings.Tray.StartupDisabled; }
                        var remaining = StartupCommand.Install(environment, TextWriter.Null);
                        return remaining.Count > 0 ? Strings.Tray.StartupNotStopped : Strings.Tray.StartupEnabled;
                    });
                    Notify("PiloSync", message);
                }
                catch (Exception ex) { Log(ex.ToString()); Notify("PiloSync", string.Format(Strings.Tray.StartupFailed, ex.Message)); }
                finally { RefreshStartup(); startup.Enabled = true; }
            };
            var pause = menu.Items.Add(Strings.Tray.MenuPause);
            pause.Click += async (_, _) => { menu.Enabled = false; try { if (stop is null) { Start(); pause.Text = paused ? Strings.Tray.MenuResume : Strings.Tray.MenuPause; if (!paused) Notify("PiloSync", Strings.Tray.Resumed); } else { paused = true; Refresh(); await Stop(); pause.Text = Strings.Tray.MenuResume; Notify("PiloSync", Strings.Tray.Paused); } } catch (Exception ex) { Crash(ex); } finally { menu.Enabled = true; } };
            var exit = menu.Items.Add(Strings.Tray.MenuExit); exit.Click += async (_, _) => { menu.Enabled = false; paused = true; Refresh(); await Stop(); trayIcon.Visible = false; Application.ExitThread(); };
            AddExtraActions(menu, trayIcon, schedule, pause, () => paused, () => exit.PerformClick());
            try
            {
                for (int i = 0; i < TrayIcons.FrameCount; i++) frames.Add(TrayIcons.Create(size, i, false));
                Start();
                if (!paused && stop is not null) { try { UpdateHandover.SignalReady(); } catch (Exception ex) { Log(ex.ToString()); } }
                try
                {
                    if (UpdateHandover.ReadUpdatedFrom() is not null)
                    {
                        UpdateHandover.ClearUpdatedFrom();
                        Log($"PiloSync {Version} に更新しました"); Notify("PiloSync", string.Format(Strings.Tray.Updated, Version));
                    }
                }
                catch (Exception ex) { Log(ex.ToString()); }
                StartUpdates();
                pause.Text = paused ? Strings.Tray.MenuResume : Strings.Tray.MenuPause;
                foreach (var process in Process.GetProcessesByName("HotSync")) { process.Dispose(); Notify("PiloSync", Strings.Tray.OriginalHotSyncRunning); break; }
                Application.Run();
            }
            catch (Exception ex) { Crash(ex); result = 1; }
            finally { updateStop?.Cancel(); manualUpdateStop?.Cancel(); pipeStop.Cancel(); try { pipeWorker.GetAwaiter().GetResult(); } catch (Exception ex) { Crash(ex); } installForm?.Close(); activation.Unregister(null); timer.Stop(); stop?.Cancel(); try { worker.GetAwaiter().GetResult(); } catch (Exception ex) { Crash(ex); } stop?.Dispose(); refresh = null; icon = null; dispatcher = null; trayIcon.Visible = false; trayIcon.Icon = null; foreach (var item in frames) item.Dispose(); finished.Set(); }
        });
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        bool mutexReleased = WaitHandle.WaitAny([releaseRequest, finished]) == 0;
        if (mutexReleased) { mutex.ReleaseMutex(); mutex.Dispose(); released.Set(); }
        thread.Join();
        if (!mutexReleased) mutex.ReleaseMutex();
        return result;
    }
}
