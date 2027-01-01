// The user's own note for each controller, one "id<TAB>note" per line.
using System;
using System.Collections.Generic;
using System.IO;

public static class Notes
{
    public static Dictionary<string, string> Load(string path)
    {
        var notes = new Dictionary<string, string>();
        if (!File.Exists(path)) return notes;
        foreach (string line in File.ReadAllLines(path))
        {
            int tab = line.IndexOf('\t');
            if (tab > 0) notes[line.Substring(0, tab)] = line.Substring(tab + 1);
        }
        return notes;
    }

    public static void Save(string path, Dictionary<string, string> notes)
    {
        var lines = new List<string>();
        foreach (var note in notes)
        {
            string text = Clean(note.Value);
            if (text.Length > 0) lines.Add(note.Key + "\t" + text);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        // Written beside the old file and then swapped in, so a crash cannot leave half a file.
        string fresh = path + ".tmp";
        File.WriteAllLines(fresh, lines.ToArray());
        if (File.Exists(path)) File.Replace(fresh, path, null);
        else File.Move(fresh, path);
    }

    static string Clean(string text)
    {
        return (text ?? "").Replace('\t', ' ').Replace("\r", "").Replace('\n', ' ').Trim();
    }
}
