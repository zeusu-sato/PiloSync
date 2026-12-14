using System.Security.Cryptography;

namespace PiloSync.Cli;

public sealed record MigrationRecord(string PreviousPath, string NewPath, DateTimeOffset MigratedAt);
public interface IPalmRegistry
{
    string? DataPath { get; set; }
    uint? ReadInstallFlags(uint userId);
    void WriteInstallFlags(uint userId, uint flags);
    uint? StockPcId { get; }
    uint? PcId { get; set; }
    MigrationRecord? Migration { get; set; }
}

public static class PalmRegistryOperations
{
    public static uint GetOrCreatePcId(IPalmRegistry reg)
    {
        if (reg.StockPcId is uint stock && stock != 0) return stock;
        using var gate = new Mutex(false, PiloSync.Core.AccountStore.SemaphoreName);
        bool acquired;
        try { acquired = gate.WaitOne(TimeSpan.FromSeconds(2)); } catch (AbandonedMutexException) { acquired = true; }
        if (!acquired) throw new TimeoutException("PcId の保存ロックを取得できませんでした。");
        try
        {
            if (reg.PcId is uint existing && existing != 0) return existing;
            uint id;
            do { id = BitConverter.ToUInt32(RandomNumberGenerator.GetBytes(4)); } while (id == 0);
            reg.PcId = id;
            return id;
        }
        finally { gate.ReleaseMutex(); }
    }

    public static void CompleteInstall(IPalmRegistry reg, uint userId, string installFolder)
    {
        // Enumerating a missing/inaccessible folder must fail rather than clear a pending flag.
        if (Directory.EnumerateFiles(installFolder).Any(IsInstallFile)) return;
        if (reg.ReadInstallFlags(userId) is uint flags) reg.WriteInstallFlags(userId, flags & ~1u);
    }
    public static bool IsInstallFile(string path) => Path.GetExtension(path).ToLowerInvariant() is ".prc" or ".pdb" or ".pqa";
}
