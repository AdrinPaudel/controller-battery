// The "i" window: who made the app, what it does and does not do, and where the code is.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

public static class About
{
    public const string SourceUrl = "https://github.com/AdrinPaudel/controller-battery";
    public const string WebsiteUrl = "https://personalwebsite-gamma-lilac.vercel.app/controller-battery";

    public static string Version
    {
        get { return typeof(About).Assembly.GetName().Version.ToString(3); }
    }

    public static string Text
    {
        get
        {
            return string.Join("\n", new[]
            {
                "Controller Battery " + Version,
                "Made by Adrin Paudel",
                "",
                "WHAT IT DOES",
                "• Shows the battery level and charging state of connected game controllers",
                "• PlayStation 4 and 5 controllers, over USB or Bluetooth",
                "• Xbox and Xbox-style controllers, where Windows provides a reading",
                "• Optional see-through overlay on screen, and your own note for each controller",
                "• Can start with Windows, only if you tick that box",
                "",
                "WHAT IT DOES NOT DO",
                "• No controllers that need x360ce or another emulator",
                "• Many USB wireless receivers report no battery, so those show \"?\"",
                "• PlayStation levels move in steps of 10%",
                "• The overlay may not show over exclusive full-screen games",
                "• Only the PS5 controller has been tested on real hardware so far",
                "• It does not update or remap your controller",
                "",
                "GOOD TO KNOW",
                "To read a PlayStation pad over Bluetooth, the app switches it to its full",
                "report mode. A very old game may then ignore it until you reconnect it.",
                "",
                "YOUR PRIVACY",
                "The app never connects to the internet and never collects anything. It saves",
                "your overlay choices and notes in %APPDATA%\\ControllerBattery. If you tick \"Start",
                "with Windows\", it also adds itself to your startup apps.",
                "",
                "OPEN SOURCE (MIT licence)",
                "Read the code, or build the app yourself:",
                SourceUrl,
                "",
                "DOWNLOAD",
                SourceUrl + "/releases",
                WebsiteUrl,
                "",
                "Not made by or linked to Sony or Microsoft. PlayStation and Xbox are their",
                "trademarks. Provided as is, without warranty."
            });
        }
    }

    public static Form CreateWindow(float scale)
    {
        var window = new Form();
        window.Text = "About Controller Battery";
        window.Font = new Font("Segoe UI", 9);
        window.Icon = Icons.App();
        window.StartPosition = FormStartPosition.CenterScreen;
        window.MinimizeBox = false;
        window.MaximizeBox = false;

        // Fits small screens: the text scrolls and the window can be resized.
        Rectangle screen = Screen.PrimaryScreen.WorkingArea;
        window.ClientSize = new Size(
            Math.Min((int)(500 * scale), screen.Width - 40),
            Math.Min((int)(520 * scale), screen.Height - 80));

        var box = new RichTextBox();
        box.Dock = DockStyle.Fill;
        box.ReadOnly = true;
        box.BorderStyle = BorderStyle.None;
        box.BackColor = SystemColors.Window;
        box.DetectUrls = true;
        box.Text = Text;
        box.LinkClicked += (sender, e) => Open(e.LinkText);
        window.Controls.Add(box);
        window.Padding = new Padding((int)(14 * scale));
        window.BackColor = SystemColors.Window;
        return window;
    }

    static void Open(string url)
    {
        try
        {
            Process.Start(url);
        }
        catch (Win32Exception error)
        {
            MessageBox.Show("Could not open the link: " + error.Message + "\n\n" + url, "Controller Battery");
        }
    }
}
