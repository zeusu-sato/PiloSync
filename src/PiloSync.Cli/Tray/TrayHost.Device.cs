using System.Windows.Forms;

namespace PiloSync.Cli;

public static class ListenerSupervisor
{
    public static async Task Run(Func<CancellationToken, Task> listen, Action<string> log, CancellationToken token, int retryMilliseconds = 2000)
    {
        while (!token.IsCancellationRequested)
        {
            try { await listen(token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception ex) { log(ex.ToString()); }
            if (!token.IsCancellationRequested)
                try { await Task.Delay(retryMilliseconds, token); } catch (OperationCanceledException) { break; }
        }
    }
}

public static partial class TrayHost
{
    public static bool HasBackups(PiloSync.Core.AccountStore store) => store.Data.Users.Any(account => { string folder = Path.Combine(store.GetUserFolder(account), "Backup"); return Directory.Exists(folder) && Directory.EnumerateFiles(folder).Any(); });
    private static void AddDeviceActions(ContextMenuStrip menu, Func<bool> paused, Action refreshStatus)
    {
        var restore = menu.Items.Add(Strings.Device.MenuRestore);
        menu.Opening += (_, _) =>
        {
            var request = NextSync.Current; restore.Text = request is null ? Strings.Device.MenuRestore : string.Format(Strings.Device.MenuCancelRestore, request.AccountName);
            try
            {
                string path = InitialSetup.Ensure(new PalmRegistry(), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Log);
                var store = new PiloSync.Core.AccountStore(path); var accounts = store.Data.Users.ToArray();
                restore.Enabled = HasUsers(accounts.Length);
                restore.ToolTipText = accounts.Length == 0 ? Strings.Tray.FirstSyncRequired : accounts.Length == 1 ? store.GetBackupFolder(accounts[0]) : path;
            }
            catch (Exception ex) { Log(ex.ToString()); restore.Enabled = false; }
        };
        restore.Click += (_, _) =>
        {
            if (NextSync.Current is not null) { NextSync.Cancel(); refreshStatus(); Notify("PiloSync", Strings.Device.RestoreCancelled); return; }
            try { SelectRestore(paused, refreshStatus); }
            catch (Exception ex) { Log(ex.ToString()); Notify(Strings.Device.RestoreTitle, ex.Message); }
        };
        menu.Items.Add(new ToolStripSeparator());
    }
    private static void SelectRestore(Func<bool> paused, Action refreshStatus)
    {
        string path = InitialSetup.Ensure(new PalmRegistry(), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Log);
        var store = new PiloSync.Core.AccountStore(path);
        if (!HasBackups(store)) { Notify(Strings.Device.RestoreTitle, Strings.Device.NoAccounts); return; }
        using var form = new Form { Text = Strings.Device.RestoreTitle, ClientSize = new(540, 280), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen };
        using var list = new ListBox { Location = new(12, 12), Size = new(516, 210), HorizontalScrollbar = true };
        var accounts = store.Data.Users.ToArray();
        foreach (var account in accounts)
        {
            string detail;
            try
            {
                string backup = Path.Combine(store.GetUserFolder(account), "Backup");
                var files = Directory.Exists(backup) ? new DirectoryInfo(backup).GetFiles() : [];
                string count = files.Length switch { 0 => Strings.Device.FileCountZero, 1 => Strings.Device.FileCountOne, _ => string.Format(Strings.Device.FileCountMany, files.Length) };
                detail = files.Length == 0 ? count : string.Format(Strings.Device.FilesWithDate, count, files.Max(f => f.LastWriteTime).ToString(Strings.Device.DateFormat));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { detail = Strings.Device.BackupUnreadable; }
            list.Items.Add(string.Format(Strings.Device.AccountItem, account.Name, detail));
        }
        using var ok = new Button { Text = Strings.Device.Restore, Location = new(326, 238), Size = new(96, 30) };
        using var cancel = new Button { Text = Strings.Tray.Cancel, Location = new(432, 238), Size = new(96, 30), DialogResult = DialogResult.Cancel };
        form.Controls.AddRange([list, ok, cancel]); form.AcceptButton = ok; form.CancelButton = cancel; list.SelectedIndex = 0;
        ok.Click += (_, _) =>
        {
            if (list.SelectedIndex < 0) return;
            string name = accounts[list.SelectedIndex].Name;
            if (MessageBox.Show(form, string.Format(Strings.Device.Confirm, name), Strings.Device.RestoreTitle, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
            NextSync.Reserve(new(name)); refreshStatus();
            Notify("PiloSync", paused() ? Strings.Device.ReservedPaused : string.Format(Strings.Device.Reserved, name));
            form.DialogResult = DialogResult.OK;
        };
        form.ShowDialog();
    }
}
