using PiloSync.Transport;
using PiloSync.Usb.LibUsb;

namespace PiloSync.Usb;

public static class UsbDevices
{
    public static IReadOnlyList<UsbDeviceInfo> Enumerate() => OperatingSystem.IsWindows()
        ? AceecaUsb.Enumerate() : new LibUsbEnumerator(new LibUsbApi()).Enumerate();

    public static IByteChannel Open(UsbDeviceInfo device, Action<string>? diagnostics,
        Action<UsbConnectionInfo>? connectionInfoReceived = null, CancellationToken cancellation = default, bool logIo = true) =>
        OperatingSystem.IsWindows() ? AceecaUsbConnection.Open(device, diagnostics, connectionInfoReceived, cancellation, logIo)
        : LibUsbConnection.Open(new LibUsbApi(), device, diagnostics, connectionInfoReceived, cancellation, logIo);

    public static void Describe(Action<string> log)
    {
        if (!OperatingSystem.IsWindows()) { new LibUsbEnumerator(new LibUsbApi()).Describe(log); return; }
        var candidates = UsbDriverDetection.Enumerate(out int total);
        log($"Palm candidates: {candidates.Count} / USB devices: {total}");
        foreach (var device in AceecaUsb.Enumerate()) log($"{device.Vid:X4}:{device.Pid:X4} {device.ModelName}");
    }
}
