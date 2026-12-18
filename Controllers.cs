// Collects every controller that works without extra software.
using System;
using System.Collections.Generic;

public static class Controllers
{
    public static List<Reading> Scan()
    {
        var readings = new List<Reading>(Collect("PlayStation", PlayStation.Scan));
        readings.AddRange(Collect("Xbox", Xbox.Scan));
        return Merge(readings);
    }

    // If one kind of controller cannot be checked, the other is still listed.
    public static List<Reading> Collect(string name, Func<List<Reading>> source)
    {
        try
        {
            return source();
        }
        catch (Exception error)
        {
            string reason = "Check failed: " + error.GetBaseException().Message;
            return new List<Reading>
            {
                new Reading(Reading.NoConnection, Reading.Unknown, reason, "error-" + name, name)
            };
        }
    }

    // A controller on a cable can stay on Bluetooth too, so it appears twice.
    // Keeps one row per controller: a readable battery first, then USB.
    public static List<Reading> Merge(IEnumerable<Reading> readings)
    {
        var merged = new List<Reading>();
        foreach (Reading reading in readings)
        {
            int same = reading.Id == null ? -1 : merged.FindIndex(r => r.Id == reading.Id);
            if (same < 0) merged.Add(reading);
            else if (Rank(reading) > Rank(merged[same])) merged[same] = reading;
        }
        return merged;
    }

    static int Rank(Reading reading)
    {
        return (reading.Battery == Reading.Unknown ? 0 : 2) + (reading.Connection == "USB" ? 1 : 0);
    }
}
