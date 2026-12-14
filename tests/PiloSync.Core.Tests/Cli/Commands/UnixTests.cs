#if !WINDOWS
using PiloSync.Cli;
using PiloSync.Core;
using Xunit;

namespace PiloSync.Core.Tests;

public sealed class UnixTests
{
    [Fact]
    public void UnixPortsRequireCalloutDeviceNames()
    {
        Assert.True(CommandLine.ValidPort("/dev/cu.usbmodem123", false));
        Assert.True(CommandLine.ValidPort("/dev/cu.KeySerial1", false));
        Assert.False(CommandLine.ValidPort("COM3", false));
        Assert.False(CommandLine.ValidPort("/dev/cu.foo/bar", false));
    }

    [Fact]
    public void SettingsAndDataPathPersist()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            string path = Path.Combine(root, "PiloSync", "settings.json");
            var settings = new PalmRegistry(path);
            string data = InitialSetup.Ensure(settings, root, _ => { });
            uint id = PalmRegistryOperations.GetOrCreatePcId(settings);
            var reopened = new PalmRegistry(path);
            Assert.Equal(Path.Combine(AppFolder.Resolve(root), "Palm OS Desktop"), data);
            Assert.True(File.Exists(Path.Combine(data, "users.dat")));
            Assert.Equal(data, reopened.DataPath);
            Assert.Equal(id, reopened.PcId);
            Assert.Null(reopened.ReadInstallFlags(1));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
#endif
