// Shares the table's width between its columns.
using System;

public static class ColumnFit
{
    // Each column gets the width its content needs. Spare space goes to the flexible
    // column. When space is short, columns shrink in the given order, down to their minimum.
    public static int[] Widths(int[] preferred, int[] minimum, int available, int flexible, int[] shrinkOrder)
    {
        var widths = new int[preferred.Length];
        int total = 0;
        for (int i = 0; i < widths.Length; i++)
        {
            widths[i] = Math.Max(preferred[i], minimum[i]);
            total += widths[i];
        }

        if (available >= total)
        {
            widths[flexible] += available - total;
            return widths;
        }

        int missing = total - available;
        foreach (int i in shrinkOrder)
        {
            int taken = Math.Min(missing, widths[i] - minimum[i]);
            widths[i] -= taken;
            missing -= taken;
        }
        return widths;
    }
}
