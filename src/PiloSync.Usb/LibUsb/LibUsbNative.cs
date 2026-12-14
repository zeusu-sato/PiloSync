using System.Reflection;
using System.Runtime.InteropServices;

namespace PiloSync.Usb.LibUsb;

internal static class LibUsbNative
{
    private const string Library = "libusb-1.0";
    internal static string LoadSource { get; private set; } = "\u65e2\u5b9a";
    static LibUsbNative() => NativeLibrary.SetDllImportResolver(typeof(LibUsbNative).Assembly, Resolve);
    private static IntPtr Resolve(string name, Assembly assembly, DllImportSearchPath? path)
    {
        if (name != Library) return IntPtr.Zero;
        var candidates = OperatingSystem.IsMacOS()
            ? new[] { ("/opt/homebrew/lib/libusb-1.0.0.dylib", "Homebrew(/opt/homebrew)"), ("/usr/local/lib/libusb-1.0.0.dylib", "Homebrew(/usr/local)"), (Library, "\u65e2\u5b9a") }
            : OperatingSystem.IsLinux() ? new[] { ("libusb-1.0.so.0", "\u65e2\u5b9a"), (Library, "\u65e2\u5b9a") } : new[] { (Library, "\u65e2\u5b9a") };
        foreach (var (candidate, source) in candidates)
            if (NativeLibrary.TryLoad(candidate, assembly, path, out var handle)) { LoadSource = source; return handle; }
        throw new IOException("libusb \u304c\u898b\u3064\u304b\u308a\u307e\u305b\u3093\u3002Homebrew \u3067 brew install libusb \u3092\u5b9f\u884c\u3057\u3066\u304f\u3060\u3055\u3044 (libusb not found; run: brew install libusb)", new DllNotFoundException());
    }
    [StructLayout(LayoutKind.Sequential)] internal struct DeviceDescriptor
    {
        internal byte Length, DescriptorType; internal ushort Usb; internal byte Class, SubClass, Protocol, MaxPacketSize;
        internal ushort Vendor, Product, Device; internal byte Manufacturer, ProductString, SerialNumber, Configurations;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct ConfigDescriptor
    {
        internal byte Length, DescriptorType; internal ushort TotalLength; internal byte Interfaces, ConfigurationValue, Configuration, Attributes, MaxPower;
        internal IntPtr Interface, Extra; internal int ExtraLength;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct Interface { internal IntPtr AltSetting; internal int AltSettings; }
    [StructLayout(LayoutKind.Sequential)] internal struct InterfaceDescriptor
    {
        internal byte Length, DescriptorType, Number, AlternateSetting, Endpoints, Class, SubClass, Protocol, Interface;
        internal IntPtr Endpoint, Extra; internal int ExtraLength;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct EndpointDescriptor
    {
        internal byte Length, DescriptorType, Address, Attributes; internal ushort MaxPacketSize;
        internal byte Interval, Refresh, SynchAddress; internal IntPtr Extra; internal int ExtraLength;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct Version { internal ushort Major, Minor, Micro, Nano; internal IntPtr Rc, Describe; }
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int libusb_init(out IntPtr context);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void libusb_exit(IntPtr context);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern IntPtr libusb_get_version();
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern nint libusb_get_device_list(IntPtr context, out IntPtr list);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void libusb_free_device_list(IntPtr list, int unrefDevices);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int libusb_get_device_descriptor(IntPtr device, out DeviceDescriptor descriptor);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern byte libusb_get_bus_number(IntPtr device);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int libusb_get_port_numbers(IntPtr device, [Out] byte[] ports, int length);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern byte libusb_get_device_address(IntPtr device);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int libusb_get_config_descriptor(IntPtr device, byte index, out IntPtr config);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void libusb_free_config_descriptor(IntPtr config);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int libusb_open(IntPtr device, out IntPtr handle);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void libusb_close(IntPtr handle);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int libusb_set_configuration(IntPtr handle, int configuration);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int libusb_get_configuration(IntPtr handle, out int configuration);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int libusb_set_auto_detach_kernel_driver(IntPtr handle, int enable);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int libusb_claim_interface(IntPtr handle, int number);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int libusb_release_interface(IntPtr handle, int number);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int libusb_control_transfer(IntPtr handle, byte requestType, byte request, ushort value, ushort index, [In, Out] byte[] data, ushort length, uint timeout);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int libusb_bulk_transfer(IntPtr handle, byte endpoint, [In, Out] byte[] data, int length, out int transferred, uint timeout);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern IntPtr libusb_error_name(int error);
}
