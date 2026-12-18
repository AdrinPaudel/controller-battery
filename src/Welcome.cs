// Remembers that the About window was shown the first time the app was opened.
using System.IO;

public static class Welcome
{
    const string Marker = "welcomed.txt";

    public static bool Needed(string folder)
    {
        return !File.Exists(Path.Combine(folder, Marker));
    }

    public static void Done(string folder)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, Marker), "");
    }
}
