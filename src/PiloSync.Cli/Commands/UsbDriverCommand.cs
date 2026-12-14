using System.Diagnostics;
using System.Text;
using PiloSync.Cli.UsbDriver;

namespace PiloSync.Cli;

public static class UsbDriverCommand
{
    public static int Run(string[] args)
    {
        if (args.Length != 1) throw new ArgumentException("不明な引数があります");
        if (UsbDriverInstaller.IsInstalled()) return 0;
        Directory.CreateDirectory(TrayHost.LogDirectory);
        string path = Path.Combine(TrayHost.LogDirectory, $"PiloSync-{DateTime.Now:yyyyMMdd}.log");
        void Log(string line) { Console.WriteLine(line); File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}", new UTF8Encoding(false)); }
        var result = new UsbDriverInstaller().InstallAsync(Log).GetAwaiter().GetResult();
        if (result is UsbDriverResult.DownloadFailed or UsbDriverResult.InstallFailed)
        {
            try { Process.Start(new ProcessStartInfo(UsbDriverInstaller.GuideUrl) { UseShellExecute = true }); }
            catch (Exception ex) { Log($"案内ページを開けませんでした: {ex.Message}"); }
            return 1;
        }
        return 0;
    }
}
