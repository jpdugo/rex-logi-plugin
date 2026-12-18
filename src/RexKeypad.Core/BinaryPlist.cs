using System.Buffers.Binary;
using System.Text;

namespace RexKeypad;

// The bytes are not a binary property list this reader understands.
public sealed class PlistFormatException(string message) : Exception(message);

// A reader for Apple's binary property list format (`bplist00`), which is how
// macOS stores an app's preferences. It has no library behind it, like the PNG
// encoder, so the plugin stays one file with no dependencies.
//
// Nothing is decoded until it is asked for: a node is a reference into the
// file, and reading one value touches only the bytes on the way to it. So a
// caller that wants one list never decodes the rest of the file. It knows
// dictionaries, arrays, strings and dates; any other value is a node whose
// readers return nothing.
public sealed class BinaryPlist
{
    private const int HeaderLength = 8;
    private const int TrailerLength = 32;
    private const int ExtendedCount = 0xF;

    // A receipt takes about twenty steps to read, and Rex's list of them only
    // grows, so the cap has to clear the largest list a file under the size
    // limit can hold. A crafted file can still make every lookup walk a
    // million keys; that is what the cap stops, within a fraction of a second.
    private const int StepBudget = 2_000_000;

    // Dates count seconds from the start of 2001, UTC.
    private static readonly DateTimeOffset Epoch = new(2001, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly byte[] data;
    private readonly int offsetSize;
    private readonly int referenceSize;
    private readonly long objectCount;
    private readonly long tableOffset;
    private int steps;

    private BinaryPlist(byte[] data, int offsetSize, int referenceSize, long objectCount, long tableOffset)
    {
        this.data = data;
        this.offsetSize = offsetSize;
        this.referenceSize = referenceSize;
        this.objectCount = objectCount;
        this.tableOffset = tableOffset;
    }

    public static PlistNode Parse(byte[] data)
    {
        if (data.Length < HeaderLength + TrailerLength || !data.AsSpan(0, HeaderLength).SequenceEqual("bplist00"u8))
        {
            throw new PlistFormatException("not a binary property list");
        }
        var trailer = data.AsSpan(data.Length - TrailerLength);
        var plist = new BinaryPlist(
            data,
            offsetSize: trailer[6],
            referenceSize: trailer[7],
            objectCount: (long)BinaryPrimitives.ReadUInt64BigEndian(trailer[8..]),
            tableOffset: (long)BinaryPrimitives.ReadUInt64BigEndian(trailer[24..]));
        var top = (long)BinaryPrimitives.ReadUInt64BigEndian(trailer[16..]);
        // The table has to fit between its start and the trailer. The count is
        // divided, not multiplied, so a huge one cannot wrap around to a small size.
        if (plist.offsetSize is < 1 or > 8 || plist.referenceSize is < 1 or > 8 || plist.objectCount < 1
            || plist.tableOffset < HeaderLength
            || plist.tableOffset > data.Length - TrailerLength
            || plist.objectCount > (data.Length - TrailerLength - plist.tableOffset) / plist.offsetSize)
        {
            throw new PlistFormatException("the trailer does not describe this file");
        }
        return new PlistNode(plist, plist.OffsetOf(top));
    }

    private void Spend(long cost)
    {
        steps += (int)Math.Min(cost, StepBudget);
        if (steps > StepBudget) throw new PlistFormatException("the file takes too much work to read");
    }

    // A container's count has to fit the file, with perItem references to each
    // item, so the positions computed from it cannot overflow.
    private void CheckCount(long count, long body, int perItem)
    {
        if (count > (data.Length - body) / referenceSize / perItem) throw new PlistFormatException("the file ends early");
    }

    private long OffsetOf(long reference)
    {
        if (reference < 0 || reference >= objectCount) throw new PlistFormatException("a reference is past the last object");
        var offset = ReadNumber(tableOffset + reference * offsetSize, offsetSize);
        if (offset < HeaderLength || offset >= tableOffset) throw new PlistFormatException("an object lies outside the file");
        return offset;
    }

    private ReadOnlySpan<byte> Bytes(long offset, long length)
    {
        if (offset < 0 || length < 0 || offset > data.Length - length) throw new PlistFormatException("the file ends early");
        return data.AsSpan((int)offset, (int)length);
    }

    private long ReadNumber(long offset, int size)
    {
        long value = 0;
        foreach (var b in Bytes(offset, size)) value = (value << 8) | b;
        if (value < 0) throw new PlistFormatException("a number is too large");
        return value;
    }

    // An object's first byte holds its kind and, for a container or a string,
    // its length. A length of 15 or more follows as an integer object.
    private (int Kind, long Count, long Body) Header(long offset)
    {
        var marker = Bytes(offset, 1)[0];
        var count = (long)(marker & 0xF);
        var body = offset + 1;
        if (count == ExtendedCount && marker >> 4 is 0x5 or 0x6 or 0xA or 0xD)
        {
            var sizeMarker = Bytes(body, 1)[0];
            if (sizeMarker >> 4 != 0x1) throw new PlistFormatException("a length is not an integer");
            var size = 1 << (sizeMarker & 0xF);
            if (size > 8) throw new PlistFormatException("a length is too large");
            count = ReadNumber(body + 1, size);
            body += 1 + size;
        }
        return (marker >> 4, count, body);
    }

    internal string? StringAt(long offset)
    {
        var (kind, count, body) = Header(offset);
        // Decoding costs by the length, so a long string read again and again adds up.
        Spend(1 + count / 16);
        return kind switch
        {
            0x5 => Encoding.ASCII.GetString(Bytes(body, count)),
            0x6 => Encoding.BigEndianUnicode.GetString(Bytes(body, checked(count * 2))),
            _ => null,
        };
    }

    internal DateTimeOffset? DateAt(long offset)
    {
        if (Bytes(offset, 1)[0] != 0x33) return null;
        var seconds = BinaryPrimitives.ReadDoubleBigEndian(Bytes(offset + 1, 8));
        // Beyond this the ticks do not fit a long; short of it, a date can
        // still be before year 1 or after year 9999, which AddTicks refuses.
        if (!(Math.Abs(seconds) < 1e11)) throw new PlistFormatException("a date is out of range");
        try
        {
            return Epoch.AddTicks((long)Math.Round(seconds * TimeSpan.TicksPerSecond));
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new PlistFormatException("a date is out of range");
        }
    }

    internal PlistNode? ValueAt(long offset, string key)
    {
        var (kind, count, body) = Header(offset);
        if (kind != 0xD) throw new PlistFormatException("a dictionary was expected");
        CheckCount(count, body, 2);
        for (long i = 0; i < count; i++)
        {
            Spend(1);
            if (KeyAt(OffsetOf(ReadNumber(body + i * referenceSize, referenceSize)), key))
            {
                return new PlistNode(this, OffsetOf(ReadNumber(body + (count + i) * referenceSize, referenceSize)));
            }
        }
        return null;
    }

    // Whether the string at this offset is the key. Its length is compared
    // first, so a key that cannot match is never decoded.
    private bool KeyAt(long offset, string key)
    {
        var (kind, count, _) = Header(offset);
        return kind is 0x5 or 0x6 && count == key.Length && StringAt(offset) == key;
    }

    internal IEnumerable<PlistNode> ItemsAt(long offset)
    {
        var (kind, count, body) = Header(offset);
        if (kind != 0xA) throw new PlistFormatException("an array was expected");
        CheckCount(count, body, 1);
        for (long i = 0; i < count; i++)
        {
            Spend(1);
            yield return new PlistNode(this, OffsetOf(ReadNumber(body + i * referenceSize, referenceSize)));
        }
    }
}

// One value of a binary property list. Asking a value for something it is not
// gives null from the string and date readers, and throws from the container
// readers, since a caller that walks into the wrong kind has the wrong file.
public readonly struct PlistNode
{
    private readonly BinaryPlist plist;
    private readonly long offset;

    internal PlistNode(BinaryPlist plist, long offset)
    {
        this.plist = plist;
        this.offset = offset;
    }

    public PlistNode? Get(string key) => plist.ValueAt(offset, key);

    public IEnumerable<PlistNode> Items() => plist.ItemsAt(offset);

    public string? AsString() => plist.StringAt(offset);

    public DateTimeOffset? AsDate() => plist.DateAt(offset);
}
