using PiloSync.Transport;

namespace PiloSync.Usb.LibUsb;

public sealed class LibUsbConnection : IByteChannel
{
    private readonly ILibUsbApi api;
    private readonly LibUsbHandle handle;
    private readonly Action<string>? log;
    private readonly object gate = new();
    private int disposed;
    private bool claimed;
    private byte input, output;
    public string Name { get; }
    public bool IsSerial => false;

    private LibUsbConnection(ILibUsbApi api, LibUsbHandle handle, UsbDeviceInfo device, Action<string>? log)
    { this.api = api; this.handle = handle; this.log = log; Name = $"USB {device.ModelName} [{device.DevicePath}]"; }

    public static LibUsbConnection Open(ILibUsbApi api, UsbDeviceInfo device, Action<string>? diagnostics,
        Action<UsbConnectionInfo>? connectionInfoReceived, CancellationToken cancellation, bool logIo)
    {
        cancellation.ThrowIfCancellationRequested();
        diagnostics?.Invoke($"libusb: {api.LoadSource}, {api.Version}");
        var found = api.GetDevices().FirstOrDefault(d => $"usb:{d.Bus}-{string.Join(".", d.Ports)}" == device.DevicePath && d.Vid == device.Vid && d.Pid == device.Pid)
            ?? throw new UsbOpenException("enumerate", new IOException("USB device no longer available"));
        diagnostics?.Invoke($"{found.Vid:X4}:{found.Pid:X4} {device.DevicePath}");
        foreach (var config in found.Configurations)
        {
            diagnostics?.Invoke($"configuration {config.Number}");
            foreach (var iface in config.Interfaces)
                foreach (var ep in iface.Endpoints)
                    diagnostics?.Invoke($"interface {iface.Number} alt {iface.AlternateSetting}: endpoint 0x{ep.Address:X2} attributes 0x{ep.Attributes:X2} max packet {ep.MaxPacketSize}");
        }
        cancellation.ThrowIfCancellationRequested();
        LibUsbHandle handle;
        try { handle = api.Open(found); }
        catch (IOException ex) { throw new UsbOpenException("open", ex); }
        var connection = new LibUsbConnection(api, handle, device, logIo ? diagnostics : null);
        try
        {
            cancellation.ThrowIfCancellationRequested();
            int result = api.GetConfiguration(handle, out int number);
            diagnostics?.Invoke($"get_configuration: {api.ErrorName(result)}, {number}");
            Check(api, result, "get_configuration");
            if (number == 0)
            {
                cancellation.ThrowIfCancellationRequested();
                result = api.SetConfiguration(handle, 1);
                diagnostics?.Invoke($"set_configuration(1): {api.ErrorName(result)}");
                Check(api, result, "set_configuration"); number = 1;
            }
            if (OperatingSystem.IsLinux())
            {
                cancellation.ThrowIfCancellationRequested();
                result = api.SetAutoDetachKernelDriver(handle, true);
                diagnostics?.Invoke($"auto_detach: {api.ErrorName(result)}");
                Check(api, result, "auto_detach");
            }
            cancellation.ThrowIfCancellationRequested();
            result = api.ClaimInterface(handle, 0);
            diagnostics?.Invoke($"claim_interface(0): {api.ErrorName(result)}");
            Check(api, result, "claim_interface"); connection.claimed = true;
            UsbConnectionInfo? info = null;
            byte first = found.Vid == 0x082D ? (byte)3 : (byte)4;
            foreach (byte request in new[] { first, (byte)(first == 3 ? 4 : 3) })
            {
                var bytes = Request(api, handle, request, (ushort)(request == 3 ? 18 : 20), diagnostics, cancellation);
                if (bytes is null) continue;
                try { info = new UsbConnectionInfo(request == 3 ? 0x222424u : 0x222000u, bytes); }
                catch (IOException ex) { diagnostics?.Invoke($"connection info: {ex.Message}"); continue; }
                cancellation.ThrowIfCancellationRequested();
                connectionInfoReceived?.Invoke(info);
                if (found.Vid == 0x082D && request == 3) Request(api, handle, 1, 2, diagnostics, cancellation);
                break;
            }
            cancellation.ThrowIfCancellationRequested();
            var endpoints = found.Configurations.Where(c => c.Number == number).SelectMany(c => c.Interfaces)
                .Where(i => i.Number == 0 && i.AlternateSetting == 0).SelectMany(i => i.Endpoints)
                .Where(e => (e.Attributes & 3) == 2).Select(e => e.Address).Distinct().ToArray();
            var ins = endpoints.Where(e => (e & 0x80) != 0).ToArray();
            var outs = endpoints.Where(e => (e & 0x80) == 0).ToArray();
            if (info is not null)
            {
                var port = info.HotSyncPort();
                byte i = (byte)(0x80 | port.InEndpoint), o = (byte)port.OutEndpoint;
                if (ins.Contains(i) && outs.Contains(o)) { connection.input = i; connection.output = o; diagnostics?.Invoke($"endpoints IN=0x{i:X2} OUT=0x{o:X2}: connection info"); return connection; }
            }
            if (ins.Length == 1 && outs.Length == 1)
            {
                connection.input = ins[0]; connection.output = outs[0];
                diagnostics?.Invoke($"endpoints IN=0x{ins[0]:X2} OUT=0x{outs[0]:X2}: only bulk pair"); return connection;
            }
            throw new UsbOpenException("endpoints", new IOException("No matching bulk endpoint pair"));
        }
        catch { connection.Dispose(); throw; }
    }

