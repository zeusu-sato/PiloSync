using System.Drawing;
using System.Windows.Forms;
using PiloSync.Cli;
using Xunit;

namespace PiloSync.Core.Tests;

public class ScheduleFormTests
{
    private static void RunSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { error = ex; } });
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join();
        if (error is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CloseAndCancelCloseFormAndNotifyOnlyAfterChange(bool change) => RunSta(() =>
    {
        string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(dir);
        try
        {
            int notifications = 0, closed = 0;
            using var form = TrayHost.CreateScheduleForm(Path.Combine(dir, "schedule.json"), ["Vx"], () => notifications++);
            form.Show();
            var close = Assert.IsType<Button>(form.CancelButton);
            var add = Assert.IsType<Button>(form.AcceptButton);
            Assert.NotSame(close, add);
            form.FormClosed += (_, _) => closed++;
            if (change) add.PerformClick();
            ((IButtonControl)form.CancelButton).PerformClick();
            Assert.Equal(1, closed);
            Assert.Equal(change ? 1 : 0, notifications);
        }
        finally { Directory.Delete(dir, true); }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EscapeClosesWithGridOrPickerFocused(bool pickerFocused) => RunSta(() =>
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "schedule.json");
        using var form = TrayHost.CreateScheduleForm(path, ["Vx"], () => { });
        form.Show();
        Control control = pickerFocused ? form.Controls.OfType<DateTimePicker>().Single() : form.Controls.OfType<DataGridView>().Single();
        form.ActiveControl = control;
        Assert.Same(control, form.ActiveControl);
        int closed = 0; form.FormClosed += (_, _) => closed++;
        var method = form.GetType().GetMethod("ProcessCmdKey", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        object[] args = [new Message(), Keys.Escape];
        Assert.True((bool)method.Invoke(form, args)!);
        Assert.Equal(1, closed);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyUserMessageOnlyAppearsWithoutAccounts(bool hasAccount) => RunSta(() =>
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "schedule.json");
        using var form = TrayHost.CreateScheduleForm(path, hasAccount ? ["Vx"] : [], () => { });
        form.Show();
        var labels = form.Controls.OfType<Label>().Where(label => label.ForeColor == SystemColors.GrayText).ToArray();
        Assert.Equal(hasAccount ? 0 : 1, labels.Length);
        if (!hasAccount) Assert.True(labels[0].Visible);
        Assert.Equal(hasAccount, form.Controls.OfType<DateTimePicker>().Single().Enabled);
        Assert.Equal(hasAccount, form.Controls.OfType<DataGridView>().Single().Enabled);
        Assert.Equal(hasAccount, ((Button)form.AcceptButton!).Enabled);
        form.Close();
    });
}
