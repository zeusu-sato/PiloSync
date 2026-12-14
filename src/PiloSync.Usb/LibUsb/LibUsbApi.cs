using System.Runtime.InteropServices;

namespace PiloSync.Usb.LibUsb;

public sealed class LibUsbApi : ILibUsbApi
{
    private static readonly Lazy<IntPtr> Context = new(() =>
    {
        int result = LibUsbNative.libusb_init(out var context);
        Check(result);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => LibUsbNative.libusb_exit(context);
        return context;
    });
    private static void Check(int result)
    {
        if (result < 0) throw new IOException($"libusb: {Marshal.PtrToStringAnsi(LibUsbNative.libusb_error_name(result))}");
    }
    private static T Read<T>(IntPtr pointer, int index) where T : struct =>
        Marshal.PtrToStructure<T>(IntPtr.Add(pointer, checked(index * Marshal.SizeOf<T>())));
    public string Version
    {
        get
        {
            _ = Context.Value;
            var v = Marshal.PtrToStructure<LibUsbNative.Version>(LibUsbNative.libusb_get_version());
            return $"{v.Major}.{v.Minor}.{v.Micro}.{v.Nano}{Marshal.PtrToStringAnsi(v.Rc)}";
        }
    }
    public string LoadSource { get { _ = Context.Value; return LibUsbNative.LoadSource; } }
    private static LibUsbDevice Describe(IntPtr device)
    {
        int descriptorResult = LibUsbNative.libusb_get_device_descriptor(device, out var descriptor);
        var ports = new byte[8];
        int count = LibUsbNative.libusb_get_port_numbers(device, ports, ports.Length);
        Check(count);
        if (descriptorResult < 0)
            return new(0, 0, LibUsbNative.libusb_get_bus_number(device), ports[..count],
                LibUsbNative.libusb_get_device_address(device), []);
        var configs = new List<LibUsbConfiguration>();
        for (byte i = 0; descriptor.Vendor is 0x0830 or 0x082D && i < descriptor.Configurations; i++)
        {
            if (LibUsbNative.libusb_get_config_descriptor(device, i, out var pointer) < 0) continue;
            try
            {
                var config = Marshal.PtrToStructure<LibUsbNative.ConfigDescriptor>(pointer);
                var interfaces = new List<LibUsbInterface>();
                for (int j = 0; j < config.Interfaces; j++)
                {
                    var iface = Read<LibUsbNative.Interface>(config.Interface, j);
                    for (int k = 0; k < iface.AltSettings; k++)
                    {
                        var alt = Read<LibUsbNative.InterfaceDescriptor>(iface.AltSetting, k);
                        var endpoints = new List<LibUsbEndpoint>();
                        for (int n = 0; n < alt.Endpoints; n++)
                        {
                            var ep = Read<LibUsbNative.EndpointDescriptor>(alt.Endpoint, n);
                            endpoints.Add(new(ep.Address, ep.Attributes, ep.MaxPacketSize));
                        }
                        interfaces.Add(new(alt.Number, alt.AlternateSetting, endpoints));
                    }
                }
                configs.Add(new(config.ConfigurationValue, interfaces));
            }
            finally { LibUsbNative.libusb_free_config_descriptor(pointer); }
        }
        return new(descriptor.Vendor, descriptor.Product, LibUsbNative.libusb_get_bus_number(device),
            ports[..count], LibUsbNative.libusb_get_device_address(device), configs);
    }
    private static T WithDevices<T>(Func<IntPtr, int, T> action)
    {
        nint count = LibUsbNative.libusb_get_device_list(Context.Value, out var list);
        Check(checked((int)count));
        try { return action(list, checked((int)count)); }
        finally { LibUsbNative.libusb_free_device_list(list, 1); }
    }
    public IReadOnlyList<LibUsbDevice> GetDevices() => WithDevices((list, count) =>
    {
        var devices = new List<LibUsbDevice>();
        for (int i = 0; i < count; i++)
        {
            try { devices.Add(Describe(Marshal.ReadIntPtr(list, i * IntPtr.Size))); }
            catch (IOException) { }
        }
        return devices;
    });
    public LibUsbHandle Open(LibUsbDevice device) => WithDevices((list, count) =>
    {
        for (int i = 0; i < count; i++)
        {
            var pointer = Marshal.ReadIntPtr(list, i * IntPtr.Size);
            var ports = new byte[8];
            int n = LibUsbNative.libusb_get_port_numbers(pointer, ports, ports.Length);
            if (n < 0 || LibUsbNative.libusb_get_bus_number(pointer) != device.Bus ||
                LibUsbNative.libusb_get_device_address(pointer) != device.Address || !ports[..n].SequenceEqual(device.Ports)) continue;
            Check(LibUsbNative.libusb_get_device_descriptor(pointer, out var desc));
            if (desc.Vendor != device.Vid || desc.Product != device.Pid) continue;
            Check(LibUsbNative.libusb_open(pointer, out var handle));
            return new LibUsbHandle { Value = handle };
        }
        throw new IOException("USB device no longer available");
    });
    public void Close(LibUsbHandle handle) { var value = Interlocked.Exchange(ref handle.Value, IntPtr.Zero); if (value != IntPtr.Zero) LibUsbNative.libusb_close(value); }
    public int SetConfiguration(LibUsbHandle handle, int configuration) => LibUsbNative.libusb_set_configuration(handle.Value, configuration);
    public int GetConfiguration(LibUsbHandle handle, out int configuration) => LibUsbNative.libusb_get_configuration(handle.Value, out configuration);
    public int SetAutoDetachKernelDriver(LibUsbHandle handle, bool enabled) => LibUsbNative.libusb_set_auto_detach_kernel_driver(handle.Value, enabled ? 1 : 0);
    public int ClaimInterface(LibUsbHandle handle, int number) => LibUsbNative.libusb_claim_interface(handle.Value, number);
    public int ReleaseInterface(LibUsbHandle handle, int number) => LibUsbNative.libusb_release_interface(handle.Value, number);
    public int ControlTransfer(LibUsbHandle handle, byte requestType, byte request, ushort value, ushort index, byte[] data, ushort length, uint timeout) { ArgumentOutOfRangeException.ThrowIfGreaterThan((int)length, data.Length); return LibUsbNative.libusb_control_transfer(handle.Value, requestType, request, value, index, data, length, timeout); }
    public int BulkTransfer(LibUsbHandle handle, byte endpoint, byte[] data, int length, out int transferred, uint timeout) { ArgumentOutOfRangeException.ThrowIfNegative(length); ArgumentOutOfRangeException.ThrowIfGreaterThan(length, data.Length); return LibUsbNative.libusb_bulk_transfer(handle.Value, endpoint, data, length, out transferred, timeout); }
    public string ErrorName(int error) { _ = Context.Value; return Marshal.PtrToStringAnsi(LibUsbNative.libusb_error_name(error)) ?? "Unknown"; }
}
