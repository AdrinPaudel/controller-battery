// Saves the overlay choices. First line "on" or "off", then "size", "opacity", "corner", "gapx", "gapy" and "monitor" as "key<TAB>value", then "id<TAB>on|off".
using System;
using System.Collections.Generic;
using System.IO;

public static class Settings
{
    const string SizeKey = "size";
    const string OpacityKey = "opacity";
    const string CornerKey = "corner";
    const string GapXKey = "gapx";
    const string GapYKey = "gapy";
    const string MonitorKey = "monitor";

    public static string DefaultPath
    {
        get
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(Folder(appData), "popup.txt");
        }
    }

    // Where choices and notes are kept. Version 1.0.0 called it "PS5Battery"; that folder
    // is renamed once, and used as it is for now if Windows will not let go of it.
    public static string Folder(string appData)
    {
        string folder = Path.Combine(appData, "ControllerBattery");
        string former = Path.Combine(appData, "PS5Battery");
        if (Directory.Exists(folder) || !Directory.Exists(former)) return folder;
        try
        {
            Directory.Move(former, folder);
        }
        catch (IOException) { return former; }
        catch (UnauthorizedAccessException) { return former; }
        return folder;
    }

    // Popup off at normal size, bottom-right, when nothing was saved yet or the file cannot be read.
    public static PopupChoices Load(string path)
    {
        bool defaultOn = false;
        int size = PopupChoices.NormalSize;
        int opacity = PopupChoices.DefaultOpacity;
        int corner = OverlayPosition.BottomRight;
        int gapX = OverlayPosition.DefaultGap;
        int gapY = OverlayPosition.DefaultGap;
        string monitor = null;
        var chosen = new Dictionary<string, bool>();
        try
        {
            if (File.Exists(path))
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    int tab = line.LastIndexOf('\t');
                    if (tab < 0) { defaultOn = line.Trim() == "on"; continue; }

                    string key = line.Substring(0, tab);
                    string value = line.Substring(tab + 1);
                    switch (key)
                    {
                        case SizeKey: Number(value, ref size); break;
                        case OpacityKey: Number(value, ref opacity); break;
                        case CornerKey: Number(value, ref corner); break;
                        case GapXKey: Number(value, ref gapX); break;
                        case GapYKey: Number(value, ref gapY); break;
                        case MonitorKey: monitor = value; break;
                        default: chosen[key] = value == "on"; break;
                    }
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        var position = new OverlayPosition(corner, gapX, gapY, monitor);
        return new PopupChoices(defaultOn, size, opacity, position, chosen);
    }

    static void Number(string text, ref int number)
    {
        int parsed;
        if (int.TryParse(text, out parsed)) number = parsed;
    }

    public static void Save(string path, PopupChoices choices)
    {
        OverlayPosition place = choices.Position;
        var lines = new List<string>
        {
            Word(choices.DefaultOn),
            SizeKey + "\t" + choices.Size,
            OpacityKey + "\t" + choices.Opacity,
            CornerKey + "\t" + place.Corner,
            GapXKey + "\t" + place.GapX,
            GapYKey + "\t" + place.GapY
        };
        if (place.Monitor != null) lines.Add(MonitorKey + "\t" + place.Monitor);
        foreach (var choice in choices.Chosen) lines.Add(choice.Key + "\t" + Word(choice.Value));
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllLines(path, lines.ToArray());
    }

    static string Word(bool on)
    {
        return on ? "on" : "off";
    }
}
