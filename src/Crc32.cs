// Checksum the controller puts at the end of every Bluetooth report.
using System;

static class Crc32
{
    const uint Polynomial = 0xEDB88320;
    const byte InputReportSeed = 0xA1; // Bluetooth HID header of an input report
    const int ChecksumSize = 4;

    public static bool Matches(byte[] report, int size)
    {
        uint crc = Add(0xFFFFFFFF, InputReportSeed);
        for (int i = 0; i < size - ChecksumSize; i++) crc = Add(crc, report[i]);
        return ~crc == BitConverter.ToUInt32(report, size - ChecksumSize);
    }

    static uint Add(uint crc, byte value)
    {
        crc ^= value;
        for (int bit = 0; bit < 8; bit++)
            crc = (crc & 1) != 0 ? (crc >> 1) ^ Polynomial : crc >> 1;
        return crc;
    }
}
