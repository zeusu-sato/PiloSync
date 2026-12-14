using PiloSync.Usb.LibUsb;
using Xunit;

namespace PiloSync.Core.Tests.Usb;

public class LibUsbEnumeratorTests
{
    private sealed class FakeApi : ILibUsbApi
    {
        public IReadOnlyList<LibUsbDevice> GetDevices() => new LibUsbDevice[]
        {
            new(0x0830, 0x0061, 2, new byte[] { 3, 4 }, 5, []),
            new(0x082D, 0x0100, 1, new byte[] { 7 }, 6, []),
            new(0x1234, 0x5678, 3, new byte[] { 1 }, 7, [])
        };
        public string Version => "1.0.27";
        public string LoadSource => "Homebrew(/opt/homebrew)";
        public LibUsbHandle Open(LibUsbDevice device) => throw new NotImplementedException();
        public void Close(LibUsbHandle handle) => throw new NotImplementedException();
        public int SetConfiguration(LibUsbHandle handle, int configuration) => throw new NotImplementedException();
        public int GetConfiguration(LibUsbHandle handle, out int configuration) => throw new NotImplementedException();
        public int SetAutoDetachKernelDriver(LibUsbHandle handle, bool enabled) => throw new NotImplementedException();
        public int ClaimInterface(LibUsbHandle handle, int number) => throw new NotImplementedException();
        public int ReleaseInterface(LibUsbHandle handle, int number) => throw new NotImplementedException();
        public int ControlTransfer(LibUsbHandle handle, byte requestType, byte request, ushort value, ushort index, byte[] data, ushort length, uint timeout) => throw new NotImplementedException();
        public int BulkTransfer(LibUsbHandle handle, byte endpoint, byte[] data, int length, out int transferred, uint timeout) => throw new NotImplementedException();
        public string ErrorName(int error) => throw new NotImplementedException();
    }
    [Fact]
    public void EnumerateSelectsPalmAndUsesPortPaths()
    {
        var devices = new LibUsbEnumerator(new FakeApi()).Enumerate();
        Assert.Equal(2, devices.Count);
        Assert.Equal("usb:2-3.4", devices[0].DevicePath);
        Assert.Equal(devices[0].DevicePath, devices[0].InstanceId);
        Assert.Equal("usb:1-7", devices[1].DevicePath);
        Assert.Equal((ushort)0x082D, devices[1].Vid);
        Assert.Contains("Z22", devices[0].ModelName);
    }
    [Fact]
    public void DescribeListsAllDevicesAndMarksCandidatesWithoutLibraryPath()
    {
        var lines = new List<string>();
        new LibUsbEnumerator(new FakeApi()).Describe(lines.Add);
        Assert.Equal(new[] { "libusb: Homebrew(/opt/homebrew), 1.0.27", "Palm candidates: 2 / USB devices: 3", "0830:0061 usb:2-3.4 *", "082D:0100 usb:1-7 *", "1234:5678 usb:3-1" }, lines);
        Assert.DoesNotContain(lines, line => line.Contains(".dylib") || line.Contains(".so"));
    }
}
