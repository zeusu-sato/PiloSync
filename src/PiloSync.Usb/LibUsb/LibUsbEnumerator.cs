namespace PiloSync.Usb.LibUsb;

public sealed class LibUsbEnumerator(ILibUsbApi api)
{
    private static bool IsPalm(LibUsbDevice device) => device.Vid is 0x0830 or 0x082D;
    private static string Path(LibUsbDevice device) => $"usb:{device.Bus}-{string.Join(".", device.Ports)}";
    public IReadOnlyList<UsbDeviceInfo> Enumerate() => api.GetDevices().Where(IsPalm)
        .Select(device => new UsbDeviceInfo(Path(device), device.Vid, device.Pid,
            UsbModels.GuessModel(device.Vid, device.Pid), Path(device))).ToArray();
    public void Describe(Action<string> log)
    {
        log($"libusb: {api.LoadSource}, {api.Version}");
        var devices = api.GetDevices();
        log($"Palm candidates: {devices.Count(IsPalm)} / USB devices: {devices.Count}");
        foreach (var device in devices)
            log($"{device.Vid:X4}:{device.Pid:X4} {Path(device)}{(IsPalm(device) ? " *" : "")}");
    }
}
