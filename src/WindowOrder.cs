// Tells when another program's window has got above one of ours. A full-screen game puts
// itself back on top every time it gets focus, which hides the overlay.
// This only asks Windows about windows and their order. Nothing is hooked into or injected
// into any other program, so games with anti-cheat are not touched.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

static class WindowOrder
{
    const uint OneHigher = 3;   // GW_HWNDPREV
    const int MostSteps = 2000; // the order can change while it is walked: never go round for ever

    static readonly int OurProcess = Process.GetCurrentProcess().Id;

    [StructLayout(LayoutKind.Sequential)]
    struct Box
    {
        public int Left, Top, Right, Bottom;

        public bool Overlaps(Box other)
        {
            return Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;
        }
    }

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    static extern IntPtr GetWindow(IntPtr window, uint which);

    [DllImport("user32.dll")]
    static extern int GetWindowThreadProcessId(IntPtr window, out int process);

    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr window, out Box box);

    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    static extern bool IsIconic(IntPtr window);

    // The window the user is in, unless there is none or it is one of this app's own
    // (its tray menu and message boxes must be able to sit above the overlay).
    public static IntPtr OtherAppInFront()
    {
        IntPtr front = GetForegroundWindow();
        return front == IntPtr.Zero || IsOurs(front) ? IntPtr.Zero : front;
    }

    public static bool IsOurs(IntPtr window)
    {
        int process;
        GetWindowThreadProcessId(window, out process);
        return process == OurProcess;
    }

    // True when "other" is higher than "window" and over some of the same part of the screen.
    public static bool Covers(IntPtr other, IntPtr window)
    {
        if (other == IntPtr.Zero || !IsWindowVisible(other) || IsIconic(other)) return false;

        Box theirs, ours;
        if (!GetWindowRect(other, out theirs) || !GetWindowRect(window, out ours)) return false;
        if (!theirs.Overlaps(ours)) return false;

        IntPtr higher = GetWindow(window, OneHigher);
        for (int step = 0; higher != IntPtr.Zero && step < MostSteps; step++)
        {
            if (higher == other) return true;
            higher = GetWindow(higher, OneHigher);
        }
        return false;
    }
}
