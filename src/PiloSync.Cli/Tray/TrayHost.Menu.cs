using System.Diagnostics;
using System.Windows.Forms;
using PiloSync.Core;

namespace PiloSync.Cli;

public static partial class TrayHost
{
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
        void Populate(ToolStripMenuItem item, AccountStore store, PalmAccount[] accounts, bool isBackup)
        {
            item.DropDownItems.Clear();
            if (accounts.Length > 1) foreach (var account in accounts) item.DropDownItems.Add(account.Name, null, (_, _) => OpenFolder(store, account, isBackup));
        }
        void OpenSingle(bool isBackup)
        {
            try
            {
                var store = new AccountStore(InitialSetup.Ensure(new PalmRegistry(), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Log));
                var accounts = store.Data.Users.ToArray();
                if (accounts.Length == 0) Notify("PiloSync", Strings.Install.NoAccounts);
                else if (accounts.Length == 1) OpenFolder(store, accounts[0], isBackup);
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
                var store = new AccountStore(InitialSetup.Ensure(new PalmRegistry(), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Log));
                var accounts = store.Data.Users.ToArray(); Populate(install, store, accounts, false); Populate(backup, store, accounts, true);
            }
            catch (Exception ex) { Log(ex.ToString()); install.DropDownItems.Clear(); backup.DropDownItems.Clear(); }
        };
        tray.MouseUp += (_, e) => { if (e.Button == MouseButtons.Left) menu.Show(Cursor.Position); };
        var restore = new ToolStripMenuItem(Strings.Tray.SwitchBack);
        menu.Items.Insert(menu.Items.IndexOf(pause), new ToolStripSeparator());
        menu.Items.Insert(menu.Items.IndexOf(pause), restore);
        restore.Click += (_, _) =>
        {
            if (MessageBox.Show(Strings.Tray.SwitchBackConfirm, Strings.Tray.SwitchBack, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            try { StartupCommand.Restore(new StartupEnvironment(), TextWriter.Null); exit(); }
            catch (Exception ex) { Log(ex.ToString()); Notify("PiloSync", string.Format(Strings.Tray.StartupFailed, ex.Message)); }
        };
    }
}
