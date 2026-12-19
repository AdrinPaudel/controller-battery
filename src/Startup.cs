// "Start with Windows": an entry in this user's startup apps, present only while ticked.
using System;
using Microsoft.Win32;

public static class Startup
{
    public const string TrayArgument = "--tray"; // start without opening the window

    const string Name = "ControllerBattery";
    const string WindowsKey = @"Software\Microsoft\Windows\CurrentVersion";
    const string RunKey = @"\Run";
    const string ApprovedKey = @"\Explorer\StartupApproved\Run"; // Task Manager's on/off list

    public static string Command(string exe)
    {
        return "\"" + exe + "\" " + TrayArgument;
    }

    // True when Windows will start this very exe at sign-in.
    public static bool IsOn(string exe, string root = WindowsKey)
    {
        if (StoreStartup.IsPackaged()) return StoreStartup.IsEnabled(); // the Store version
        using (RegistryKey run = Registry.CurrentUser.OpenSubKey(root + RunKey))
        using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(root + ApprovedKey))
        {
            var command = run == null ? null : run.GetValue(Name) as string;
            if (!string.Equals(command, Command(exe), StringComparison.OrdinalIgnoreCase)) return false;

            // Task Manager marks a switched-off entry with an odd first byte.
            var state = approved == null ? null : approved.GetValue(Name) as byte[];
            return state == null || state.Length == 0 || (state[0] & 1) == 0;
        }
    }

    public static void Set(string exe, bool on, string root = WindowsKey)
    {
        if (StoreStartup.IsPackaged())
        {
            StoreStartup.Set(on);
            return;
        }
        using (RegistryKey run = Registry.CurrentUser.CreateSubKey(root + RunKey))
        {
            if (on) run.SetValue(Name, Command(exe));
            else run.DeleteValue(Name, false);
        }
        using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(root + ApprovedKey, true))
        {
            if (approved != null) approved.DeleteValue(Name, false); // clears an old "off"
        }
    }
}
