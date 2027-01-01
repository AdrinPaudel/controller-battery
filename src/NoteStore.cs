// Notes held in memory and on disk. Saved notes are never overwritten unread.
using System.Collections.Generic;

public sealed class NoteStore
{
    readonly string path;
    Dictionary<string, string> notes = new Dictionary<string, string>();
    bool loaded;

    public NoteStore(string path)
    {
        this.path = path;
    }

    public IDictionary<string, string> All
    {
        get { return notes; }
    }

    // Throws a file error when the file cannot be read; Set then tries again.
    public void Load()
    {
        var merged = Notes.Load(path);
        foreach (var note in notes) merged[note.Key] = note.Value; // typed since start-up
        notes = merged;
        loaded = true;
    }

    public void Set(string key, string note)
    {
        var updated = new Dictionary<string, string>(notes);
        updated[key] = note;
        notes = updated;
        if (!loaded) Load(); // nothing is written until the old notes are known
        Notes.Save(path, notes);
    }
}
