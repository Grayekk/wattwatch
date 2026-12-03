using System.Globalization;

namespace WattWatch.Tests;

/// <summary>Ramki HID zapisane szesnastkowo, jak w logach i nagraniach USB: "B0 03 55 03".</summary>
internal static class Frames
{
    public static byte[] Hex(string s) =>
        s.Split(' ', StringSplitOptions.RemoveEmptyEntries)
         .Select(b => byte.Parse(b, NumberStyles.HexNumber))
         .ToArray();

    public static string ToHex(byte[] r) => string.Join(' ', r.Select(b => b.ToString("X2")));

    /// <summary>Ramka o podanej długości: zera z wpisanymi bajtami na wskazanych pozycjach.</summary>
    public static byte[] Sized(int length, params (int At, byte Value)[] bytes)
    {
        var r = new byte[length];
        foreach (var (at, v) in bytes)
            r[at] = v;
        return r;
    }
}
