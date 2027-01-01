// Main window and tray icon. Closing the window only hides it; "Close" in the tray quits.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Security;
using System.Threading.Tasks;
using System.Windows.Forms;

public class BatteryWindow : Form
{
    const int RefreshMs = 5000;
    const string AppName = "Controller Battery";

    readonly string settingsPath;
    readonly NoteStore notes;
    readonly ControllerGrid grid;
    readonly BottomBar bottomBar;
    readonly Timer timer = new Timer();
    readonly NotifyIcon tray = new NotifyIcon();
    readonly ContextMenuStrip trayMenu = new ContextMenuStrip();
    readonly ToolStripMenuItem popupItem = new ToolStripMenuItem("Show battery overlay");
    readonly ToolStripMenuItem moveItem = new ToolStripMenuItem("Move overlay");
    readonly Overlay overlay = new Overlay();
    List<Reading> latest = new List<Reading>();
    PopupChoices choices;
    Form aboutWindow;
    bool scanning;
    bool quitting;
    bool startHidden;  // started with Windows: stay in the tray until asked for
    bool started;
    bool? storeUpdateRequired;
    int fittedWidth;   // width the app last chose; a different one means the user resized

    public BatteryWindow(string settingsPath, bool startHidden = false)
    {
        this.startHidden = startHidden;
        this.settingsPath = settingsPath;
        notes = new NoteStore(Path.Combine(Path.GetDirectoryName(settingsPath), "notes.txt"));
        float scale = Icons.ScreenScale();

        Text = AppName;
        Icon = Icons.App();
        Font = new Font("Segoe UI", 9);
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size((int)(700 * scale), (int)(230 * scale));
        MinimumSize = new Size((int)(640 * scale), (int)(170 * scale));
        StartPosition = FormStartPosition.CenterScreen;

        grid = new ControllerGrid(scale);
        choices = Settings.Load(settingsPath);
        grid.ShowChoices(choices);
        grid.PopupSwitch.Click += delegate { Choose(choices.All(grid.PopupSwitch.CheckState != CheckState.Checked)); };
        grid.PopupTicked = (id, on) => Choose(choices.With(id, on));
        grid.NoteEdited = SaveNote;
        grid.ClockSwitched = FitWidth; // AM/PM times are wider
        bottomBar = new BottomBar(scale);
        bottomBar.Percent = choices.Size;
        bottomBar.SizeChosen = percent => Choose(choices.Resized(percent));
        bottomBar.OpacityPercent = choices.Opacity;
        bottomBar.OpacityChosen = percent => Choose(choices.Faded(percent));
        bottomBar.MoveChosen = SetMoving;
        overlay.Moved = place => Choose(choices.Moved(place));
        bottomBar.AutoStart = Startup.IsOn(Application.ExecutablePath);
        bottomBar.AutoStartChosen = SetAutoStart;

        var aboutButton = new TitleButton(this, scale);
        aboutButton.Click += delegate
        {
            Activate();
            ShowAbout();
        };
        Controls.Add(grid);
        Controls.Add(bottomBar); // added last, so it takes the bottom edge first
        LoadNotes();

        BuildTray();

        timer.Interval = RefreshMs;
        timer.Tick += delegate { Scan(); };
        Shown += delegate
        {
            grid.ClearSelection();
            fittedWidth = Width;
            grid.Arrange(); // rows read while hidden in the tray have not been sized yet
            FitWidth();
            Begin();
            if (Welcome.Needed(DataFolder)) BeginInvoke((Action)ShowWelcome);
            if (StoreStartup.IsPackaged()) CheckForUpdate();
            else if (UpdateCheck.StorePromptNeeded(DataFolder)) BeginInvoke((Action)ShowStoreOffer);
        };
    }

    // Starts watching the controllers, whether or not the window is showing.
    void Begin()
    {
        if (started) return;
        started = true;
        Xbox.Start();
        Scan();
        timer.Start();
    }

    protected override void SetVisibleCore(bool value)
    {
        if (startHidden)
        {
            startHidden = false;
            value = false;
            if (!IsHandleCreated) CreateHandle(); // an early warning box may have made it
            BeginInvoke((Action)Begin);
        }
        base.SetVisibleCore(value);
    }

    string DataFolder
    {
        get { return Path.GetDirectoryName(settingsPath); }
    }

    void ShowWelcome()
    {
        Save(() => Welcome.Done(DataFolder));
        ShowAbout();
    }

    void SetAutoStart(bool on)
    {
        try
        {
            Startup.Set(Application.ExecutablePath, on);
        }
        catch (StartupBlockedException blocked)
        {
            ShowFileError(blocked.Message);
        }
        catch (Exception error)
        {
            if (!IsFileError(error) && !(error is SecurityException)) throw;
            ShowFileError("Could not change the startup setting: " + error.Message);
        }
        bottomBar.AutoStart = Startup.IsOn(Application.ExecutablePath); // show what really happened
    }

