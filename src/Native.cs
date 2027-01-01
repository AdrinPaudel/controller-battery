// Windows device calls: HID reports, the device list, and spotting fake controllers.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

sealed class HidDevice
{
    public readonly string Path;
    public readonly bool IsVirtual;

    public HidDevice(string path, bool isVirtual)
    {
        Path = path;
        IsVirtual = isVirtual;
    }
}

static class Native
{
    public const uint ReadWrite = 0xC0000000;  // GENERIC_READ | GENERIC_WRITE
    public const uint Overlapped = 0x40000000; // FILE_FLAG_OVERLAPPED
    const uint ShareReadWrite = 3;
    const uint OpenExisting = 3;
    const int PresentInterfaces = 0x12;        // DIGCF_PRESENT | DIGCF_DEVICEINTERFACE
    const int HidpStatusSuccess = 0x00110000;
    const int ServiceProperty = 5;             // CM_DRP_SERVICE
    const int ParentLevels = 5;
    const string VirtualBusService = "ViGEmBus";

    // Interface that every XInput controller offers.
    static readonly Guid XInputInterface = new Guid("EC87F1E3-C13B-4100-B5F7-8B84D54260CB");

    [StructLayout(LayoutKind.Sequential)]
    public struct HidAttributes
    {
        public int Size;
        public ushort VendorId;
        public ushort ProductId;
        public ushort Version;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct InterfaceData
    {
        public int Size;
        public Guid ClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct DeviceInfo
    {
        public int Size;
        public Guid ClassGuid;
        public int Node;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct HidCaps
    {
        public ushort Usage;
        public ushort UsagePage;
        public ushort InputReportByteLength;
        public ushort OutputReportByteLength;
        public ushort FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 27)]
        public ushort[] Rest;
    }

    [DllImport("hid.dll")]
    static extern void HidD_GetHidGuid(out Guid guid);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    public static extern bool HidD_GetAttributes(SafeFileHandle device, ref HidAttributes attributes);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    public static extern bool HidD_GetFeature(SafeFileHandle device, byte[] buffer, int length);

    [DllImport("hid.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_GetSerialNumberString(SafeFileHandle device, StringBuilder buffer, int length);

    [DllImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_GetPreparsedData(SafeFileHandle device, out IntPtr data);

    [DllImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    static extern bool HidD_FreePreparsedData(IntPtr data);

    [DllImport("hid.dll")]
    static extern int HidP_GetCaps(IntPtr data, out HidCaps caps);

    [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
    static extern IntPtr SetupDiGetClassDevs(ref Guid guid, IntPtr enumerator, IntPtr parent, int flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid guid, int index, ref InterfaceData data);

    [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
    static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref InterfaceData data, IntPtr detail, int size, out int required, ref DeviceInfo info);

    [DllImport("setupapi.dll")]
    static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

    [DllImport("cfgmgr32.dll")]
    static extern int CM_Get_Parent(out int parent, int node, int flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_DevNode_Registry_PropertyW")]
    static extern int CM_Get_DevNode_Registry_Property(int node, int property, IntPtr type, StringBuilder buffer, ref int length, int flags);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

    public static SafeFileHandle Open(string path, uint access, uint flags)
    {
        return CreateFile(path, access, ShareReadWrite, IntPtr.Zero, OpenExisting, flags, IntPtr.Zero);
    }

    public static List<HidDevice> HidDevices()
    {
        Guid guid;
        HidD_GetHidGuid(out guid);
        List<HidDevice> devices = Interfaces(guid);
        devices.Sort((a, b) => string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase));
        return devices;
    }

    public static int VirtualXboxPadCount()
    {
        return Interfaces(XInputInterface).FindAll(d => d.IsVirtual).Count;
    }

    static List<HidDevice> Interfaces(Guid guid)
    {
        IntPtr set = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, PresentInterfaces);
        if (set == new IntPtr(-1)) throw new Win32Exception(Marshal.GetLastWin32Error());

        var devices = new List<HidDevice>();
        try
        {
            var data = new InterfaceData();
            data.Size = Marshal.SizeOf(typeof(InterfaceData));
            for (int i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, i, ref data); i++)
            {
                HidDevice device = Detail(set, ref data);
                if (device != null) devices.Add(device);
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }
        return devices;
    }

    static HidDevice Detail(IntPtr set, ref InterfaceData data)
    {
        var info = new DeviceInfo();
        info.Size = Marshal.SizeOf(typeof(DeviceInfo));
        int required;
        SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out required, ref info);
        if (required <= 0) return null;

        IntPtr detail = Marshal.AllocHGlobal(required);
        try
        {
            // cbSize of SP_DEVICE_INTERFACE_DETAIL_DATA differs between 32 and 64 bit.
            Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 4 + Marshal.SystemDefaultCharSize);
            if (!SetupDiGetDeviceInterfaceDetail(set, ref data, detail, required, out required, ref info))
                return null;
            return new HidDevice(Marshal.PtrToStringAuto(IntPtr.Add(detail, 4)), IsVirtual(info.Node));
        }
        finally
        {
            Marshal.FreeHGlobal(detail);
        }
    }

    // A fake controller hangs below the virtual bus driver somewhere up the device tree.
    static bool IsVirtual(int node)
    {
        for (int level = 0; level < ParentLevels; level++)
        {
            var service = new StringBuilder(256);
            int length = service.Capacity * 2;
            if (CM_Get_DevNode_Registry_Property(node, ServiceProperty, IntPtr.Zero, service, ref length, 0) == 0 &&
                string.Equals(service.ToString(), VirtualBusService, StringComparison.OrdinalIgnoreCase))
                return true;

            int parent;
            if (CM_Get_Parent(out parent, node, 0) != 0) break;
            node = parent;
        }
        return false;
    }

    public static string SerialNumber(SafeFileHandle device)
    {
        var serial = new StringBuilder(128);
        bool ok = HidD_GetSerialNumberString(device, serial, serial.Capacity * 2);
        return ok && serial.Length > 0 ? serial.ToString() : null;
    }

    public static int InputReportLength(SafeFileHandle device)
    {
        return Caps(device).InputReportByteLength;
    }

    public static int FeatureReportLength(SafeFileHandle device)
    {
        return Caps(device).FeatureReportByteLength;
    }

    public static bool IsGamepad(SafeFileHandle device)
    {
        HidCaps caps = Caps(device);
        return caps.UsagePage == 0x01 && caps.Usage == 0x05; // generic desktop, gamepad
    }

    static HidCaps Caps(SafeFileHandle device)
    {
        IntPtr data;
        if (!HidD_GetPreparsedData(device, out data))
            throw new InvalidOperationException("Could not query the controller.");
        try
        {
            HidCaps caps;
            if (HidP_GetCaps(data, out caps) != HidpStatusSuccess)
                throw new InvalidOperationException("Could not query the controller.");
            return caps;
        }
        finally
        {
            HidD_FreePreparsedData(data);
        }
    }
}
