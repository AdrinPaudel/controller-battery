// PS4 and PS5 controllers, read straight from their HID reports (USB or Bluetooth).
// Layouts follow the Linux hid-playstation driver and SDL.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

public static class PlayStation
{
    const ushort SonyVendorId = 0x054C;
    const int BluetoothReportSize = 78; // the last 4 bytes are a CRC32
    const int ReadTimeoutMs = 1000;

    sealed class Model
    {
        public readonly string Name;
        public readonly bool IsDualSense;
        public readonly bool IsDongle;

        public Model(string name, bool isDualSense, bool isDongle)
        {
            Name = name;
            IsDualSense = isDualSense;
            IsDongle = isDongle;
        }
    }

    static readonly Dictionary<ushort, Model> Models = new Dictionary<ushort, Model>
    {
        { 0x0CE6, new Model("PS5", true, false) },
        { 0x0DF2, new Model("PS5 Edge", true, false) },
        { 0x05C4, new Model("PS4", false, false) },
        { 0x09CC, new Model("PS4", false, false) },
        { 0x0BA0, new Model("PS4", false, true) }, // Sony's USB wireless adapter
    };

    public static List<Reading> Scan()
    {
        var readings = new List<Reading>();
        foreach (HidDevice device in Native.HidDevices())
        {
            if (device.IsVirtual) continue; // made by DS4Windows and similar, not a real pad

            Native.HidAttributes ids;
            if (!TryGetIds(device.Path, out ids)) continue;

            Model model;
            Reading reading = null;
            if (ids.VendorId != SonyVendorId) reading = TryCompatible(device.Path);
            else if (Models.TryGetValue(ids.ProductId, out model)) reading = Read(device.Path, model);

            if (reading != null) readings.Add(reading);
        }
        return readings;
    }

    // DualSense: low 4 bits are the level (0..10), high 4 bits the charging state.
    public static Reading ParseDualSense(byte[] report, int length, bool bluetooth)
    {
        int offset = bluetooth ? 54 : 53;
        if (!IsValid(report, length, bluetooth, (byte)(bluetooth ? 0x31 : 0x01), offset)) return null;

        string connection = bluetooth ? "Bluetooth" : "USB";
        int level = report[offset] & 0x0F;
        switch (report[offset] >> 4)
        {
            case 0x0: return new Reading(connection, Percent(level), "Not charging");
            case 0x1: return new Reading(connection, Percent(level), "Charging");
            case 0x2: return new Reading(connection, "100%", "Fully charged");
            case 0xA: return Problem(connection, "Charging paused: voltage or temperature");
            case 0xB: return Problem(connection, "Charging paused: temperature");
            case 0xF: return Problem(connection, "Charging error");
            default: return Problem(connection, "Unknown");
        }
    }

    // DualShock 4: low 4 bits are the level, bit 4 says a cable is plugged in.
    public static Reading ParseDualShock4(byte[] report, int length, bool bluetooth)
    {
        int offset = bluetooth ? 32 : 30;
        if (!IsValid(report, length, bluetooth, (byte)(bluetooth ? 0x11 : 0x01), offset)) return null;

        string connection = bluetooth ? "Bluetooth" : "USB";
        int level = report[offset] & 0x0F;
        bool cable = (report[offset] & 0x10) != 0;

        if (!cable) return new Reading(connection, Percent(level), "Not charging");
        if (level <= 10) return new Reading(connection, Percent(level), "Charging");
        if (level == 11) return new Reading(connection, "100%", "Fully charged");
        return Problem(connection, "Charging error");
    }

    static bool IsValid(byte[] report, int length, bool bluetooth, byte reportId, int offset)
    {
        if (length <= offset || report[0] != reportId) return false;
        // A damaged Bluetooth report is dropped and the next one is used.
        return !bluetooth || (length >= BluetoothReportSize && Crc32.Matches(report, BluetoothReportSize));
    }

    static string Percent(int level)
    {
        return Math.Min(level * 10 + 5, 100) + "%";
    }

    static Reading Problem(string connection, string state)
    {
        return new Reading(connection, Reading.Unknown, state);
    }

    static bool TryGetIds(string path, out Native.HidAttributes ids)
    {
        ids = new Native.HidAttributes();
        ids.Size = Marshal.SizeOf(typeof(Native.HidAttributes));
        // Access 0 is enough to ask for the IDs, even if another app owns the device.
        using (SafeFileHandle handle = Native.Open(path, 0, 0))
        {
            return !handle.IsInvalid && Native.HidD_GetAttributes(handle, ref ids);
        }
    }

