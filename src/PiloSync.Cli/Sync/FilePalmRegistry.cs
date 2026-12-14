using System.Text.Json;
using PiloSync.Core;

namespace PiloSync.Cli;

public sealed class PalmRegistry : IPalmRegistry
{
    private readonly string path;
    public PalmRegistry() : this(Path.Combine(AppFolder.Current, "settings.json")) { }
    public PalmRegistry(string path) => this.path = path;
    private sealed record Settings(string? DataPath, uint? PcId, MigrationRecord? Migration);
    private Settings Read() => File.Exists(path) ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)) ?? new(null, null, null) : new(null, null, null);
    private void Write(Settings value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllText(temporary, JsonSerializer.Serialize(value)); File.Move(temporary, path, true); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    public string? DataPath { get => Read().DataPath; set { ArgumentException.ThrowIfNullOrWhiteSpace(value); Write(Read() with { DataPath = value }); } }
    public uint? PcId { get => Read().PcId; set { if (value is null or 0) throw new ArgumentException("PcId must be nonzero."); Write(Read() with { PcId = value }); } }
    public MigrationRecord? Migration { get => Read().Migration; set => Write(Read() with { Migration = value }); }
    public uint? StockPcId => null;
    // The stock Windows installer and its registry flags do not exist on Unix.
    public uint? ReadInstallFlags(uint userId) => null;
    public void WriteInstallFlags(uint userId, uint flags) { }
}
