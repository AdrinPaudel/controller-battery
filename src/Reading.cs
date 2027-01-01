// One controller as shown in the window and the popup.
public sealed class Reading
{
    public const string Unknown = "?";
    public const string NoConnection = "-"; // a row that reports a failed check, not a controller

    public readonly string Connection; // USB, Bluetooth, Wired or Wireless
    public readonly string Battery;    // "85%", "Low" or "?"
    public readonly string State;
    public readonly string Id;         // stays the same for one controller, null if unknown
    public readonly string Name;       // PS5, PS4, Xbox...

    public Reading(string connection, string battery, string state, string id = null, string name = null)
    {
        Connection = connection;
        Battery = battery;
        State = state;
        Id = id;
        Name = name;
    }

    // "a1b2c3d4e5f6" as "A1:B2:C3:D4:E5:F6"; null for an id that is not a MAC address.
    public static string Mac(string id)
    {
        if (id == null || id.Length != 12) return null;
        foreach (char c in id)
            if (!System.Uri.IsHexDigit(c)) return null;

        var parts = new string[6];
        for (int i = 0; i < parts.Length; i++) parts[i] = id.Substring(i * 2, 2).ToUpperInvariant();
        return string.Join(":", parts);
    }

    public Reading For(string id, string name)
    {
        return new Reading(Connection, Battery, State, id, name);
    }
}
