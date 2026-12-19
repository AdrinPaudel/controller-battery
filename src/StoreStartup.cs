// "Start with Windows" in the Microsoft Store version. An app installed from the Store cannot
// use the startup registry entry, so it asks Windows for the startup task its manifest declares.
// Every other copy (single exe, installer) has no package and never reaches the Windows calls.
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Foundation;

public sealed class StartupBlockedException : Exception
{
    public StartupBlockedException(string message) : base(message) { }
}

public static class StoreStartup
{
    public const string TaskId = "ControllerBatteryStartup"; // the same id as in store\AppxManifest.xml

    const int InsufficientBuffer = 122;   // what a packaged app gets for a zero-length name
    const int StartupTaskKind = 1020;     // ActivationKind.StartupTask
    const int DisabledByUser = 1;
    const int Enabled = 2;
    const int DisabledByPolicy = 3;
    const int EnabledByPolicy = 4;
    const int WaitMilliseconds = 10000;   // longest to wait for Windows before giving up

    [DllImport("kernel32.dll")]
    static extern int GetCurrentPackageFullName(ref int length, StringBuilder name);

    // True only for the Store version. The plain exe and the installed copy have no package.
    public static bool IsPackaged()
    {
        int length = 0;
        return GetCurrentPackageFullName(ref length, null) == InsufficientBuffer;
    }

    // True when Windows itself started the app at sign-in, so it should stay in the tray.
    public static bool StartedAtSignIn()
    {
        return IsPackaged() && ActivatedByStartupTask();
    }

    public static bool IsEnabled()
    {
        try
        {
            int state = (int)Wait(StartupTask.GetAsync(TaskId)).State;
            return state == Enabled || state == EnabledByPolicy;
        }
        catch (AggregateException)
        {
            return false; // no such task, or no answer: show the box as off instead of failing to open
        }
        catch (COMException)
        {
            return false;
        }
    }

    // Turns the startup task on or off. Windows has the last word: a task the user switched
    // off in Settings stays off, and then this says where to turn it back on.
    public static void Set(bool on)
    {
        try
        {
            StartupTask task = Wait(StartupTask.GetAsync(TaskId));
            if (!on)
            {
                task.Disable();
                return;
            }
            string problem = Problem((int)Wait(task.RequestEnableAsync()));
            if (problem != null) throw new StartupBlockedException(problem);
        }
        catch (StartupBlockedException)
        {
            throw; // already says what to do
        }
        catch (AggregateException error)
        {
            throw new StartupBlockedException("Windows would not change startup: " + error.GetBaseException().Message);
        }
        catch (Exception error)
        {
            // Windows can refuse in several ways; whichever it is, the box must not crash the app.
            throw new StartupBlockedException("Windows would not change startup: " + error.Message);
        }
    }

    // What to tell the user when the startup task is not on, or null when it is.
    public static string Problem(int state)
    {
        switch (state)
        {
            case Enabled:
            case EnabledByPolicy:
                return null;
            case DisabledByUser:
                return "Windows has startup switched off for Controller Battery. " +
                       "Turn it on in Settings > Apps > Startup, then tick the box again.";
            case DisabledByPolicy:
                return "Your organisation's settings do not allow this app to start with Windows.";
            default:
                return "Windows did not turn startup on.";
        }
    }

    static bool ActivatedByStartupTask()
    {
        try
        {
            var arguments = AppInstance.GetActivatedEventArgs();
            return arguments != null && (int)arguments.Kind == StartupTaskKind;
        }
        catch (Exception)
        {
            return false; // unknown: the window opens, which is harmless
        }
    }

    // Waits for a Windows call to finish, on a worker thread so the window cannot hold it up.
    static T Wait<T>(IAsyncOperation<T> operation)
    {
        return Task.Run(() =>
        {
            // Not disposed: a late answer would otherwise signal an event that is gone.
            var done = new ManualResetEvent(false);
            operation.Completed = delegate { done.Set(); };
            if (!done.WaitOne(WaitMilliseconds)) throw new TimeoutException("Windows did not answer.");
            return operation.GetResults();
        }).Result;
    }
}
