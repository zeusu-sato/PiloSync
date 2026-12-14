using System.Diagnostics;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using PiloSync.Core;

namespace PiloSync.Cli;

public static partial class TrayHost
{
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr handle);
    public static string FormatVersion(string? tag, string? launcher, string dev)
    {
        string version = tag ?? dev;
        if (string.IsNullOrEmpty(launcher)) return $"PiloSync {version}";
        if (tag is not null && launcher == tag[(tag.IndexOf('.') + 1)..]) return $"PiloSync {tag}";
        return $"PiloSync {launcher} / cli {version}";
    }
    private static string BackupStamp => Path.Combine(AppFolder.Current, "last-backup.txt");
    public static void RecordBackup()
    {
        try { lock (LogGate) { Directory.CreateDirectory(AppFolder.Current); File.WriteAllText(BackupStamp, DateTimeOffset.Now.ToString("O")); } }
        catch (Exception ex) { Log(ex.ToString()); }
    }
    public static bool HasUsers(int count) => count > 0;
    private static void AddExtraActions(ContextMenuStrip menu, NotifyIcon tray, ToolStripItem schedule, ToolStripItem pause, Func<bool> paused, Action exit)
    {
        var status = new ToolStripMenuItem { Enabled = false };
        menu.Items.Insert(0, status);
        menu.Items.Insert(menu.Items.IndexOf(status) + 1, new ToolStripSeparator());
        var install = new ToolStripMenuItem(Strings.Tray.OpenInstall);
        var backup = new ToolStripMenuItem(Strings.Tray.OpenBackup);
        menu.Items.Insert(menu.Items.IndexOf(schedule), install); menu.Items.Insert(menu.Items.IndexOf(schedule), backup);
        void OpenFolder(AccountStore store, PalmAccount account, bool isBackup)
        {
            try { string path = isBackup ? store.GetBackupFolder(account) : store.GetInstallFolder(account); Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) { Log(ex.ToString()); Notify(Strings.Tray.CantOpen, ex.Message); }
        }
        void Populate(ToolStripMenuItem item, AccountStore store, PalmAccount[] accounts, bool isBackup, string storeRoot)
        {
            item.DropDownItems.Clear();
            item.Enabled = HasUsers(accounts.Length);
            string Folder(PalmAccount account) => isBackup ? store.GetBackupFolder(account) : store.GetInstallFolder(account);
            item.ToolTipText = accounts.Length == 0 ? Strings.Tray.FirstSyncRequired + Environment.NewLine + storeRoot : accounts.Length == 1 ? Folder(accounts[0]) : "";
            if (accounts.Length > 1) foreach (var account in accounts)
            {
                var child = new ToolStripMenuItem(account.Name, null, (_, _) => OpenFolder(store, account, isBackup)) { ToolTipText = Folder(account) };
                item.DropDownItems.Add(child);
            }
            item.DropDown.ShowItemToolTips = true;
        }
        void OpenSingle(bool isBackup)
        {
            try
            {
                string path = InitialSetup.Ensure(new PalmRegistry(), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Log);
                var store = new AccountStore(path);
                var accounts = store.Data.Users.ToArray();
                if (accounts.Length == 1) OpenFolder(store, accounts[0], isBackup);
            }
            catch (Exception ex) { Log(ex.ToString()); Notify(Strings.Tray.CantOpen, ex.Message); }
        }
        install.Click += (_, _) => OpenSingle(false); backup.Click += (_, _) => OpenSingle(true);
        menu.ShowItemToolTips = true;
        menu.Opening += (_, _) =>
        {
            status.Text = Status.Snapshot(paused(), NextSync.Current?.AccountName, false, DriverState.Status).Text;
            status.ToolTipText = "";
            try
            {
                if (File.Exists(BackupStamp) && DateTimeOffset.TryParse(File.ReadAllText(BackupStamp), out var date)) status.ToolTipText = string.Format(Strings.Tray.LastBackup, date.LocalDateTime.ToString("g"));
                string path = InitialSetup.Ensure(new PalmRegistry(), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Log);
                var store = new AccountStore(path);
                var accounts = store.Data.Users.ToArray(); Populate(install, store, accounts, false, path); Populate(backup, store, accounts, true, path);
            }
            catch (Exception ex) { Log(ex.ToString()); install.DropDownItems.Clear(); backup.DropDownItems.Clear(); }
        };
        tray.MouseUp += (_, e) => { if (e.Button != MouseButtons.Left || menu.Visible) return; var show = typeof(NotifyIcon).GetMethod("ShowContextMenu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic); if (show is not null) show.Invoke(tray, null); else { SetForegroundWindow(menu.Handle); menu.Show(Cursor.Position); } };
        var restore = new ToolStripMenuItem(Strings.Tray.SwitchBack);
        var separator = new ToolStripSeparator();
        menu.Items.Insert(menu.Items.IndexOf(pause), separator);
        menu.Items.Insert(menu.Items.IndexOf(pause), restore);
        menu.Opening += (_, _) => { try { restore.Visible = separator.Visible = StartupCommand.CanSwitchBack(new StartupEnvironment()); } catch (Exception ex) { Log(ex.ToString()); restore.Visible = separator.Visible = false; } };
        restore.Click += (_, _) =>
        {
            if (MessageBox.Show(Strings.Tray.SwitchBackConfirm, Strings.Tray.SwitchBack, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            try { StartupCommand.Restore(new StartupEnvironment(), TextWriter.Null); MessageBox.Show(Strings.Tray.SwitchBackDone, Strings.Tray.SwitchBack, MessageBoxButtons.OK, MessageBoxIcon.Information); exit(); }
            catch (Exception ex) { Log(ex.ToString()); Notify("PiloSync", string.Format(Strings.Tray.StartupFailed, ex.Message)); }
        };
    }
}
