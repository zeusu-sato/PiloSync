using PiloSync.Usb;
using Xunit;

namespace PiloSync.Core.Tests.Usb;

public class UsbDriverDetectionTests
{
    [Theory]
    [InlineData(0x0830, 28, "", true)]
    [InlineData(0x082D, 1, "other", true)]
    [InlineData(0x0830, 0, "", true)]
    [InlineData(0x0830, 28, "aceecausbdx64", false)]
    [InlineData(0x0830, 39, "", false)]
    [InlineData(0x0830, 52, "other", false)]
    [InlineData(0x0830, 0, "other", false)]
    [InlineData(0x1234, 28, "", false)]
    public void MissingUsesVendorProblemAndService(int vid, uint problem, string service, bool expected)
    {
        var device = new UsbDriverDevice((ushort)vid, 1, "USB\\device", problem, service);
        Assert.Equal(expected, UsbDriverDetection.Missing([device]).Count == 1);
    }
    [Theory]
    [InlineData(0x0830, 39, "AceecaUSBDx64", true, true)]
    [InlineData(0x082D, 52, "other", true, true)]
    [InlineData(0x0830, 39, "driver", false, false)]
    [InlineData(0x0830, 28, "driver", true, false)]
    [InlineData(0x0830, 39, "", true, true)]
    [InlineData(0x1234, 52, "driver", true, false)]
    public void BlockedRequiresVendorProblemServiceAndMemoryIntegrity(int vid, uint problem, string service, bool enabled, bool expected)
    {
        var device = new UsbDriverDevice((ushort)vid, 1, "id", problem, service);
        Assert.Equal(expected, UsbDriverDetection.Blocked([device], enabled).Count == 1);
    }
}
