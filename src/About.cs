// The "i" window: who made the app, what it does and does not do, and where the code is.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

public static class About
{
    public const string SourceUrl = "https://github.com/AdrinPaudel/controller-battery";
    public const string WebsiteUrl = "https://apps.paudeladrin.com.np/controller-battery";
    public const string PrivacyUrl = WebsiteUrl + "/privacy-policy";
    public const string TermsUrl = WebsiteUrl + "/terms-of-service";
    public const string SupportUrl = WebsiteUrl + "/support";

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
                "• Optional see-through overlay (size, opacity, movable), and your own note for each controller",
                "• Can start with Windows, only if you tick that box",
                "",
                "WHAT IT DOES NOT DO",
                "• No controllers that need x360ce or another emulator",
                "• Many USB wireless receivers report no battery, so those show \"?\"",
                "• PlayStation levels move in steps of 10%",
                "• The overlay may not show over exclusive full-screen games; set the game to windowed full screen",
                "• Only the PS5 controller has been tested on real hardware so far",
                "• It does not update or remap your controller",
                "",
                "GOOD TO KNOW",
                "To read a PlayStation pad over Bluetooth, the app switches it to its full",
                "report mode. A very old game may then ignore it until you reconnect it.",
                "",
                "YOUR PRIVACY",
                "The Microsoft Store edition checks for updates when you open the window.",
                "The check sends no controller data or telemetry. Overlay choices and notes stay in",
                "%APPDATA%\\ControllerBattery. Start with Windows adds a startup entry.",
                "",
                "PRIVACY POLICY, TERMS AND SUPPORT",
                "Privacy policy:",
                PrivacyUrl,
                "Terms of service:",
                TermsUrl,
                "Help and support:",
                SupportUrl,
                "",
                "USE AT YOUR OWN RISK",
                "This is a free project made in spare time. It comes as it is, with",
                "no warranty and no promise of support. I am not responsible for anything",
                "that happens when you use it. If you do not trust it, do not run it.",
                "",
                "OPEN SOURCE (MIT licence)",
                "Do not take my word for it: read the code on GitHub and build the app",
                "yourself. Windows already has the compiler, and the steps are in the README.",
                SourceUrl,
                "",
                "GET THE OFFICIAL VERSION",
                "Install from the Microsoft Store to receive updates.",
                UpdateCheck.StoreWebsite,
                "GitHub releases list the SHA-256 hash for each direct download.",
                SourceUrl + "/releases",
                WebsiteUrl,
                "",
                "Not made by or linked to Sony or Microsoft. PlayStation and Xbox are their",
                "trademarks."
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
