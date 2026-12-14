using PiloSync.Usb;
using PiloSync.Usb.LibUsb;
using Xunit;

namespace PiloSync.Core.Tests.Usb;

public class LibUsbConnectionTests
{
    private sealed class Fake : ILibUsbApi
    {
        public ushort Vid = 0x0830;
        public byte[] Endpoints = [0x81, 1];
        public List<(byte Type, byte Request)> Requests = [];
        public Queue<(int Result, byte[] Data)> Controls = new();
        public Queue<(int Result, int Count)> Transfers = new();
        public List<byte[]> Writes = [];
        public List<uint> Timeouts = [];
        public int Closes, Releases;
        public string Version => "1";
        public string LoadSource => "test";
        public IReadOnlyList<LibUsbDevice> GetDevices() => [new(Vid, 1, 1, [2], 3,
            [new(1, [new(0, 0, Endpoints.Select(e => new LibUsbEndpoint(e, 2, 64)).ToArray())])])];
        public LibUsbHandle Open(LibUsbDevice device) => new();
        public void Close(LibUsbHandle handle) => Closes++;
        public int GetConfiguration(LibUsbHandle handle, out int configuration) { configuration = 1; return 0; }
        public int SetConfiguration(LibUsbHandle handle, int configuration) => 0;
        public int SetAutoDetachKernelDriver(LibUsbHandle handle, bool enabled) => 0;
        public int ClaimInterface(LibUsbHandle handle, int number) => 0;
        public int ReleaseInterface(LibUsbHandle handle, int number) { Releases++; return 0; }
        public int ControlTransfer(LibUsbHandle handle, byte type, byte request, ushort value, ushort index, byte[] data, ushort length, uint timeout)
        {
            Requests.Add((type, request));
            if (!Controls.TryDequeue(out var response)) return -1;
            response.Data.CopyTo(data, 0); return response.Result;
        }
        public int BulkTransfer(LibUsbHandle handle, byte endpoint, byte[] data, int length, out int transferred, uint timeout)
        {
            Timeouts.Add(timeout);
            if ((endpoint & 0x80) == 0) Writes.Add(data.ToArray());
            var response = Transfers.Dequeue(); transferred = response.Count; return response.Result;
        }
        public string ErrorName(int error) => error switch { -7 => "LIBUSB_ERROR_TIMEOUT", -4 => "LIBUSB_ERROR_NO_DEVICE", -9 => "LIBUSB_ERROR_PIPE", _ => error.ToString() };
        public LibUsbConnection Connect(Action<string>? log = null) => LibUsbConnection.Open(this,
            new UsbDeviceInfo("usb:1-2", Vid, 1, "test", "usb:1-2"), log, null, default, true);
    }
    private static byte[] Legacy(byte port = 1) => [1, 0, 2, port];
    private static byte[] Extended(byte endpoints = 0x11) => [1, 1, 0, 0, (byte)'c', (byte)'n', (byte)'y', (byte)'s', 1, endpoints, 0, 0];

