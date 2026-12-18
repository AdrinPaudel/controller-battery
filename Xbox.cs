// Xbox controllers and others that Windows treats as Xbox controllers.
// Windows.Gaming.Input can give a percentage and charging state. XInput, the older
// interface, only gives Empty/Low/Medium/Full and works as the fallback.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Windows.Gaming.Input;

public static class Xbox
{
    const int SonyVendorId = 0x054C;  // PlayStation pads are read in PlayStation.cs
    const int Xbox360VendorId = 0x045E;
    const int Xbox360ProductId = 0x028E; // what DS4Windows and similar pretend to be
    const int XInputSlots = 4;
    const byte WiredType = 1;

    // Battery status values of Windows.System.Power.BatteryStatus.
    const int NoBattery = 0;
    const int Idle = 2;
    const int Charging = 3;

    static readonly string[] Levels = { "Empty", "Low", "Medium", "Full" };

    [StructLayout(LayoutKind.Sequential)]
    struct XInputState
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short LeftX, LeftY, RightX, RightY;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct XInputBattery
    {
        public byte Type;
        public byte Level;
    }

    [DllImport("xinput1_4.dll")]
    static extern int XInputGetState(int slot, out XInputState state);

    [DllImport("xinput1_4.dll")]
    static extern int XInputGetBatteryInformation(int slot, byte deviceType, out XInputBattery battery);

    // Windows fills its controller list in the background once someone listens.
    public static void Start()
    {
        Gamepad.GamepadAdded += delegate { };
    }

    public static List<Reading> Scan()
    {
        int virtualPads = Native.VirtualXboxPadCount();
        return Combine(ScanWindows(virtualPads), ScanXInput(virtualPads));
    }

    // The two sources cannot be matched pad by pad, so one of them is used as a whole.
    public static List<Reading> Combine(List<Reading> fromWindows, List<Reading> fromXInput)
    {
        // Never lose a controller: Windows' list is used only when it is at least as long.
        if (fromWindows.Count == 0 || fromWindows.Count < fromXInput.Count) return fromXInput;
        if (fromWindows.Count != 1 || fromXInput.Count != 1) return fromWindows;

        // One pad on both sides is the same pad. Keep XInput's id, which does not change
        // when Windows stops answering, so the note stays with it.
        Reading pad = fromWindows[0];
        Reading other = fromXInput[0];
        bool useOther = pad.Battery == Reading.Unknown && other.Battery != Reading.Unknown;
        Reading best = useOther ? other : pad;
        return new List<Reading>
        {
            new Reading(pad.Connection, best.Battery, best.State, other.Id, pad.Name)
        };
    }

    // percent is -1 when the controller does not report one.
    public static Reading FromReport(int percent, int status, bool wireless)
    {
        string connection = wireless ? "Wireless" : "Wired";
        if (percent < 0 || status == NoBattery)
            return new Reading(connection, Reading.Unknown, "No battery reading");

        string state = "Not charging";
        if (status == Charging) state = "Charging";
        else if (status == Idle && percent >= 100) state = "Fully charged";
        return new Reading(connection, Math.Min(percent, 100) + "%", state);
    }

    public static Reading FromXInput(byte type, byte level)
    {
        // Wired pads, and many wireless dongles that look wired, have no battery value.
        if (type == WiredType) return new Reading("Wired", Reading.Unknown, "No battery reading");

        bool known = (type == 2 || type == 3) && level < Levels.Length; // alkaline or rechargeable
        if (!known) return new Reading("Wireless", Reading.Unknown, "No battery reading");
        return new Reading("Wireless", Levels[level], "Charging unknown");
    }

    static List<Reading> ScanXInput(int virtualPads)
    {
        var readings = new List<Reading>();
        int toSkip = virtualPads;
        for (int slot = 0; slot < XInputSlots; slot++)
        {
            XInputState state;
            if (XInputGetState(slot, out state) != 0) continue; // empty slot

            XInputBattery battery;
            if (XInputGetBatteryInformation(slot, 0, out battery) != 0) battery = new XInputBattery();
            if (battery.Type == WiredType && toSkip > 0)
            {
                toSkip--;
                continue;
            }
            readings.Add(FromXInput(battery.Type, battery.Level).For("xinput-" + slot, "Xbox"));
        }
        return readings;
    }

    static List<Reading> ScanWindows(int virtualPads)
    {
        var readings = new List<Reading>();
        int toSkip = virtualPads;
        foreach (Gamepad pad in Gamepad.Gamepads)
        {
            RawGameController raw = RawGameController.FromGameController(pad);
            if (raw == null || raw.HardwareVendorId == SonyVendorId) continue;
            if (toSkip > 0 && raw.HardwareVendorId == Xbox360VendorId && raw.HardwareProductId == Xbox360ProductId)
            {
                toSkip--;
                continue;
            }

            int percent = -1;
            int status = NoBattery;
            var report = pad.TryGetBatteryReport();
            if (report != null)
            {
                status = (int)report.Status;
                int? left = report.RemainingCapacityInMilliwattHours;
                int? full = report.FullChargeCapacityInMilliwattHours;
                if (left.HasValue && full.HasValue && full.Value > 0)
                    percent = (int)Math.Round(100.0 * left.Value / full.Value);
            }
            readings.Add(FromReport(percent, status, raw.IsWireless).For(raw.NonRoamableId, "Xbox"));
        }
        return readings;
    }
}
