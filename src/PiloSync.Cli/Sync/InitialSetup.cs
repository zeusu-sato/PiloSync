using PiloSync.Core;

namespace PiloSync.Cli;

public static class InitialSetup
{
    public static string Resolve(IPalmRegistry registry, string localAppData) =>
        string.IsNullOrWhiteSpace(registry.DataPath) ? Path.Combine(AppFolder.Resolve(localAppData), "Palm OS Desktop") : registry.DataPath!;

    public static string Ensure(IPalmRegistry registry, string localAppData, Action<string> log)
    {
        string target = Path.Combine(AppFolder.Resolve(localAppData), "Palm OS Desktop");
        string path = Resolve(registry, localAppData);
        if (!string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(target)), StringComparison.OrdinalIgnoreCase)) return path;
        using var semaphore = new Mutex(false, AccountStore.SemaphoreName);
        bool acquired;
        try { acquired = semaphore.WaitOne(TimeSpan.FromSeconds(2)); } catch (AbandonedMutexException) { acquired = true; }
        if (!acquired) throw new TimeoutException("users.dat のセマフォを取得できませんでした。");
        try
        {
            path = Resolve(registry, localAppData);
            if (!string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(target)), StringComparison.OrdinalIgnoreCase)) return path;
            Directory.CreateDirectory(target);
            if (!File.Exists(Path.Combine(target, "users.dat"))) { new AccountStore(target).Save(); log($"初期設定を作成しました：{target}"); }
            if (string.IsNullOrWhiteSpace(registry.DataPath))
                try { registry.DataPath = target; } catch (Exception ex) { log($"警告：Core\\Path を設定できませんでした：{ex.Message}"); }
            return path;
        }
        finally { semaphore.ReleaseMutex(); }
    }
}
