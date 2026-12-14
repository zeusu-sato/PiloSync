using System.Runtime.InteropServices;
using System.Text;
using PiloSync.Core;
using PiloSync.Protocol;
using PiloSync.Serial;
using PiloSync.Usb;

namespace PiloSync.Cli;

public static class DiagCommand
{
    public static bool TryClaim(ref int claimed) => Interlocked.CompareExchange(ref claimed, 1, 0) == 0;
    public static void Timeout(ref int claimed, CancellationTokenSource stop)
    {
        if (Interlocked.CompareExchange(ref claimed, 2, 0) == 0) stop.Cancel();
    }

    public static int Run(string[] args)
    {
        int timeout = 120; string? output = null;
        for (int i = 1; i < args.Length; i++)
        {
            string option = args[i];
            if (option is not ("--timeout" or "--out") || ++i >= args.Length) throw new ArgumentException($"不正な引数：{option}");
            if (option == "--out") output = args[i];
            else if (!int.TryParse(args[i], out timeout) || timeout <= 0 || timeout > 86400) throw new ArgumentException("timeout は 1～86400 秒で指定してください");
        }
        output = Path.GetFullPath(output ?? DiagOutput.DefaultPath(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.CurrentDirectory, DateTime.Now));
        using var file = new StreamWriter(output, false, new UTF8Encoding(false)) { AutoFlush = true };
        var log = new DiagOutput(file, Console.Out, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        using var stop = new CancellationTokenSource();
        using var timer = new CancellationTokenSource(TimeSpan.FromSeconds(timeout));
        int claimed = 0;
        using var timerRegistration = timer.Token.Register(() => Timeout(ref claimed, stop));
        ConsoleCancelEventHandler cancel = (_, e) => { e.Cancel = true; stop.Cancel(); };
        Console.CancelKeyPress += cancel;
        string stage = "時間切れ", reason = "端末からの接続がありませんでした"; bool success = false;
        try
        {
            log.Write($"PiloSync {typeof(CommandLine).Assembly.GetName().Version}");
            log.Write($"OS: {RuntimeInformation.OSDescription}");
            log.Write($"OSArchitecture: {RuntimeInformation.OSArchitecture} / ProcessArchitecture: {RuntimeInformation.ProcessArchitecture}");
            log.Write($".NET: {RuntimeInformation.FrameworkDescription}");
            var registry = new PalmRegistry();
            string path = InitialSetup.Resolve(registry, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            log.Write($"データの保存先：{path}");
            bool exists = File.Exists(Path.Combine(path, "users.dat"));
            log.Write($"users.dat：{(exists ? "あり" : "なし")} / アカウント数：{(exists ? new AccountStore(path).Data.Users.Count : 0)}");
            try { log.Write("USB："); UsbDevices.Describe(log.Write); }
            catch (Exception ex) { stage = "USB 列挙"; reason = ex.Message; log.Write($"USB 列挙失敗：{ex.Message}"); }
            try { log.Write("シリアル："); foreach (var port in SerialPorts.List()) log.Write($"{port.Name} / {port.FriendlyName}"); }
            catch (Exception ex) { log.Write($"シリアル列挙失敗：{ex.Message}"); }
            log.Write($"Palm をクレードルに置いて HotSync ボタンを押してください（最大 {timeout} 秒待ちます）");
            void Session(PalmConnection connection, string name)
            {
                if (!TryClaim(ref claimed)) { connection.TryAbort(); return; }
                stage = "HotSync"; reason = "HotSync が完了しませんでした";
                try
                {
                    log.Write($"[{name}] 接続 ({connection.Protocol})");
                    HotSyncSession.Run(connection.Dlp, registry, log.Write, connection.TryAbort,
                        userKnown: log.SetUser, completed: (ok, why, _) => { success = ok; reason = why; }, connection: name);
                }
                catch (Exception ex) { reason = ex.Message; connection.TryAbort(); }
                finally { stop.Cancel(); }
            }
            void Failure(string where, string why) { if (Volatile.Read(ref claimed) == 0) { stage = where; reason = why; } }
            var serial = Task.Run(() => new SerialListener(log.Write, Session, 115200, log.Trace).Run(null, stop.Token));
            var usb = UsbListener.Run(Session, log.Write, 115200, stop.Token, log.Trace, () => { }, 4096, log.Write, Failure);
            try { Task.WhenAll(serial, usb).GetAwaiter().GetResult(); }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
            catch (Exception ex) { if (!stop.IsCancellationRequested) { stage = "USB 列挙"; reason = ex.Message; log.Write($"待ち受け失敗：{ex.Message}"); } }
            if (timer.IsCancellationRequested && Volatile.Read(ref claimed) != 1 && stage == "時間切れ") reason = $"{timeout} 秒以内に接続がありませんでした";
            else if (!timer.IsCancellationRequested && Volatile.Read(ref claimed) != 1 && stage == "時間切れ") reason = "待ち受けを中断しました";
        }
        catch (Exception ex) { stage = "HotSync"; reason = ex.Message; log.Write($"失敗：{ex.Message}"); }
        finally
        {
            stop.Cancel(); Console.CancelKeyPress -= cancel;
            log.FinishTrace();
            log.Write(DiagOutput.Result(success, stage, reason));
            log.Write($"このファイルを開発者に送ってください：{output}");
        }
        return success ? 0 : 1;
    }
}
