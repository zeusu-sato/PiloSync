using System.Diagnostics;
using System.Text;
using System.Windows.Forms;
using PiloSync.Cli.UsbDriver;

namespace PiloSync.Cli;

public static class UsbDriverCommand
{
    public static bool ParseSetup(string[] args) => args.Length switch
    {
        1 when args[0] == "install-usb-driver" => false,
        2 when args[0] == "install-usb-driver" && args[1] == "--setup" => true,
        _ => throw new ArgumentException("不明な引数があります")
    };

    public static string SetupMessage(UsbDriverResult result) => result switch
    {
        UsbDriverResult.Installed => Strings.Setup.UsbInstalled,
        UsbDriverResult.Cancelled => Strings.Setup.UsbCancelled,
        UsbDriverResult.DownloadFailed or UsbDriverResult.InstallFailed => Strings.Setup.UsbFailed,
        _ => throw new ArgumentOutOfRangeException(nameof(result))
    };

    private static void ShowSetupResult(UsbDriverResult result)
    {
        using var owner = new Form { TopMost = true, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new(-32000, -32000), Size = new(1, 1) };
        owner.Show();
        MessageBox.Show(owner, SetupMessage(result), Strings.Setup.UsbTitle, MessageBoxButtons.OK,
            result is UsbDriverResult.DownloadFailed or UsbDriverResult.InstallFailed ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
    }

    public static int Run(string[] args)
    {
        bool setup = ParseSetup(args);
        string path = Path.Combine(TrayHost.LogDirectory, $"PiloSync-{DateTime.Now:yyyyMMdd}.log");
        void Log(string line) { Console.WriteLine(line); File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}", new UTF8Encoding(false)); }
        UsbDriverResult result;
        try
        {
            if (UsbDriverInstaller.IsInstalled()) { if (setup) ShowSetupResult(UsbDriverResult.Installed); return 0; }
            Directory.CreateDirectory(TrayHost.LogDirectory);
            result = new UsbDriverInstaller().InstallAsync(Log).GetAwaiter().GetResult();
        }
        catch (Exception ex) when (setup) { Console.WriteLine(ex); result = UsbDriverResult.InstallFailed; }
        if (setup) ShowSetupResult(result);
        if (result is UsbDriverResult.DownloadFailed or UsbDriverResult.InstallFailed)
        {
            try { Process.Start(new ProcessStartInfo(UsbDriverInstaller.GuideUrl) { UseShellExecute = true }); }
            catch (Exception ex) { if (setup) Console.WriteLine(ex); else Log($"案内ページを開けませんでした: {ex.Message}"); }
            return 1;
        }
        return 0;
    }
}
