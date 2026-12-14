namespace PiloSync.Usb;

public sealed record UsbDeviceInfo(string DevicePath, ushort Vid, ushort Pid, string ModelName, string InstanceId);

public static class UsbModels
{
    public static string GuessModel(ushort vid, ushort pid) => (vid, pid) switch
    {
        (0x082D, 0x0100) => "Visor Deluxe / Platinum / Prism (推定)",
        (0x0830, 0x0003) => "m515 (対象機種内の推定)",
        (0x0830, 0x0050) => "m130 (対象機種内の推定)",
        (0x0830, 0x0060) => "Tungsten C (対象機種内の推定)",
        (0x0830, 0x0061) => "Z22 (対象機種内の推定)",
        _ => "Palm / Handspring (機種未確定)"
    };
}
