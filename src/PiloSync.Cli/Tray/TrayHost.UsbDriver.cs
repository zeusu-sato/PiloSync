using System.Windows.Forms;
using System.Diagnostics;
using System.Drawing;
using PiloSync.Cli.UsbDriver;
using PiloSync.Usb;

namespace PiloSync.Cli;

public enum UsbDriverStatus { None, Missing, Installing, MemoryIntegrity }

public sealed class UsbDriverState
{
    private readonly object gate = new();
    private readonly HashSet<string> notified = new(StringComparer.OrdinalIgnoreCase);
    private bool missing, installing, blocked, notInstalled;
    public bool NotInstalled { get { lock (gate) return notInstalled; } }
    public void SetInstalled(bool installed) { lock (gate) notInstalled = !installed; }
    private readonly HashSet<string> blockedNotified = new(StringComparer.OrdinalIgnoreCase);
    private int generation;
    public int Generation { get { lock (gate) return generation; } }
    public UsbDriverStatus Status { get { lock (gate) return installing ? UsbDriverStatus.Installing : blocked ? UsbDriverStatus.MemoryIntegrity : missing ? UsbDriverStatus.Missing : UsbDriverStatus.None; } }
    public bool Observe(string id, bool installed)
    {
        lock (gate)
        {
            if (installed) { missing = false; return false; }
            missing = true;
            return notified.Add(id);
        }
    }
    public IReadOnlyList<string> ObserveBlocked(IEnumerable<string> ids)
    {
        lock (gate)
        {
            var current = ids.ToArray();
            blocked = current.Length > 0;
            return current.Where(id => blockedNotified.Add(id)).ToArray();
        }
    }
    public bool TryStart() { lock (gate) { if (installing || !(missing || notInstalled)) return false; installing = true; return true; } }
    public void Finish(bool success) { lock (gate) { installing = false; if (success) { missing = false; notInstalled = false; notified.Clear(); generation++; } } }
}

public static partial class TrayHost
{
    private static readonly UsbDriverState DriverState = new();
    private static bool lastNotificationWasDriver;
    private static bool lastNotificationWasMemoryIntegrity;
    private static readonly HashSet<string> LoggedDrivers = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> DriverErrors = new();

    private static void ShowNotification(string title, string message, bool driver)
    {
        try { dispatcher?.BeginInvoke((Action)(() => { if (icon is null) return; lastNotificationWasDriver = driver; lastNotificationWasMemoryIntegrity = false; icon.ShowBalloonTip(5000, title, message.Length > 240 ? message[..240] : message, ToolTipIcon.Info); })); }
        catch (InvalidOperationException) { }
    }

    internal static async Task WatchUsbDrivers(Action<string> log, CancellationToken cancellation)
    {
        var checkedIds = new Dictionary<string, (int Generation, bool Installed)>(StringComparer.OrdinalIgnoreCase);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            do
            {
                try
                {
                    var devices = UsbDriverDetection.Enumerate();
                    var missing = UsbDriverDetection.Missing(devices);
                    var missingIds = missing.Select(d => d.InstanceId).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    foreach (var device in devices.Where(d => missingIds.Contains(d.InstanceId) || d.ProblemCode != 0))
                    {
                        string key = $"{device.InstanceId}|{device.ProblemCode}|{device.Vid:X4}|{device.Pid:X4}";
                        if (LoggedDrivers.Add(key)) log($"USB ドライバー: VID_{device.Vid:X4}&PID_{device.Pid:X4} 問題コード {device.ProblemCode} {device.InstanceId}");
                    }
                    var blocked = UsbDriverDetection.Blocked(devices, UsbDriverDetection.MemoryIntegrityEnabled());
                    foreach (var id in DriverState.ObserveBlocked(blocked.Select(d => d.InstanceId)))
                    {
                        try { dispatcher?.BeginInvoke((Action)(() => { if (icon is null) return; lastNotificationWasDriver = false; lastNotificationWasMemoryIntegrity = true; icon.ShowBalloonTip(5000, Strings.Tray.MemoryTitle, Strings.Tray.MemoryNotice, ToolTipIcon.Warning); })); }
                        catch (InvalidOperationException) { }
                    }
                    Update();
                    foreach (var id in checkedIds.Keys.Where(id => !missingIds.Contains(id)).ToArray()) checkedIds.Remove(id);
                    foreach (var device in missing)
                    {
                        int generation = DriverState.Generation;
                        if (!checkedIds.TryGetValue(device.InstanceId, out var check) || check.Generation != generation)
                            checkedIds[device.InstanceId] = check = (generation, UsbDriverInstaller.IsInstalled());
                        bool installed = check.Installed;
                        DriverState.SetInstalled(installed);
                        if (DriverState.Observe(device.InstanceId, installed)) ShowNotification(Strings.Tray.UsbTitle, Strings.Tray.UsbNotice, true);
                        Update();
                    }
                }
                catch (Exception ex) { if (DriverErrors.Add(ex.ToString())) log($"USB ドライバーの一覧取得失敗: {ex.Message}"); }
            } while (await timer.WaitForNextTickAsync(cancellation));
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
    }

