// Saves the popup choices. First line "on" or "off", then "size<TAB>n" and "id<TAB>on|off".
using System;
using System.Collections.Generic;
using System.IO;

public static class Settings
{
    const string SizeKey = "size";

    public static string DefaultPath
    {
        get
        {
            // The folder keeps the app's first name so earlier choices are not lost.
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "PS5Battery", "popup.txt");
        }
    }

    // Popup off at normal size when nothing was saved yet or the file cannot be read.
    public static PopupChoices Load(string path)
    {
        bool defaultOn = false;
        int size = PopupChoices.NormalSize;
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
                    int number;
                    if (key != SizeKey) chosen[key] = value == "on";
                    else if (int.TryParse(value, out number)) size = number;
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return new PopupChoices(defaultOn, size, chosen);
    }

    public static void Save(string path, PopupChoices choices)
    {
        var lines = new List<string> { Word(choices.DefaultOn), SizeKey + "\t" + choices.Size };
        foreach (var choice in choices.Chosen) lines.Add(choice.Key + "\t" + Word(choice.Value));
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllLines(path, lines.ToArray());
    }

    static string Word(bool on)
    {
        return on ? "on" : "off";
    }
}
