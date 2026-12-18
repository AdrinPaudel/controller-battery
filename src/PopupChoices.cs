// Which controllers appear in the popup, and how big it is. Changes return a new copy.
using System;
using System.Collections.Generic;

public sealed class PopupChoices
{
    public const int SmallestSize = 60;  // percent
    public const int NormalSize = 100;
    public const int LargestSize = 200;

    public readonly bool DefaultOn; // for controllers that were never ticked or unticked
    public readonly int Size;
    readonly Dictionary<string, bool> chosen;

    public PopupChoices(bool defaultOn, int size, IDictionary<string, bool> chosen)
    {
        DefaultOn = defaultOn;
        Size = Math.Max(SmallestSize, Math.Min(LargestSize, size));
        this.chosen = chosen == null
            ? new Dictionary<string, bool>()
            : new Dictionary<string, bool>(chosen);
    }

    public IDictionary<string, bool> Chosen
    {
        get { return new Dictionary<string, bool>(chosen); }
    }

    public bool IsOn(string id)
    {
        bool on;
        return id != null && chosen.TryGetValue(id, out on) ? on : DefaultOn;
    }

    public PopupChoices With(string id, bool on)
    {
        var next = new Dictionary<string, bool>(chosen);
        next[id] = on;
        return new PopupChoices(DefaultOn, Size, next);
    }

    // The header tick box: everything on or off, including controllers seen later.
    public PopupChoices All(bool on)
    {
        return new PopupChoices(on, Size, null);
    }

    public PopupChoices Resized(int size)
    {
        return new PopupChoices(DefaultOn, size, chosen);
    }
}