    [Fact]
    public void PalmFallsBackToLegacy()
    {
        var api = new Fake(); api.Controls.Enqueue((-1, [])); api.Controls.Enqueue((4, Legacy()));
        using var connection = api.Connect();
        Assert.Equal(new byte[] { 4, 3 }, api.Requests.Select(r => r.Request));
    }
    [Fact]
    public void HandspringRequestsExtraInfo()
    {
        var api = new Fake { Vid = 0x082D }; api.Controls.Enqueue((4, Legacy())); api.Controls.Enqueue((2, [0, 0]));
        using var connection = api.Connect();
        Assert.Equal(new byte[] { 3, 1 }, api.Requests.Select(r => r.Request));
    }
    [Fact]
    public void PipeRetriesDeviceRecipient()
    {
        var api = new Fake(); api.Controls.Enqueue((-9, [])); api.Controls.Enqueue((12, Extended()));
        using var connection = api.Connect();
        Assert.Equal(new byte[] { 0xC2, 0xC0 }, api.Requests.Select(r => r.Type));
    }
    [Fact]
    public void SelectsReportedEndpointsAndFallsBackToOnlyPair()
    {
        var lines = new List<string>(); var api = new Fake { Endpoints = [0x82, 2, 0x83, 3] };
        api.Controls.Enqueue((12, Extended(0x22)));
        using (api.Connect(lines.Add)) Assert.Contains(lines, line => line.Contains("IN=0x82 OUT=0x02: connection info"));
        lines.Clear(); api.Endpoints = [0x83, 3]; api.Controls.Enqueue((12, Extended(0x22)));
        using (api.Connect(lines.Add)) Assert.Contains(lines, line => line.Contains("IN=0x83 OUT=0x03: only bulk pair"));
    }
    [Fact]
    public void FailedInfoUsesOnlyPairButRejectsAmbiguousEndpoints()
    {
        var api = new Fake(); using (api.Connect()) { }
        api.Endpoints = [0x81, 1, 0x82, 2];
        Assert.Throws<UsbOpenException>(() => api.Connect());
    }
    [Fact]
    public void NonHotSyncInfoIsRejectedEvenWhenOnePairExists()
    {
        var api = new Fake(); api.Controls.Enqueue((-1, [])); api.Controls.Enqueue((4, [1, 0, 1, 1]));
        Assert.True(Assert.Throws<UsbOpenException>(() => api.Connect()).IsNonHotSync);
        Assert.Equal(1, api.Closes);
        Assert.Equal(1, api.Releases);
    }
    [Fact]
    public void TimeoutAndDisconnectAreDistinct()
    {
        var api = new Fake(); using var connection = api.Connect();
        api.Transfers.Enqueue((-7, 0)); Assert.Equal(0, connection.Read(new byte[1], 0));
        api.Transfers.Enqueue((-4, 0)); Assert.Contains("NO_DEVICE", Assert.Throws<IOException>(() => connection.Read(new byte[1], 0)).Message);
    }
    [Fact]
    public void ReadUsesAtMostOneSecondPerTransfer()
    {
        var api = new Fake(); using var connection = api.Connect();
        api.Transfers.Enqueue((0, 0)); connection.Read(new byte[1], 5000);
        Assert.Equal(1000u, Assert.Single(api.Timeouts));
    }
    [Fact]
    public void PartialWritesContinueAndDisposeIsIdempotent()
    {
        var api = new Fake(); var connection = api.Connect();
        api.Transfers.Enqueue((0, 2)); api.Transfers.Enqueue((0, 1)); connection.Write([1, 2, 3]);
        Assert.Equal(new byte[] { 3 }, api.Writes[1]);
        connection.Dispose(); connection.Dispose(); Assert.Equal(1, api.Closes); Assert.Equal(1, api.Releases);
    }
    [Fact]
    public void LargeWriteUsesBoundedChunks()
    {
        var api = new Fake(); using var connection = api.Connect();
        foreach (int n in new[] { 4096, 4096, 4096, 3908 }) api.Transfers.Enqueue((0, n));
        connection.Write(new byte[16196]);
        Assert.Equal(new[] { 4096, 4096, 4096, 3908 }, api.Writes.Select(x => x.Length));
        Assert.All(api.Timeouts, n => Assert.InRange(n, 1u, 5000u));
    }
    [Fact]
    public void WriteTimeoutIncludesPartialTransfer()
    {
        var api = new Fake(); using var connection = api.Connect();
        api.Transfers.Enqueue((0, 4096)); api.Transfers.Enqueue((-7, 123));
        Assert.Contains("4219/16196 bytes sent", Assert.Throws<IOException>(() => connection.Write(new byte[16196])).Message);
    }
    [Fact]
    public void WriteCalculationsBoundChunksAndDeadline()
    {
        Assert.Equal(4096, UsbByteChannel.WriteChunkLength(16196));
        Assert.Equal(3908, UsbByteChannel.WriteChunkLength(3908));
        Assert.Equal(5000, UsbByteChannel.WriteTimeout(0));
        Assert.Equal(5000, UsbByteChannel.WriteTimeout(10000));
        Assert.Equal(1, UsbByteChannel.WriteTimeout(14999));
        Assert.Equal(0, UsbByteChannel.WriteTimeout(15000));
        Assert.Equal("8192/16196 bytes sent", UsbByteChannel.WriteProgress(8192, 16196));
    }
}
