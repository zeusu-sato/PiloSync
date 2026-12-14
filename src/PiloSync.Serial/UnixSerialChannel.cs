using System.IO.Ports;
using PiloSync.Transport;

namespace PiloSync.Serial;

internal sealed class UnixSerialChannel : IByteChannel
{
    private readonly SerialPort port;
    public bool IsSerial => true;
    public string Name => port.PortName;

    public UnixSerialChannel(string name, Action? listening)
    {
        port = new SerialPort(name, 9600, Parity.None, 8, StopBits.One)
        {
            Handshake = Handshake.None, DtrEnable = true, RtsEnable = true, WriteTimeout = 5000
        };
        try { port.Open(); listening?.Invoke(); }
        catch { port.Dispose(); throw; }
    }

    public int Read(Span<byte> buffer, int timeoutMs)
    {
        if (buffer.IsEmpty) return 0;
        port.ReadTimeout = Math.Max(1, timeoutMs);
        byte[] bytes = new byte[buffer.Length];
        try { int count = port.Read(bytes, 0, bytes.Length); bytes.AsSpan(0, count).CopyTo(buffer); return count; }
        catch (TimeoutException) { return 0; }
    }

    public void Write(ReadOnlySpan<byte> data)
    {
        byte[] bytes = data.ToArray();
        port.Write(bytes, 0, bytes.Length);
    }

    public void SetBaudRate(int baud) => port.BaudRate = baud;
    public void Dispose() => port.Dispose();
}
