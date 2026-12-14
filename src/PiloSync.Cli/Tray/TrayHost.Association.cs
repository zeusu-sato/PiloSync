using System.Windows.Forms;
using Microsoft.Win32;

namespace PiloSync.Cli;

public static partial class TrayHost
{
    private static void AddAssociationItems(ContextMenuStrip menu)
    {
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.SendTo);
        var sendTo = new ToolStripMenuItem(); menu.Items.Add(sendTo);
        menu.Opening += (_, _) => { try { sendTo.Text = SendToShortcut.Exists(AppContext.BaseDirectory, folder) ? Strings.Tray.MenuSendToRemove : Strings.Tray.MenuSendTo; } catch (Exception ex) { Log(ex.ToString()); } };
        sendTo.Click += (_, _) => { try { if (SendToShortcut.Exists(AppContext.BaseDirectory, folder)) { SendToShortcut.Remove(AppContext.BaseDirectory, folder); Notify(Strings.Tray.SendToTitle, Strings.Tray.SendToRemoved); } else { SendToShortcut.Create(); Notify(Strings.Tray.SendToTitle, Strings.Tray.SendToAdded); } } catch (Exception ex) { Log(ex.ToString()); Notify(Strings.Tray.SendToFailed, ex.Message); } };
        var addAssociation = new ToolStripMenuItem(Strings.Tray.MenuAssocAdd);
        var removeAssociation = new ToolStripMenuItem(Strings.Tray.MenuAssocRemove);
        menu.Items.Add(addAssociation); menu.Items.Add(removeAssociation);
        menu.Opening += (_, _) =>
        {
            try
            {
                using var root = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Classes");
                bool registered = root is not null && new PalmFileRegistration(root).IsRegistered();
                addAssociation.Visible = !registered; removeAssociation.Visible = registered;
            }
            catch (Exception ex) { Log(ex.ToString()); Notify("PiloSync", ex.Message); }
        };
        addAssociation.Click += (_, _) =>
        {
            try
            {
                string executable = Path.Combine(AppContext.BaseDirectory, "PiloSync.exe");
                if (!File.Exists(executable)) throw new FileNotFoundException(Strings.Tray.ExeNotFound, executable);
                using var root = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Classes", true) ?? throw new InvalidOperationException(Strings.Tray.RegistryOpenFailed);
                new PalmFileRegistration(root).Register(executable); PalmFileRegistration.NotifyChanged();
                MessageBox.Show(Strings.Tray.AssocRegistered, "PiloSync", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { Log(ex.ToString()); Notify(Strings.Tray.AssocRegisterFailed, ex.Message); }
        };
        removeAssociation.Click += (_, _) =>
        {
            try
            {
                using var root = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Classes", true) ?? throw new InvalidOperationException(Strings.Tray.RegistryOpenFailed);
                new PalmFileRegistration(root).Unregister(); PalmFileRegistration.NotifyChanged();
                Notify("PiloSync", Strings.Tray.AssocRemoved);
            }
            catch (Exception ex) { Log(ex.ToString()); Notify(Strings.Tray.AssocRemoveFailed, ex.Message); }
        };
    }
}
