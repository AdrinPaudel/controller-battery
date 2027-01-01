// Starts the app. Only one copy runs: starting it again opens the window of the first.
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class Program
{
    const string InstanceName = "ControllerBattery.SingleInstance";
    const string ShowSignalName = "ControllerBattery.ShowWindow";
    const int AnyProcess = -1;

    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();

    [DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int processId);

    [STAThread]
    static void Main(string[] args)
    {
        bool startHidden = Array.IndexOf(args, Startup.TrayArgument) >= 0 || StoreStartup.StartedAtSignIn();
        bool first;
        using (var instance = new Mutex(true, InstanceName, out first))
        using (var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignalName))
        {
            if (!first)
            {
                if (startHidden) return; // already running, nothing to show
                AllowSetForegroundWindow(AnyProcess);
                showSignal.Set();
                return;
            }

            SetProcessDPIAware(); // keeps text and popup sharp on scaled screens
            Application.EnableVisualStyles();
            using (var window = new BatteryWindow(Settings.DefaultPath, startHidden))
            {
                var waiting = ThreadPool.RegisterWaitForSingleObject(showSignal, delegate
                {
                    if (window.IsHandleCreated) window.BeginInvoke((Action)window.Reveal);
                }, null, Timeout.Infinite, false);

                Application.Run(window);
                waiting.Unregister(null);
            }
        }
    }
}
