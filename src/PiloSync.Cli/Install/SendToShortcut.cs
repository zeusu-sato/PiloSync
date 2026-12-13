using System.Runtime.InteropServices;

namespace PiloSync.Cli;

public static class SendToShortcut
{
    public static (string Target, string Shortcut) Paths(string executableFolder, string sendToFolder) =>
        (Path.Combine(executableFolder, "PiloSync.exe"), Path.Combine(sendToFolder, Strings.Setup.SendToName + ".lnk"));
    public static string Create() => Create(AppContext.BaseDirectory, Environment.GetFolderPath(Environment.SpecialFolder.SendTo));
    public static string Create(string executableFolder, string sendToFolder)
    {
        var (target, shortcut) = Paths(executableFolder, sendToFolder);
        if (!File.Exists(target)) throw new FileNotFoundException(Strings.Setup.SendToNoLauncher, target);
        object? shell = null, link = null;
        try
        {
            shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException(Strings.Setup.SendToNoShell));
            dynamic automation = shell!;
            foreach (string name in new[] { "PiloSync（Palm にインストール）", "PiloSync で Palm にインストール", "PiloSync - Install to Palm" })
            {
                string old = Path.Combine(Path.GetDirectoryName(shortcut)!, name + ".lnk");
                if (!File.Exists(old)) continue;
                object existing = automation.CreateShortcut(old);
                try
                {
                    string destination = ((dynamic)existing).TargetPath;
                    if (string.Equals(Path.GetFullPath(destination), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) File.Delete(old);
                    else if (string.Equals(old, shortcut, StringComparison.OrdinalIgnoreCase)) throw new IOException("The shortcut already exists and points to another application.");
                }
                finally { Marshal.FinalReleaseComObject(existing); }
            }
            link = automation.CreateShortcut(shortcut); dynamic item = link;
            item.TargetPath = target; item.WorkingDirectory = Path.GetDirectoryName(target); item.IconLocation = target + ",0"; item.Description = Strings.Setup.SendToDescription; item.Save();
            return shortcut;
        }
        finally { if (link is not null) Marshal.FinalReleaseComObject(link); if (shell is not null) Marshal.FinalReleaseComObject(shell); }
    }
}
