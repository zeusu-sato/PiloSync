namespace PiloSync.Usb.LibUsb;

public sealed record LibUsbEndpoint(byte Address, byte Attributes, ushort MaxPacketSize);
public sealed record LibUsbInterface(byte Number, byte AlternateSetting, IReadOnlyList<LibUsbEndpoint> Endpoints);
public sealed record LibUsbConfiguration(byte Number, IReadOnlyList<LibUsbInterface> Interfaces);
public sealed record LibUsbDevice(ushort Vid, ushort Pid, byte Bus, IReadOnlyList<byte> Ports,
    byte Address, IReadOnlyList<LibUsbConfiguration> Configurations);
public sealed class LibUsbHandle
{
    internal IntPtr Value;
}

public interface ILibUsbApi
{
    IReadOnlyList<LibUsbDevice> GetDevices();
    LibUsbHandle Open(LibUsbDevice device);
    void Close(LibUsbHandle handle);
    int SetConfiguration(LibUsbHandle handle, int configuration);
    int GetConfiguration(LibUsbHandle handle, out int configuration);
    int SetAutoDetachKernelDriver(LibUsbHandle handle, bool enabled);
    int ClaimInterface(LibUsbHandle handle, int number);
    int ReleaseInterface(LibUsbHandle handle, int number);
    int ControlTransfer(LibUsbHandle handle, byte requestType, byte request, ushort value, ushort index, byte[] data, ushort length, uint timeout);
    int BulkTransfer(LibUsbHandle handle, byte endpoint, byte[] data, int length, out int transferred, uint timeout);
    string ErrorName(int error);
    string Version { get; }
    string LoadSource { get; }
}
