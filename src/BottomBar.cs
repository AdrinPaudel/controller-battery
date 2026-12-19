// Slim bar under the table: "Start with Windows" at the left, the popup size at the right.
using System;
using System.Drawing;
using System.Windows.Forms;

class BottomBar : Panel
{
    const int Step = 10; // one slider step in percent

    public readonly TrackBar Slider = new TrackBar();
    public readonly CheckBox StartBox = new CheckBox();
    public Action<int> SizeChosen;       // called when the user moves the slider
    public Action<bool> AutoStartChosen; // called when the user ticks or unticks
    readonly Label readout = new Label();
    bool setting;

    public BottomBar(float scale)
    {
        Func<int, int> px = size => (int)Math.Round(size * scale);
        Dock = DockStyle.Bottom;
        Height = px(32);
        Padding = new Padding(px(8), 0, 0, 0);

        StartBox.Text = "Start with Windows";
        StartBox.AutoSize = true;
        StartBox.Location = new Point(px(8), px(7));
        StartBox.CheckedChanged += delegate
        {
            if (!setting && AutoStartChosen != null) AutoStartChosen(StartBox.Checked);
        };

        Slider.AutoSize = false;
        Slider.TickStyle = TickStyle.None;
        Slider.Minimum = PopupChoices.SmallestSize / Step;
        Slider.Maximum = PopupChoices.LargestSize / Step;
        Slider.Value = PopupChoices.NormalSize / Step;
        Slider.Size = new Size(px(120), px(26));
        Slider.Margin = new Padding(0, px(4), 0, 0);
        Slider.ValueChanged += delegate
        {
            ShowReadout();
            if (!setting && SizeChosen != null) SizeChosen(Percent);
        };

        readout.Size = new Size(px(44), px(30));
        readout.TextAlign = ContentAlignment.MiddleLeft;
        readout.Margin = new Padding(0, 0, px(4), 0);

        var caption = new Label();
        caption.Text = "Overlay size";
        caption.AutoSize = true;
        caption.Margin = new Padding(0, px(8), 0, 0);

        var sizes = new FlowLayoutPanel();
        sizes.Dock = DockStyle.Right;
        sizes.AutoSize = true;
        sizes.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        sizes.WrapContents = false;
        sizes.Controls.Add(caption);
        sizes.Controls.Add(Slider);
        sizes.Controls.Add(readout);

        Controls.Add(StartBox);
        Controls.Add(sizes);
        ShowReadout();
    }

    public int Percent
    {
        get { return Slider.Value * Step; }
        set { Quietly(() => Slider.Value = value / Step); }
    }

    public bool AutoStart
    {
        get { return StartBox.Checked; }
        set { Quietly(() => StartBox.Checked = value); }
    }

    public string Readout
    {
        get { return readout.Text; }
    }

    // Changes made by the program are not reported back as choices.
    void Quietly(Action change)
    {
        setting = true;
        change();
        setting = false;
    }

    void ShowReadout()
    {
        readout.Text = Percent + "%";
    }
}
