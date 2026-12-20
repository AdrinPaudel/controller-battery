// Slim bar under the table: "Start with Windows" and "Move overlay" at the left, the overlay size and opacity at the right.
using System;
using System.Drawing;
using System.Windows.Forms;

class BottomBar : Panel
{
    const int Step = 10; // one slider step in percent

    public readonly TrackBar Slider = new TrackBar();        // overlay size
    public readonly TrackBar OpacitySlider = new TrackBar(); // overlay opacity
    public readonly CheckBox StartBox = new CheckBox();
    public readonly CheckBox MoveBox = new CheckBox();
    public Action<int> SizeChosen;       // called when the user moves the size slider
    public Action<int> OpacityChosen;    // called when the user moves the opacity slider
    public Action<bool> AutoStartChosen; // called when the user ticks or unticks
    public Action<bool> MoveChosen;      // called when the user ticks or unticks "Move overlay"
    readonly Label readout = new Label();
    readonly Label opacityReadout = new Label();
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

        MoveBox.Text = "Move overlay";
        MoveBox.AutoSize = true;
        MoveBox.Location = new Point(StartBox.Left + StartBox.PreferredSize.Width + px(14), px(7));
        MoveBox.CheckedChanged += delegate
        {
            if (!setting && MoveChosen != null) MoveChosen(MoveBox.Checked);
        };

        SetUpSlider(Slider, readout, px, PopupChoices.SmallestSize, PopupChoices.LargestSize, PopupChoices.NormalSize,
            delegate(int percent) { if (SizeChosen != null) SizeChosen(percent); });
        SetUpSlider(OpacitySlider, opacityReadout, px, PopupChoices.SmallestOpacity, PopupChoices.LargestOpacity,
            PopupChoices.DefaultOpacity, delegate(int percent) { if (OpacityChosen != null) OpacityChosen(percent); });

        var sliders = new FlowLayoutPanel();
        sliders.Dock = DockStyle.Right;
        sliders.AutoSize = true;
        sliders.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        sliders.WrapContents = false;
        sliders.Controls.Add(Caption("Overlay size", px));
        sliders.Controls.Add(Slider);
        sliders.Controls.Add(readout);
        sliders.Controls.Add(Caption("Opacity", px));
        sliders.Controls.Add(OpacitySlider);
        sliders.Controls.Add(opacityReadout);

        Controls.Add(StartBox);
        Controls.Add(MoveBox);
        Controls.Add(sliders);
        ShowReadouts();
    }

    public int Percent
    {
        get { return Slider.Value * Step; }
        set { Quietly(() => Slider.Value = value / Step); }
    }

    public int OpacityPercent
    {
        get { return OpacitySlider.Value * Step; }
        set { Quietly(() => OpacitySlider.Value = value / Step); }
    }

    public bool AutoStart
    {
        get { return StartBox.Checked; }
        set { Quietly(() => StartBox.Checked = value); }
    }

    public bool Moving
    {
        get { return MoveBox.Checked; }
        set { Quietly(() => MoveBox.Checked = value); }
    }

    public string Readout
    {
        get { return readout.Text; }
    }

    public string OpacityReadout
    {
        get { return opacityReadout.Text; }
    }

    void SetUpSlider(TrackBar slider, Label label, Func<int, int> px, int smallest, int largest, int start,
        Action<int> chosen)
    {
        slider.AutoSize = false;
        slider.TickStyle = TickStyle.None;
        slider.Minimum = smallest / Step;
        slider.Maximum = largest / Step;
        slider.Value = start / Step;
        slider.Size = new Size(px(75), px(26));
        slider.Margin = new Padding(0, px(4), 0, 0);
        slider.ValueChanged += delegate
        {
            ShowReadouts();
            if (!setting) chosen(slider.Value * Step);
        };

        label.Size = new Size(px(40), px(30));
        label.TextAlign = ContentAlignment.MiddleLeft;
        label.Margin = new Padding(0, 0, px(4), 0);
    }

    static Label Caption(string text, Func<int, int> px)
    {
        var caption = new Label();
        caption.Text = text;
        caption.AutoSize = true;
        caption.Margin = new Padding(0, px(8), 0, 0);
        return caption;
    }

    // Changes made by the program are not reported back as choices.
    void Quietly(Action change)
    {
        setting = true;
        change();
        setting = false;
    }

    void ShowReadouts()
    {
        readout.Text = Percent + "%";
        opacityReadout.Text = OpacityPercent + "%";
    }
}