    public void Reveal()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
        ShowUpdate();
    }

    async void CheckForUpdate()
    {
        storeUpdateRequired = await UpdateCheck.FindStoreUpdateAsync();
        ShowUpdate();
    }

    void ShowUpdate()
    {
        if (!storeUpdateRequired.HasValue || !Visible || IsDisposed || quitting) return;
        bool required = storeUpdateRequired.Value;
        storeUpdateRequired = null;

        string message = "An update is available in the Microsoft Store.\n\n";
        if (required) message += "You need to update before using the app. ";
        message += "Open the Microsoft Store now?";
        var answer = MessageBox.Show(this, message,
            required ? "Update required" : "Update available",
            MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2);
        if (answer == DialogResult.Yes) UpdateCheck.OpenStore(this);
        if (required) Quit();
    }

    void ShowStoreOffer()
    {
        var answer = MessageBox.Show(this,
            "Install Controller Battery from the Microsoft Store to receive future updates.\n\n" +
            "Open the Store page now?",
            AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2);
        Save(() => UpdateCheck.RememberStorePrompt(DataFolder));
        if (answer == DialogResult.Yes) UpdateCheck.OpenStore(this);
    }

    public void Quit()
    {
        quitting = true;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        grid.EndEdit(); // keep a note that is still being typed
        // The X button hides to the tray. Windows shutdown and Task Manager still close.
        if (!quitting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            tray.Visible = false;
            tray.Dispose();
            trayMenu.Dispose();
            overlay.Dispose();
        }
        base.Dispose(disposing);
    }

    void BuildTray()
    {
        popupItem.Checked = grid.PopupSwitch.CheckState != CheckState.Unchecked;
        // From the tray: hide everything if anything is shown, otherwise show everything.
        popupItem.Click += delegate { Choose(choices.All(!popupItem.Checked)); };

        trayMenu.Items.Add("Open", null, delegate { Reveal(); });
        trayMenu.Items.Add(popupItem);
        moveItem.Click += delegate { SetMoving(!moveItem.Checked); };
        trayMenu.Items.Add(moveItem);
        trayMenu.Items.Add("Reset overlay position", null, delegate { Choose(choices.Moved(OverlayPosition.Default)); });
        trayMenu.Items.Add("About", null, delegate { ShowAbout(); });
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Close", null, delegate { Quit(); });

        tray.Icon = Icon;
        tray.Text = AppName;
        tray.ContextMenuStrip = trayMenu;
        tray.DoubleClick += delegate { Reveal(); };
        tray.Visible = true;
    }

    void ShowAbout()
    {
        if (aboutWindow != null)
        {
            aboutWindow.Activate();
            return;
        }
        using (aboutWindow = About.CreateWindow(Icons.ScreenScale()))
        {
            aboutWindow.ShowDialog();
        }
        aboutWindow = null;
    }

    // Moving makes the overlay clickable so it can be dragged; the box and the tray item follow.
    void SetMoving(bool on)
    {
        bottomBar.Moving = on;
        moveItem.Checked = on;
        overlay.SetMoveMode(on);
    }

    void Choose(PopupChoices next)
    {
        choices = next;
        ShowChoices();
        Save(() => Settings.Save(settingsPath, next));
    }

    // Brings the ticks, the tray menu and the popup in line with the choices.
    void ShowChoices()
    {
        grid.ShowChoices(choices);
        popupItem.Checked = grid.PopupSwitch.CheckState != CheckState.Unchecked;
        overlay.Display(latest, choices);
    }

    void LoadNotes()
    {
        try
        {
            notes.Load();
        }
        catch (Exception error)
        {
            if (!IsFileError(error)) throw;
            ShowFileError("Could not load your notes: " + error.Message);
        }
    }

    void SaveNote(string key, string note)
    {
        Save(() => notes.Set(key, note));
        grid.Arrange(); // a longer or shorter note changes how wide things need to be
        FitWidth();
    }

    void Save(Action write)
    {
        try
        {
            write();
        }
        catch (Exception error)
        {
            if (!IsFileError(error)) throw;
            ShowFileError("Could not save: " + error.Message);
        }
    }

    static bool IsFileError(Exception error)
    {
        return error is IOException || error is UnauthorizedAccessException;
    }

    void ShowFileError(string text)
    {
        MessageBox.Show(this, text, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    // Keeps the window only as wide as the table needs, and always on the screen.
    void FitWidth()
    {
        // Once resized by hand (dragged or snapped), the window keeps that width.
        if (Width != fittedWidth || WindowState != FormWindowState.Normal || grid.Rows.Count == 0) return;
        Rectangle screen = Screen.FromControl(this).WorkingArea;
        int frame = Width - ClientSize.Width;
        int wanted = Math.Max(MinimumSize.Width, Math.Min(grid.PreferredTotal + frame, screen.Width));
        if (wanted == Width) return;

        Width = wanted;
        fittedWidth = Width;
        if (Right > screen.Right) Left = Math.Max(screen.Left, screen.Right - Width);
        grid.Arrange();
    }

    async void Scan()
    {
        if (scanning) return;
        scanning = true;
        try
        {
            var readings = await Task.Run(() => Controllers.Scan());
            if (IsDisposed) return;
            latest = readings;
            grid.EmptyText = "No controller found. Turn it on, or plug it in.\n" +
                             "Still missing? DS4Windows / HidHide may be hiding it.";
        }
        catch (Exception error)
        {
            if (IsDisposed) return;
            latest = new List<Reading>(); // never leave old numbers on screen
            grid.EmptyText = "Error: " + error.Message;
        }
        finally
        {
            scanning = false;
        }
        grid.Display(latest, notes.All);
        ShowChoices();
        FitWidth();
    }
}