    static Reading Read(string path, Model model)
    {
        bool bluetooth = path.IndexOf("{00001124", StringComparison.OrdinalIgnoreCase) >= 0;
        string connection = bluetooth ? "Bluetooth" : "USB";
        string id = null;
        try
        {
            SafeFileHandle handle = Native.Open(path, Native.ReadWrite, Native.Overlapped);
            if (handle.IsInvalid)
            {
                int code = Marshal.GetLastWin32Error();
                handle.Dispose();
                throw new Win32Exception(code);
            }

            using (handle)
            {
                id = Address(handle, model.IsDualSense ? (byte)0x09 : (byte)0x12);
                // Over Bluetooth the controller sends a short report without battery info
                // until a calibration report has been read once.
                if (bluetooth) RequestFullReports(handle, model);

                int size = Native.InputReportLength(handle);
                using (var stream = new FileStream(handle, FileAccess.Read, 1, true))
                {
                    return ReadReport(stream, size, bluetooth, model, id);
                }
            }
        }
        catch (Exception error)
        {
            Exception cause = error.GetBaseException();
            return new Reading(connection, Reading.Unknown, "Cannot read: " + cause.Message, id, model.Name);
        }
    }

    // Returns null when the wireless adapter is plugged in with no controller on it.
    static Reading ReadReport(FileStream stream, int size, bool bluetooth, Model model, string id)
    {
        var buffer = new byte[size];
        DateTime deadline = DateTime.UtcNow.AddMilliseconds(ReadTimeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            var read = stream.ReadAsync(buffer, 0, buffer.Length);
            if (!read.Wait(ReadTimeoutMs)) break;
            if (model.IsDongle && read.Result > 31 && (buffer[31] & 0x04) != 0) return null;

            Reading reading = model.IsDualSense
                ? ParseDualSense(buffer, read.Result, bluetooth)
                : ParseDualShock4(buffer, read.Result, bluetooth);
            if (reading != null) return reading.For(id, model.Name);
        }
        return new Reading(bluetooth ? "Bluetooth" : "USB", Reading.Unknown,
            "No battery data, try again", id, model.Name);
    }

    // A refused request is not an error: the controller may already send full reports,
    // and if it does not, the row says there is no battery data.
    static void RequestFullReports(SafeFileHandle handle, Model model)
    {
        // Linux asks a PS4 pad for 0x05 and SDL for 0x02 first, so both are tried.
        byte[] reportIds = model.IsDualSense ? new byte[] { 0x05 } : new byte[] { 0x02, 0x05 };
        foreach (byte reportId in reportIds)
        {
            var feature = new byte[Native.FeatureReportLength(handle)];
            feature[0] = reportId;
            Native.HidD_GetFeature(handle, feature, feature.Length);
        }
    }

    // The controller's own address, used to spot the same pad on USB and Bluetooth.
    // The pairing report stores it backwards.
    static string Address(SafeFileHandle handle, byte pairingReport)
    {
        var feature = new byte[Native.FeatureReportLength(handle)];
        feature[0] = pairingReport;
        if (Native.HidD_GetFeature(handle, feature, feature.Length))
        {
            var address = new byte[6];
            Array.Copy(feature, 1, address, 0, 6);
            Array.Reverse(address);
            return BitConverter.ToString(address).Replace("-", "").ToLowerInvariant();
        }
        string serial = Native.SerialNumber(handle);
        return serial == null ? null : serial.Replace(":", "").ToLowerInvariant();
    }

    // Any keyboard, mouse or other device may refuse these questions. That only
    // means it is not a controller, so it must not stop the whole scan.
    static Reading TryCompatible(string path)
    {
        try
        {
            return Compatible(path);
        }
        catch (InvalidOperationException) { return null; }
        catch (IOException) { return null; }
    }

    // Other makers' controllers that speak the PlayStation protocol. They answer
    // report 0x03 with a marker. SDL does not trust their battery value, so neither do we.
    static Reading Compatible(string path)
    {
        if (path.IndexOf("IG_", StringComparison.OrdinalIgnoreCase) >= 0) return null; // Xbox-style
        using (SafeFileHandle handle = Native.Open(path, Native.ReadWrite, 0))
        {
            if (handle.IsInvalid || !Native.IsGamepad(handle)) return null;

            var feature = new byte[Math.Max(Native.FeatureReportLength(handle), 48)];
            feature[0] = 0x03;
            if (!Native.HidD_GetFeature(handle, feature, feature.Length)) return null;
            if (feature[2] != 0x27 && feature[2] != 0x28) return null;

            string name = feature[2] == 0x27 ? "PS4 style" : "PS5 style";
            string connection = path.IndexOf("{00001124", StringComparison.OrdinalIgnoreCase) >= 0 ? "Bluetooth" : "USB";
            return new Reading(connection, Reading.Unknown, "No battery reading", path, name);
        }
    }
}
