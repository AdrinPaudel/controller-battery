// The table of controllers. The last column picks who appears in the popup: the box in
// its header is for all of them, the indented boxes below are for one controller each.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class ControllerGrid : DataGridView
{
    const string NotesColumn = "Notes";
    const string NameColumn = "Controller";
    const string UpdatedColumn = "Updated";
    const string Hint = "Add note";
    const string PopupColumn = "Popup";
    const int RowIndent = 22;      // row ticks sit to the right of the header tick
    const int LongestNotes = 240;  // wider notes are cut off, with the full text on hover
    const int LongestStatus = 190;
    const int LeftLine = 1;        // the grid line at the left edge takes one pixel

    // Narrowest width of each column, in the order they are added. Popup keeps its own.
    static readonly int[] Narrowest = { 66, 66, 50, 72, 56, 58, 0 };
    // Which columns give up width first when the window is narrow.
    static readonly int[] ShrinkOrder = { 4, 3, 1, 0, 5, 2 };
    const int NotesIndex = 4;

    public readonly CheckBox PopupSwitch = new CheckBox();
    public string EmptyText = "Looking for controllers...";
    public Action<string, string> NoteEdited;  // controller key, new note
    public Action<string, bool> PopupTicked;   // controller id, shown or not
    public Action ClockSwitched;               // the Updated times changed width
    readonly ToolTip tips = new ToolTip();
    readonly ContextMenuStrip addressMenu = new ContextMenuStrip();
    readonly Dictionary<int, int> dragged = new Dictionary<int, int>(); // widths set by hand
    readonly float scale;
    bool arranging = true; // true while the widths are being set by the program
    bool twelveHour;       // the Updated time shows AM/PM instead of 24 hours
    DateTime updated;      // when the rows were last refreshed

    public ControllerGrid(float scale)
    {
        this.scale = scale;
        Dock = DockStyle.Fill;
        BackgroundColor = SystemColors.Window;
        BorderStyle = BorderStyle.None;
        CellBorderStyle = DataGridViewCellBorderStyle.Single; // lines only where there are rows
        AllowUserToAddRows = false;
        AllowUserToDeleteRows = false;
        AllowUserToResizeRows = false;
        RowHeadersVisible = false;
        MultiSelect = false;
        SelectionMode = DataGridViewSelectionMode.CellSelect;
        EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        ColumnHeadersHeight = Px(34);
        RowTemplate.Height = Px(30);
        DefaultCellStyle.SelectionBackColor = Color.FromArgb(225, 238, 252);
        DefaultCellStyle.SelectionForeColor = SystemColors.WindowText;

        AddText(NameColumn);
        AddText("Connection");
        AddText("Battery");
        AddText("Status");
        DataGridViewColumn notes = AddText(NotesColumn);
        notes.ReadOnly = false;
        AddText(UpdatedColumn);
        AddTickColumn();
        BuildHeaderTick();
        arranging = false;

        ColumnWidthChanged += delegate(object sender, DataGridViewColumnEventArgs e)
        {
            if (!arranging) dragged[e.Column.Index] = e.Column.Width;
        };

        CellClick += delegate(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (e.ColumnIndex == Columns[NotesColumn].Index) BeginEdit(false);
            else if (e.ColumnIndex == Columns[NameColumn].Index) ShowAddress(e.RowIndex);
            else if (e.ColumnIndex == Columns[UpdatedColumn].Index) SwitchClock();
            else if (e.ColumnIndex == Columns[PopupColumn].Index) ToggleRow(Rows[e.RowIndex]);
        };
        KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space && CurrentCell != null && CurrentCell.OwningColumn.Name == PopupColumn)
                ToggleRow(CurrentCell.OwningRow);
        };
        CellMouseEnter += delegate(object sender, DataGridViewCellEventArgs e)
        {
            bool clickable = e.RowIndex >= 0 &&
                (e.ColumnIndex == Columns[NameColumn].Index || e.ColumnIndex == Columns[UpdatedColumn].Index);
            Cursor = clickable ? Cursors.Hand : Cursors.Default;
        };
        CellMouseLeave += delegate { Cursor = Cursors.Default; };
        CellEndEdit += delegate(object sender, DataGridViewCellEventArgs e)
        {
            DataGridViewRow row = Rows[e.RowIndex];
            if (NoteEdited != null)
                NoteEdited((string)row.Tag, Convert.ToString(row.Cells[NotesColumn].Value));
        };
    }

    // Updates rows in place, so a note being typed is not lost on refresh.
    public void Display(IList<Reading> readings, IDictionary<string, string> notes)
    {
        var keys = new List<string>();
        for (int i = 0; i < readings.Count; i++) keys.Add(readings[i].Id ?? readings[i].Name + "-" + i);

        // Removing or moving a row would cut off a note being typed, so that waits.
        bool typing = IsCurrentCellInEditMode;
        for (int i = Rows.Count - 1; i >= 0; i--)
        {
            if (keys.Contains((string)Rows[i].Tag)) continue;
            if (!typing) Rows.RemoveAt(i);
            else
            {
                Rows[i].Cells["Battery"].Value = Reading.Unknown;
                Rows[i].Cells["Status"].Value = "Disconnected";
            }
        }

        updated = DateTime.Now;
        string time = ClockText();
        bool added = false;
        for (int i = 0; i < readings.Count; i++)
        {
            Reading r = readings[i];
            DataGridViewRow row = Find(keys[i]);
            if (row == null)
            {
                row = Rows[Rows.Add()];
                row.Tag = keys[i];
                string note;
                row.Cells[NotesColumn].Value = notes.TryGetValue(keys[i], out note) ? note : "";
                added = true;
            }
            // Keep rows in the numbered order.
            if (!typing && row.Index != i)
            {
                Rows.Remove(row);
                Rows.Insert(i, row);
            }
            // Without an id a note or tick could end up on another controller.
            bool known = r.Id != null && r.Connection != Reading.NoConnection;
            row.Cells[NotesColumn].ReadOnly = r.Id == null;
            row.Cells[PopupColumn].Tag = known ? r.Id : null;
            row.Cells[NameColumn].Value = r.Name + " #" + (i + 1);
            row.Cells[NameColumn].ToolTipText = "Click to see its address";
            row.Cells["Connection"].Value = r.Connection;
            row.Cells["Battery"].Value = r.Battery;
            row.Cells["Status"].Value = r.State;
            row.Cells["Updated"].Value = time;
            row.Cells["Updated"].ToolTipText = "Click to switch between AM/PM and 24 hour";
        }
        if (added && !typing) ClearSelection(); // no highlighted cell until you click one
        if (!typing) Arrange();
        Invalidate();
    }

    // Width the table would like, so the window can be no wider than it needs.
    public int PreferredTotal
    {
        get
        {
            int total = LeftLine;
            foreach (int width in Preferred()) total += width;
            return total;
        }
    }

    // Sizes the columns for their content and the room there is.
    public void Arrange()
    {
        if (Columns.Count < Narrowest.Length || !IsHandleCreated) return;
        int[] preferred = Preferred();
        var minimum = new int[preferred.Length];
        for (int i = 0; i < minimum.Length; i++) minimum[i] = Px(Narrowest[i]);
        minimum[minimum.Length - 1] = preferred[preferred.Length - 1];

        int room = ClientSize.Width - LeftLine - (VerticalScrollBar.Visible ? VerticalScrollBar.Width : 0);
        int[] widths = ColumnFit.Widths(preferred, minimum, room, NotesIndex, ShrinkOrder);

        arranging = true;
        for (int i = 0; i < widths.Length; i++) Columns[i].Width = Math.Max(widths[i], Columns[i].MinimumWidth);
        arranging = false;
    }

    int[] Preferred()
    {
        var preferred = new int[Columns.Count];
        for (int i = 0; i < preferred.Length; i++)
        {
            int width;
            if (Columns[i].Name == PopupColumn) width = PopupSwitch.PreferredSize.Width + Px(16);
            else if (dragged.ContainsKey(i)) width = dragged[i];
            else
            {
                width = Columns[i].GetPreferredWidth(DataGridViewAutoSizeColumnMode.AllCells, true) + Px(4);
                if (i == NotesIndex)
                {
                    int hint = TextRenderer.MeasureText(Hint, Font).Width + Px(8);
                    width = Math.Max(hint, Math.Min(width, Px(LongestNotes)));
                }
                if (Columns[i].Name == "Status") width = Math.Min(width, Px(LongestStatus));
            }
            preferred[i] = width;
        }
        return preferred;
    }

    // Ticks the rows and sets the header box: ticked, empty, or filled when only some are.
    public void ShowChoices(PopupChoices choices)
    {
        int on = 0;
        foreach (DataGridViewRow row in Rows)
        {
            bool shown = choices.IsOn((string)row.Cells[PopupColumn].Tag);
            row.Cells[PopupColumn].Value = shown;
            if (shown) on++;
        }

        if (Rows.Count == 0) PopupSwitch.CheckState = choices.DefaultOn ? CheckState.Checked : CheckState.Unchecked;
        else if (on == 0) PopupSwitch.CheckState = CheckState.Unchecked;
        else PopupSwitch.CheckState = on == Rows.Count ? CheckState.Checked : CheckState.Indeterminate;
    }

    // The refresh time as shown, with its style in brackets: 14:05:09 (24HR) or 2:05:09 (PM).
    public string ClockText()
    {
        if (!twelveHour) return updated.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " (24HR)";
        return updated.ToString("h:mm:ss", CultureInfo.InvariantCulture) + " (" + (updated.Hour < 12 ? "AM" : "PM") + ")";
    }

    // A click on an Updated time flips every row between AM/PM and 24 hour.
    public void SwitchClock()
    {
        twelveHour = !twelveHour;
        string time = ClockText();
        foreach (DataGridViewRow row in Rows) row.Cells[UpdatedColumn].Value = time;
        if (!IsCurrentCellInEditMode) Arrange();
        if (ClockSwitched != null) ClockSwitched();
    }

    // What an empty note cell says, or null when it shows the note itself.
    public string HintFor(int rowIndex)
    {
        DataGridViewCell cell = Rows[rowIndex].Cells[NotesColumn];
        return cell.ReadOnly || Convert.ToString(cell.Value).Length > 0 ? null : Hint;
    }

    public IList<string> AddressLines(int rowIndex)
    {
        string mac = Reading.Mac((string)Rows[rowIndex].Tag);
        if (mac == null) return new[] { "Windows does not give an address for this controller" };
        return new[] { "MAC address: " + mac, "Note and overlay are remembered for specific MAC addresses" };
    }

    // The menu for a controller's name: the address line copies the address when clicked.
    public IList<ToolStripItem> AddressItems(int rowIndex)
    {
        string mac = Reading.Mac((string)Rows[rowIndex].Tag);
        IList<string> lines = AddressLines(rowIndex);
        var items = new List<ToolStripItem>();
        for (int i = 0; i < lines.Count; i++)
        {
            var item = new ToolStripMenuItem(lines[i]) { Enabled = false };
            if (mac != null && i == 0)
            {
                item.Enabled = true;
                item.ToolTipText = "Click to copy";
                item.Click += delegate { Copy(mac); };
            }
            items.Add(item);
        }
        return items;
    }

    void ShowAddress(int rowIndex)
    {
        addressMenu.Items.Clear();
        addressMenu.ShowItemToolTips = true;
        foreach (ToolStripItem item in AddressItems(rowIndex)) addressMenu.Items.Add(item);

        Rectangle cell = GetCellDisplayRectangle(Columns[NameColumn].Index, rowIndex, false);
        addressMenu.Show(this, new Point(cell.Left, cell.Bottom));
    }

    void Copy(string text)
    {
        try
        {
            Clipboard.SetText(text);
        }
        catch (ExternalException)
        {
            MessageBox.Show(this, "Another program is using the clipboard. Try again.", "Controller Battery");
        }
    }

    // The hint is only drawn, never stored, so it cannot be saved as a note.
    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
    {
        base.OnCellPainting(e);
        if (e.RowIndex < 0 || e.ColumnIndex != NotesIndex || HintFor(e.RowIndex) == null) return;
        if (IsCurrentCellInEditMode && CurrentCell.RowIndex == e.RowIndex && CurrentCell.ColumnIndex == e.ColumnIndex)
            return;

        e.Paint(e.CellBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
        var area = new Rectangle(e.CellBounds.X + Px(3), e.CellBounds.Y, e.CellBounds.Width - Px(4), e.CellBounds.Height);
        TextRenderer.DrawText(e.Graphics, Hint, e.CellStyle.Font, area, SystemColors.GrayText,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        e.Handled = true;
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        Arrange();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        PlaceHeaderTick(); // here the columns are sure to have their final place
        if (Rows.Count > 0) return;
        var area = new Rectangle(0, ColumnHeadersHeight, ClientSize.Width, ClientSize.Height - ColumnHeadersHeight);
        TextRenderer.DrawText(e.Graphics, EmptyText, Font, area, SystemColors.GrayText,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            tips.Dispose();
            addressMenu.Dispose();
        }
        base.Dispose(disposing);
    }

    void ToggleRow(DataGridViewRow row)
    {
        var id = (string)row.Cells[PopupColumn].Tag;
        if (id == null || PopupTicked == null) return;
        PopupTicked(id, !Convert.ToBoolean(row.Cells[PopupColumn].Value));
    }

    void BuildHeaderTick()
    {
        PopupSwitch.Text = "All overlay";
        PopupSwitch.AutoSize = true;
        PopupSwitch.ThreeState = true;
        PopupSwitch.AutoCheck = false; // the window decides the state after a click
        PopupSwitch.BackColor = SystemColors.Window;
        tips.SetToolTip(PopupSwitch, "Overlay for every controller. The boxes below are for one each.");
        Controls.Add(PopupSwitch);
    }

    void PlaceHeaderTick()
    {
        Rectangle cell = GetCellDisplayRectangle(Columns[PopupColumn].Index, -1, false);
        if (cell.Width == 0) return;
        var place = new Point(cell.X + Px(6), cell.Y + (cell.Height - PopupSwitch.Height) / 2);
        if (PopupSwitch.Location != place) PopupSwitch.Location = place;
    }

    DataGridViewColumn AddText(string name)
    {
        return AddColumn(new DataGridViewTextBoxColumn(), name, name);
    }

    void AddTickColumn()
    {
        DataGridViewColumn column = AddColumn(new DataGridViewCheckBoxColumn(), PopupColumn, "");
        column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        column.DefaultCellStyle.Padding = new Padding(Px(RowIndent), 0, 0, 0);
        column.ToolTipText = "Overlay this controller";
    }

    DataGridViewColumn AddColumn(DataGridViewColumn column, string name, string header)
    {
        column.Name = name;
        column.HeaderText = header;
        column.ReadOnly = true;
        column.SortMode = DataGridViewColumnSortMode.NotSortable;
        Columns.Add(column);
        return column;
    }

    DataGridViewRow Find(string key)
    {
        foreach (DataGridViewRow row in Rows)
            if ((string)row.Tag == key) return row;
        return null;
    }

    int Px(int size)
    {
        return (int)Math.Round(size * scale);
    }
}
