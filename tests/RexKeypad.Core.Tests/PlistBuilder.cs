using System.Buffers.Binary;
using System.Text;

namespace RexKeypad.Tests;

// Writes small binary property lists byte by byte, so a test can make a file
// the reader must refuse: a huge count, a date out of range, a repeated
// reference. References and table entries are 4 bytes unless the trailer is
// made to claim otherwise.
internal sealed class PlistBuilder
{
    private readonly List<byte[]> objects = [];

    public int String(string text)
    {
        var body = Encoding.ASCII.GetBytes(text);
        return Add([.. Marker(0x50, body.Length), .. body]);
    }

    public int Date(double seconds)
    {
        var bytes = new byte[9];
        bytes[0] = 0x33;
        BinaryPrimitives.WriteDoubleBigEndian(bytes.AsSpan(1), seconds);
        return Add(bytes);
    }

    public int Array(params int[] items) => Add([.. Marker(0xA0, items.Length), .. References(items)]);

    public int Dictionary(int[] keys, int[] values) =>
        Add([.. Marker(0xD0, keys.Length), .. References(keys), .. References(values)]);

    // A dictionary whose header says `count` pairs while the body holds only
    // the references given.
    public int DictionaryClaiming(long count, int[] keys, int[] values) =>
        Add([0xDF, 0x13, .. BigEndian(count, 8), .. References(keys), .. References(values)]);

    public byte[] Build(int top, long? objectCount = null, int offsetSize = 4)
    {
        var file = new List<byte>("bplist00"u8.ToArray());
        var offsets = new List<long>();
        foreach (var o in objects)
        {
            offsets.Add(file.Count);
            file.AddRange(o);
        }
        var tableOffset = file.Count;
        foreach (var offset in offsets) file.AddRange(BigEndian(offset, offsetSize));
        file.AddRange(new byte[6]);
        file.Add((byte)offsetSize);
        file.Add(4);
        file.AddRange(BigEndian(objectCount ?? objects.Count, 8));
        file.AddRange(BigEndian(top, 8));
        file.AddRange(BigEndian(tableOffset, 8));
        return [.. file];
    }

    private int Add(byte[] bytes)
    {
        objects.Add(bytes);
        return objects.Count - 1;
    }

    // Counts of 15 or more follow the marker as a 4-byte integer object.
    private static byte[] Marker(byte kind, int count) =>
        count < 15 ? [(byte)(kind | count)] : [(byte)(kind | 0xF), 0x12, .. BigEndian(count, 4)];

    private static byte[] References(int[] items) => [.. items.SelectMany(i => BigEndian(i, 4))];

    private static byte[] BigEndian(long value, int size) =>
        [.. Enumerable.Range(0, size).Select(i => (byte)(value >> (8 * (size - 1 - i))))];
}
