// What the popup shows for one controller.
using System.Drawing;

public sealed class Badge
{
    const int LowPercent = 15;
    const int MediumPercent = 35;

    public readonly int Number;   // same number as in the window
    public readonly string Label; // "85%", "Low" or "?"
    public readonly int Level;    // how full to draw the battery, -1 when unknown
    public readonly bool Charging;
    public readonly bool Full;

    Badge(int number, string label, int level, bool charging, bool full)
    {
        Number = number;
        Label = label;
        Level = level;
        Charging = charging;
        Full = full;
    }

    public Color Color
    {
        get
        {
            if (Level <= LowPercent) return Color.Tomato;
            return Level <= MediumPercent ? Color.Orange : Color.LimeGreen;
        }
    }

    public static Badge From(Reading reading, int number)
    {
        return new Badge(number, reading.Battery, LevelOf(reading.Battery),
            reading.State == "Charging", reading.State == "Fully charged");
    }

    static int LevelOf(string battery)
    {
        switch (battery)
        {
            case "Empty": return 5;
            case "Low": return 25;
            case "Medium": return 60;
            case "Full": return 100;
        }
        int percent;
        return int.TryParse(battery.TrimEnd('%'), out percent) ? percent : -1;
    }
}