    private static void Check(ILibUsbApi api, int result, string stage)
    { if (result < 0) throw new UsbOpenException(stage, new IOException(api.ErrorName(result))); }

    private static byte[]? Request(ILibUsbApi api, LibUsbHandle handle, byte request, ushort length, Action<string>? log, CancellationToken cancellation)
    {
        var data = new byte[length];
        foreach (byte type in new byte[] { 0xC2, 0xC0 })
        {
            cancellation.ThrowIfCancellationRequested();
            int result = api.ControlTransfer(handle, type, request, 0, 0, data, length, 5000);
            log?.Invoke($"vendor type=0x{type:X2} request=0x{request:X2}: {(result < 0 ? api.ErrorName(result) : $"{result} bytes")} raw={(result > 0 && result <= data.Length ? Convert.ToHexString(data.AsSpan(0, result)) : "")}");
            if (result >= 0 && result <= data.Length) return data[..result];
            if (result != -9) break;
        }
        return null;
    }

    public int Read(Span<byte> buffer, int timeoutMs)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(timeoutMs);
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
            if (buffer.IsEmpty) return 0;
            var data = new byte[buffer.Length];
            long deadline = Environment.TickCount64 + timeoutMs;
            int result, count;
            do
            {
                ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
                uint slice = (uint)Math.Clamp(deadline - Environment.TickCount64, 1, 1000);
                result = api.BulkTransfer(handle, input, data, data.Length, out count, slice);
            } while (result == -7 && count == 0 && Environment.TickCount64 < deadline);
            log?.Invoke($"bulk IN: {api.ErrorName(result)} bytes={count}");
            if (result < 0 && !(result == -7 && count == 0)) throw new IOException(api.ErrorName(result));
            data.AsSpan(0, count).CopyTo(buffer); return count;
        }
    }
    public void Write(ReadOnlySpan<byte> data)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
            long started = Environment.TickCount64;
            int sent = 0, total = data.Length;
            while (sent < total)
            {
                ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
                int timeout = UsbByteChannel.WriteTimeout(Environment.TickCount64 - started);
                if (timeout == 0) throw new IOException($"LIBUSB_ERROR_TIMEOUT: {UsbByteChannel.WriteProgress(sent, total)}");
                var bytes = data.Slice(sent, UsbByteChannel.WriteChunkLength(total - sent)).ToArray();
                int result = api.BulkTransfer(handle, output, bytes, bytes.Length, out int count, (uint)timeout);
                log?.Invoke($"bulk OUT: {api.ErrorName(result)} bytes={count}");
                if (count < 0 || count > bytes.Length) throw new IOException("invalid bulk write count");
                sent += count;
                if (result == -7) throw new IOException($"{api.ErrorName(result)}: {UsbByteChannel.WriteProgress(sent, total)}");
                if (result < 0) throw new IOException(api.ErrorName(result));
                if (count == 0) throw new IOException("bulk write made no progress");
            }
        }
    }
    public void SetBaudRate(int baud) => ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        lock (gate) { if (claimed) api.ReleaseInterface(handle, 0); api.Close(handle); }
    }
}
