// The table of controllers. The last column picks who appears in the popup: the box in
// its header is for all of them, the indented boxes below are for one controller each.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

class ControllerGrid : DataGridView
{
    const string NotesColumn = "Notes";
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
    readonly ToolTip tips = new ToolTip();
    readonly Dictionary<int, int> dragged = new Dictionary<int, int>(); // widths set by hand
    readonly float scale;
    bool arranging = true; // true while the widths are being set by the program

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

        AddText("Controller");
        AddText("Connection");
        AddText("Battery");
        AddText("Status");
        DataGridViewColumn notes = AddText(NotesColumn);
        notes.ReadOnly = false;
        notes.ToolTipText = "Click to type a note";
        AddText("Updated");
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
            else if (e.ColumnIndex == Columns[PopupColumn].Index) ToggleRow(Rows[e.RowIndex]);
        };
        KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space && CurrentCell != null && CurrentCell.OwningColumn.Name == PopupColumn)
                ToggleRow(CurrentCell.OwningRow);
        };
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

        string time = DateTime.Now.ToString("HH:mm:ss");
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
            row.Cells["Controller"].Value = r.Name + " #" + (i + 1);
            row.Cells["Connection"].Value = r.Connection;
            row.Cells["Battery"].Value = r.Battery;
            row.Cells["Status"].Value = r.State;
            row.Cells["Updated"].Value = time;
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
                if (i == NotesIndex) width = Math.Max(Px(Narrowest[i]), Math.Min(width, Px(LongestNotes)));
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
        if (disposing) tips.Dispose();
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
        PopupSwitch.Text = "All popups";
        PopupSwitch.AutoSize = true;
        PopupSwitch.ThreeState = true;
        PopupSwitch.AutoCheck = false; // the window decides the state after a click
        PopupSwitch.BackColor = SystemColors.Window;
        tips.SetToolTip(PopupSwitch, "Popup for every controller. The boxes below are for one each.");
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
        column.ToolTipText = "Show this controller in the popup";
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