    private static void AddUsbDriverActions(ContextMenuStrip menu, NotifyIcon tray, Action<string> open)
    {
        _ = Task.Run(() => { try { DriverState.SetInstalled(UsbDriverInstaller.IsInstalled()); } catch (Exception ex) { Log(ex.ToString()); } });
        var item = new ToolStripMenuItem(Strings.Tray.UsbMenu) { ToolTipText = Strings.Tray.UsbTip };
        menu.Items.Insert(1, item);
        var memoryItem = new ToolStripMenuItem(Strings.Tray.MemoryMenu);
        menu.Items.Insert(1, memoryItem);
        menu.Opening += (_, _) => memoryItem.Visible = DriverState.Status == UsbDriverStatus.MemoryIntegrity;
        void ShowMemorySettings()
        {
            using var form = new Form { Text = Strings.Tray.MemoryTitle, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterScreen, MinimizeBox = false, MaximizeBox = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            var layout = new TableLayoutPanel { AutoSize = true, Padding = new Padding(16), ColumnCount = 2, RowCount = 2 };
            var label = new Label { Text = Strings.Tray.MemoryConfirm, AutoSize = true, MaximumSize = new Size(420, 0), Margin = new Padding(3, 3, 3, 16) };
            layout.Controls.Add(label, 0, 0); layout.SetColumnSpan(label, 2);
            var accept = new Button { Text = Strings.Tray.MemoryOpen, AutoSize = true, DialogResult = DialogResult.OK, Anchor = AnchorStyles.Right };
            var cancel = new Button { Text = Strings.Tray.MemoryCancel, AutoSize = true, DialogResult = DialogResult.Cancel };
            layout.Controls.Add(accept, 0, 1); layout.Controls.Add(cancel, 1, 1); form.Controls.Add(layout); form.AcceptButton = accept; form.CancelButton = cancel;
            if (form.ShowDialog() != DialogResult.OK) return;
            try { Process.Start(new ProcessStartInfo("windowsdefender://coreisolation") { UseShellExecute = true }); }
            catch (Exception ex) { Log(ex.ToString()); open("windowsdefender:"); }
        }
        memoryItem.Click += (_, _) => ShowMemorySettings();
        menu.Opening += (_, _) => { item.Visible = DriverState.NotInstalled || DriverState.Status is UsbDriverStatus.Missing or UsbDriverStatus.Installing; item.Enabled = DriverState.Status != UsbDriverStatus.Installing; };
        async void Install()
        {
            if (!DriverState.TryStart()) return;
            Update();
            try
            {
                var result = await Task.Run(() => new UsbDriverInstaller().InstallAsync(Log));
                DriverState.Finish(result == UsbDriverResult.Installed);
                Update();
                if (result == UsbDriverResult.Installed) Notify(Strings.Tray.UsbTitle, Strings.Tray.UsbSuccess);
                else if (result == UsbDriverResult.Cancelled) Notify(Strings.Tray.UsbTitle, Strings.Setup.UsbCancelled);
                else if (result is UsbDriverResult.DownloadFailed or UsbDriverResult.InstallFailed)
                {
                    Notify(Strings.Tray.UsbTitle, result == UsbDriverResult.DownloadFailed ? Strings.Tray.UsbDownloadFailed : Strings.Tray.UsbInstallFailed);
                    open(UsbDriverInstaller.GuideUrl);
                }
            }
            catch (Exception ex) { DriverState.Finish(false); Update(); Log(ex.ToString()); Notify(Strings.Tray.UsbTitle, Strings.Tray.UsbInstallFailed); open(UsbDriverInstaller.GuideUrl); }
        }
        item.Click += (_, _) => Install();
        tray.BalloonTipClicked += (_, _) => { if (lastNotificationWasDriver) { lastNotificationWasDriver = false; Install(); } else if (lastNotificationWasMemoryIntegrity) { lastNotificationWasMemoryIntegrity = false; ShowMemorySettings(); } };
    }
}
