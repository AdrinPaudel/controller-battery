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

    public Reading For(string id, string name)
    {
        return new Reading(Connection, Battery, State, id, name);
    }
}
