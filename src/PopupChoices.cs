// Which controllers appear in the overlay, and how big, how see-through and where it is.
// Changes return a new copy.
using System;
using System.Collections.Generic;

public sealed class PopupChoices
{
    public const int SmallestSize = 60;  // percent
    public const int NormalSize = 100;
    public const int LargestSize = 200;
    public const int SmallestOpacity = 10; // percent; very faint, but the user asked for it
    public const int DefaultOpacity = 80;
    public const int LargestOpacity = 100;

    public readonly bool DefaultOn; // for controllers that were never ticked or unticked
    public readonly int Size;
    public readonly int Opacity;
    public readonly OverlayPosition Position;
    readonly Dictionary<string, bool> chosen;

    public PopupChoices(bool defaultOn, int size, IDictionary<string, bool> chosen)
        : this(defaultOn, size, DefaultOpacity, OverlayPosition.Default, chosen)
    {
    }

    public PopupChoices(bool defaultOn, int size, int opacity, IDictionary<string, bool> chosen)
        : this(defaultOn, size, opacity, OverlayPosition.Default, chosen)
    {
    }

    public PopupChoices(bool defaultOn, int size, int opacity, OverlayPosition position,
        IDictionary<string, bool> chosen)
    {
        DefaultOn = defaultOn;
        Size = Math.Max(SmallestSize, Math.Min(LargestSize, size));
        Opacity = Math.Max(SmallestOpacity, Math.Min(LargestOpacity, opacity));
        Position = position ?? OverlayPosition.Default;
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
        return new PopupChoices(DefaultOn, Size, Opacity, Position, next);
    }

    // The header tick box: everything on or off, including controllers seen later.
    public PopupChoices All(bool on)
    {
        return new PopupChoices(on, Size, Opacity, Position, null);
    }

    public PopupChoices Resized(int size)
    {
        return new PopupChoices(DefaultOn, size, Opacity, Position, chosen);
    }

    public PopupChoices Faded(int opacity)
    {
        return new PopupChoices(DefaultOn, Size, opacity, Position, chosen);
    }

    public PopupChoices Moved(OverlayPosition position)
    {
        return new PopupChoices(DefaultOn, Size, Opacity, position, chosen);
    }
}
