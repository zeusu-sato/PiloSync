using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace PiloSync.Usb;

public sealed record UsbDriverDevice(ushort Vid, ushort Pid, string InstanceId, uint ProblemCode, string Service);

public static class UsbDriverDetection
{
    public static IReadOnlyList<UsbDriverDevice> Missing(IEnumerable<UsbDriverDevice> devices) =>
        devices.Where(d => d.Vid is 0x0830 or 0x082D &&
            !d.Service.Equals("AceecaUSBDx64", StringComparison.OrdinalIgnoreCase) &&
            (d.ProblemCode is 1 or 28 || (d.ProblemCode == 0 && string.IsNullOrWhiteSpace(d.Service)))).ToArray();

    public static IReadOnlyList<UsbDriverDevice> Blocked(IEnumerable<UsbDriverDevice> devices, bool memoryIntegrity) =>
        memoryIntegrity ? devices.Where(d => d.Vid is 0x0830 or 0x082D &&
            d.ProblemCode is 39 or 52).ToArray() : [];

    public static bool MemoryIntegrityEnabled() =>
        OperatingSystem.IsWindows() && Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", 0) is int value && value == 1;

    public static IReadOnlyList<UsbDriverDevice> Enumerate() => Enumerate(out _);

    public static IReadOnlyList<UsbDriverDevice> Enumerate(out int total)
    {
        total = 0;
        var devices = new List<UsbDriverDevice>();
        IntPtr set = Native.SetupDiGetClassDevsAll(IntPtr.Zero, "USB", IntPtr.Zero, 0x6);
        if (set == new IntPtr(-1)) throw Native.Error("SetupDiGetClassDevs", Marshal.GetLastWin32Error());
        try
        {
            for (uint index = 0; ; index++)
            {
                var info = new Native.DevInfo { Size = Marshal.SizeOf<Native.DevInfo>() };
                if (!Native.SetupDiEnumDeviceInfo(set, index, ref info))
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error == 259) break;
                    throw Native.Error("SetupDiEnumDeviceInfo", error);
                }
                total++;
                var id = new StringBuilder(1024);
                if (!Native.SetupDiGetDeviceInstanceIdW(set, ref info, id, id.Capacity, out _))
                    throw Native.Error("SetupDiGetDeviceInstanceId", Marshal.GetLastWin32Error());
                string hardwareIds = Property(set, ref info, 1);
                var match = Regex.Match(hardwareIds + "\0" + id, @"VID_(0830|082D)(?:[^\0]*?PID_([0-9A-F]{4}))?", RegexOptions.IgnoreCase);
                if (!match.Success) continue;
                uint result = Native.CM_Get_DevNode_Status(out _, out uint problem, info.DevInst, 0);
                if (result != 0) throw new IOException($"CM_Get_DevNode_Status: CONFIGRET={result}");
                ushort pid = match.Groups[2].Success ? Convert.ToUInt16(match.Groups[2].Value, 16) : (ushort)0;
                devices.Add(new(Convert.ToUInt16(match.Groups[1].Value, 16), pid, id.ToString(), problem, Property(set, ref info, 4)));
            }
        }
        finally { Native.SetupDiDestroyDeviceInfoList(set); }
        return devices;
    }

    private static string Property(IntPtr set, ref Native.DevInfo info, uint property)
    {
        if (!Native.SetupDiGetDeviceRegistryPropertyW(set, ref info, property, out _, null, 0, out uint needed))
        {
            int error = Marshal.GetLastWin32Error();
            if (error == 13) return "";
            if (error != 122) throw Native.Error("SetupDiGetDeviceRegistryProperty", error);
        }
        if (needed == 0) return "";
        var buffer = new byte[checked((int)needed)];
        if (!Native.SetupDiGetDeviceRegistryPropertyW(set, ref info, property, out _, buffer, needed, out _))
            throw Native.Error("SetupDiGetDeviceRegistryProperty", Marshal.GetLastWin32Error());
        return Encoding.Unicode.GetString(buffer).TrimEnd('\0');
    }
}
