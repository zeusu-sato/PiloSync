using System.Windows.Forms;
using PiloSync.Core;

namespace PiloSync.Cli;

public static partial class TrayHost
{
    private static Form? scheduleForm;
    private static void SelectSchedule()
    {
        try
        {
            if (scheduleForm is not null) { if (scheduleForm.WindowState == FormWindowState.Minimized) scheduleForm.WindowState = FormWindowState.Normal; scheduleForm.Activate(); return; }
            string path = HotSyncSchedule.DefaultPath;
            string dataPath = InitialSetup.Ensure(new PalmRegistry(), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Log);
            string[] accounts = !string.IsNullOrWhiteSpace(dataPath) && File.Exists(Path.Combine(dataPath, "users.dat"))
                ? new AccountStore(dataPath).Data.Users.Select(u => u.Name).ToArray() : [];
            var form = CreateScheduleForm(path, accounts, () => Notify(Strings.Schedule.Title, Strings.Schedule.Saved));
            scheduleForm = form;
            form.FormClosed += (_, _) => scheduleForm = null;
            form.Show();
        }
        catch (Exception ex) { Log(ex.ToString()); Notify(Strings.Schedule.Title, ex.Message); }
    }

    public static Form CreateScheduleForm(string path, string[] accounts, Action notifySaved)
    {
            var settings = HotSyncSchedule.LoadSettings(path);
            if (settings.Legacy) settings = HotSyncSchedule.Update(path, current => current.MigrateLegacy(accounts));
            DayOfWeek[] days = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];
            var form = new ScheduleForm { Text = Strings.Schedule.Title, ClientSize = new(610, 260), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen };
            var userLabel = new Label { Text = Strings.Schedule.Users, Location = new(12, 12), AutoSize = true };
            var users = new CheckedListBox { Enabled = accounts.Length > 0, Location = new(12, 36), Size = new(180, 170), CheckOnClick = true };
            var grid = new DataGridView { Enabled = accounts.Length > 0, Location = new(202, 36), Size = new(396, 170), AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeColumns = false, AllowUserToResizeRows = false, RowHeadersVisible = false, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, ScrollBars = ScrollBars.Vertical, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Strings.Schedule.Time, ReadOnly = true, FillWeight = 150, SortMode = DataGridViewColumnSortMode.NotSortable });
            foreach (string name in Strings.Schedule.Weekdays.Split(','))
                grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = name, SortMode = DataGridViewColumnSortMode.NotSortable });
            var picker = new DateTimePicker { Location = new(202, 220), Size = new(96, 27), Format = DateTimePickerFormat.Custom, CustomFormat = "H:mm", ShowUpDown = true, Enabled = accounts.Length > 0, Value = DateTime.Today.AddHours(DateTime.Now.Hour + 1) };
            var add = new Button { Text = Strings.Schedule.Add, Location = new(308, 218), Size = new(60, 30) };
            var remove = new Button { Text = Strings.Tray.Delete, Location = new(378, 218), Size = new(60, 30), Enabled = false };
            var close = new Button { Text = Strings.Schedule.Close, Location = new(518, 218), Size = new(80, 30) };
            var tip = new ToolTip(); tip.SetToolTip(userLabel, Strings.Schedule.UsersTip); tip.SetToolTip(users, Strings.Schedule.UsersTip);
            bool changed = false; bool refreshing = false; bool tipped = false; int hoverIndex = -1;
            form.Controls.AddRange([userLabel, users, grid, picker, add, remove, close]); form.AcceptButton = add; form.CancelButton = close;
            close.Click += (_, _) => form.Close();
            if (accounts.Length == 0)
            {
                var empty = new Label { Text = Strings.Schedule.EmptyUsers, ForeColor = System.Drawing.SystemColors.GrayText, BackColor = users.BackColor, Location = new(15, 39), Size = new(174, 50) };
                form.Controls.Add(empty); empty.BringToFront();
            }
            int? SelectedMinutes() => grid.SelectedRows.Count > 0 ? (int?)grid.SelectedRows[0].Tag : null;
            void Reload(ScheduleSettings value, int? selected = null)
            {
                refreshing = true;
                try
                {
                    settings = value;
                    int userIndex = users.SelectedIndex;
                    users.Items.Clear();
                    foreach (string name in accounts)
                        users.Items.Add(name, value.StateFor(name) switch { ScheduleDeviceState.On => CheckState.Checked, ScheduleDeviceState.Inherit => CheckState.Indeterminate, _ => CheckState.Unchecked });
                    if (userIndex >= 0 && userIndex < users.Items.Count) users.SelectedIndex = userIndex;
                    grid.Rows.Clear();
                    foreach (var time in value.Times)
                    {
                        int row = grid.Rows.Add(); grid.Rows[row].Tag = time.Minutes;
                        grid.Rows[row].Cells[0].Value = HotSyncSchedule.Format(time.Minutes);
                        for (int i = 0; i < days.Length; i++) grid.Rows[row].Cells[i + 1].Value = time.Days.Contains(days[i]);
                    }
                    grid.ClearSelection();
                    foreach (DataGridViewRow row in grid.Rows) if (row.Tag is int valueMinutes && valueMinutes == selected) { row.Selected = true; grid.CurrentCell = row.Cells[0]; break; }
                    remove.Enabled = accounts.Length > 0 && grid.SelectedRows.Count > 0;
                    add.Enabled = accounts.Length > 0 && days.Any(day => value.Times.Count(t => t.Days.Contains(day)) < HotSyncSchedule.MaxTimes);
                }
                finally { refreshing = false; }
            }
            void Save(Func<ScheduleSettings, ScheduleSettings> change, int? selected)
            {
                try
                {
                    bool modified = false;
                    var updated = HotSyncSchedule.Update(path, current =>
                    {
                        var before = current.MigrateLegacy(accounts); var after = change(before);
                        modified = System.Text.Json.JsonSerializer.Serialize(before) != System.Text.Json.JsonSerializer.Serialize(after);
                        return after;
                    });
                    changed |= modified; Reload(updated, selected);
                }
                catch (Exception ex)
                {
                    Log(ex.ToString()); MessageBox.Show(form, ex.Message, Strings.Schedule.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    Reload(HotSyncSchedule.LoadSettings(path), selected);
                }
            }
            users.ItemCheck += (_, e) =>
            {
                if (refreshing) return;
                string name = (string)users.Items[e.Index];
                var state = e.CurrentValue == CheckState.Checked ? ScheduleDeviceState.Off : ScheduleDeviceState.On;
                e.NewValue = e.CurrentValue;
                int? selected = SelectedMinutes();
                form.BeginInvoke((Action)(() => Save(current => current with { Devices = current.Devices.Where(d => !string.Equals(d.Name, name, StringComparison.Ordinal)).Append(new ScheduleDevice(name, state)).ToArray() }, selected)));
            };
            users.MouseMove += (_, e) =>
            {
                int index = users.IndexFromPoint(e.Location);
                if (index == hoverIndex) return;
                hoverIndex = index; tip.Hide(users);
                if (index >= 0 && users.GetItemCheckState(index) == CheckState.Indeterminate) tip.Show(Strings.Schedule.InheritTip, users, e.X, e.Y + 20, 3000);
            };
            users.MouseLeave += (_, _) => { hoverIndex = -1; tip.Hide(users); };
            grid.SelectionChanged += (_, _) => { if (!refreshing) remove.Enabled = accounts.Length > 0 && grid.SelectedRows.Count > 0; };
            grid.CurrentCellDirtyStateChanged += (_, _) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += (_, e) =>
            {
                if (refreshing || e.RowIndex < 0 || e.ColumnIndex < 1) return;
                int minutes = (int)grid.Rows[e.RowIndex].Tag!; DayOfWeek day = days[e.ColumnIndex - 1];
                bool enabled = grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value is true;
                int column = e.ColumnIndex;
                form.BeginInvoke((Action)(() =>
                {
                    bool full = false;
                    Save(current =>
                    {
                        var row = current.Times.FirstOrDefault(t => t.Minutes == minutes);
                        if (row is null) return current;
                        if (enabled && !row.Days.Contains(day) && current.Times.Count(t => t.Days.Contains(day)) >= HotSyncSchedule.MaxTimes) { full = true; return current; }
                        var updated = enabled ? row.Days.Append(day).Distinct().ToArray() : row.Days.Where(d => d != day).ToArray();
                        return current with { Times = current.Times.Select(t => t.Minutes == minutes ? t with { Days = updated } : t).ToArray() };
                    }, minutes);
                    if (full)
                    {
                        var row = grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => r.Tag is int rowMinutes && rowMinutes == minutes);
                        if (row is not null) { var rect = grid.GetCellDisplayRectangle(column, row.Index, true); tip.Show(Strings.Schedule.MaxTip, grid, rect.Left, rect.Bottom, 3000); }
                    }
                }));
            };
            add.Click += (_, _) =>
            {
                int minutes = picker.Value.Hour * 60 + picker.Value.Minute;
                if (settings.Times.Any(t => t.Minutes == minutes)) { Reload(settings, minutes); return; }
                Save(current =>
                {
                    if (current.Times.Any(t => t.Minutes == minutes)) return current;
                    var available = days.Where(day => current.Times.Count(t => t.Days.Contains(day)) < HotSyncSchedule.MaxTimes).ToArray();
                    return available.Length == 0 ? current : current with { Times = current.Times.Append(new ScheduleTime(minutes, available)).ToArray() };
                }, minutes);
            };
            remove.Click += (_, _) => { int? selected = SelectedMinutes(); if (selected is int minutes) Save(current => current with { Times = current.Times.Where(t => t.Minutes != minutes).ToArray() }, null); };
            form.MouseMove += (_, e) =>
            {
                bool over = accounts.Length > 0 && !add.Enabled && add.Bounds.Contains(e.Location);
                if (over == tipped) return;
                tipped = over;
                if (over) tip.Show(Strings.Schedule.MaxTip, form, add.Right, add.Bottom); else tip.Hide(form);
            };
            form.FormClosed += (_, _) => { tip.Dispose(); if (changed) notifySaved(); };
            Reload(settings);
            return form;
    }

    private sealed class ScheduleForm : Form
    {
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && CancelButton is not null)
            {
                CancelButton.PerformClick();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
