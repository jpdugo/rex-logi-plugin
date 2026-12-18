namespace RexKeypad.Tests;

// The fixture has the shape of the Rex app's preferences file, written by
// Python's plistlib with made-up ids, times and text. Its root has more than
// 14 keys, its block ids are longer than 14 bytes and one value needs UTF-16,
// so the long-length and both string forms are read.
public class BinaryPlistTests
{
    private static byte[] Preferences =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "rex-preferences.plist"));

    private static List<PlistNode> Receipts(byte[] data) =>
        BinaryPlist.Parse(data).Get("Workspace.programActivitySeen")!.Value.Get("receipts")!.Value.Items().ToList();

    [Fact]
    public void TheReceiptsComeOutWithTheirBlockRecordAndTimeToTheMillisecond()
    {
        var receipts = Receipts(Preferences);

        Assert.Equal(16, receipts.Count);
        Assert.Equal("block:01a00000-0000-7000-8000-000000000004", receipts[0].Get("block")?.AsString());
        Assert.Equal("", receipts[0].Get("record")?.AsString());
        Assert.Equal(new DateTimeOffset(2026, 12, 15, 17, 49, 39, 360, TimeSpan.Zero), receipts[0].Get("date")?.AsDate());
        Assert.Equal("leaf/reader", receipts[1].Get("record")?.AsString());
        Assert.Equal(new DateTimeOffset(2026, 12, 16, 10, 15, 0, 500, TimeSpan.Zero), receipts[15].Get("date")?.AsDate());
    }

    [Fact]
    public void ATextValueOutsideAsciiIsRead()
    {
        Assert.Equal("Test’s MacBook Pro", BinaryPlist.Parse(Preferences).Get("Workspace.deviceLabel")?.AsString());
    }

    [Fact]
    public void AKeyTheDictionaryDoesNotHaveIsNull()
    {
        Assert.Null(BinaryPlist.Parse(Preferences).Get("Workspace.nothing"));
    }

    [Fact]
    public void AValueOfAnotherKindReadsAsNoStringAndNoDate()
    {
        var root = BinaryPlist.Parse(Preferences);

        Assert.Null(root.Get("SUScheduledCheckInterval")?.AsString());
        Assert.Null(root.Get("Onboarding.firstRun")?.AsDate());
    }

    [Fact]
    public void WalkingIntoAValueThatIsNotAContainerIsAFormatError()
    {
        var text = BinaryPlist.Parse(Preferences).Get("Onboarding.firstRun")!.Value;

        Assert.Throws<PlistFormatException>(() => text.Get("x"));
        Assert.Throws<PlistFormatException>(() => text.Items().ToList());
    }

    [Fact]
    public void BytesThatAreNotABinaryPropertyListAreAFormatError()
    {
        var xml = "<?xml version=\"1.0\"?><plist version=\"1.0\"><dict/></plist>                    "u8.ToArray();

        Assert.Throws<PlistFormatException>(() => BinaryPlist.Parse(xml));
        Assert.Throws<PlistFormatException>(() => BinaryPlist.Parse([]));
    }

    [Fact]
    public void AFileCutShortIsAFormatError()
    {
        var cut = Preferences[..^40];

        Assert.Throws<PlistFormatException>(() => Receipts(cut));
    }

    // The trailer's last 8 bytes say where the offset table starts, the 8
    // before them which object is the top one.
    [Theory]
    [InlineData(1)]
    [InlineData(9)]
    public void ATrailerThatPointsOutsideTheFileIsAFormatError(int fromEnd)
    {
        var data = Preferences;
        data[^fromEnd] = 0xFF;
        data[^(fromEnd + 1)] = 0xFF;

        Assert.Throws<PlistFormatException>(() => Receipts(data));
    }

    // Every object offset in the table is replaced by one past the table, as a
    // damaged file could have.
    [Fact]
    public void AnObjectOffsetOutsideTheFileIsAFormatError()
    {
        var data = Preferences;
        var tableOffset = (int)System.Buffers.Binary.BinaryPrimitives.ReadUInt64BigEndian(data.AsSpan(data.Length - 8));
        data.AsSpan(tableOffset, data.Length - 32 - tableOffset).Fill(0xFF);

        Assert.Throws<PlistFormatException>(() => Receipts(data));
    }

    // Every key points at the same string, so a lookup that misses walks all
    // of them: a quarter of a million steps each time, and the work counts
    // across lookups.
    [Fact]
    public void LookupsThatWalkAHugeDictionaryAreRefused()
    {
        var plist = new PlistBuilder();
        var x = plist.String("x");
        var refs = Enumerable.Repeat(x, 250_000).ToArray();
        var top = plist.Dictionary(refs, refs);

        var root = BinaryPlist.Parse(plist.Build(top));

        Assert.Null(root.Get("missing"));
        Assert.Throws<PlistFormatException>(() => Enumerable.Range(0, 10).Select(_ => root.Get("missing")).ToList());
    }

    // Rex's list of receipts only grows. One far longer than today's has to
    // stay readable, or looking at agents in Rex would stop counting one day.
    [Fact]
    public void AListOfTensOfThousandsOfReceiptsIsReadWhole()
    {
        var plist = new PlistBuilder();
        int[] keys = [plist.String("block"), plist.String("date"), plist.String("record")];
        var record = plist.String("");
        var items = Enumerable.Range(0, 30_000)
            .Select(i => plist.Dictionary(keys, [plist.String($"block:01a00000-0000-7000-8000-{i:000000000000}"), plist.Date(i), record]))
            .ToArray();

        var read = BinaryPlist.Parse(plist.Build(plist.Array(items))).Items()
            .Select(r => (r.Get("block")?.AsString(), r.Get("record")?.AsString(), r.Get("date")?.AsDate()))
            .ToList();

        Assert.Equal(30_000, read.Count);
        Assert.Equal("block:01a00000-0000-7000-8000-000000029999", read[^1].Item1);
    }

    // One lookup is cheap; the same lookup on every item of a long array of
    // references to one dictionary is not, and the work counts across them.
    [Fact]
    public void ManyCheapLookupsThatAddUpToTooMuchWorkAreRefused()
    {
        var plist = new PlistBuilder();
        var x = plist.String("x");
        var keys = Enumerable.Range(1, 5).Select(i => plist.String($"key{i}")).ToArray();
        var item = plist.Dictionary(keys, [x, x, x, x, x]);
        var top = plist.Array(Enumerable.Repeat(item, 400_000).ToArray());

        var root = BinaryPlist.Parse(plist.Build(top));

        Assert.Throws<PlistFormatException>(() => root.Items().Select(i => i.Get("missing")).ToList());
    }

    [Fact]
    public void ALongStringReadOverAndOverIsRefused()
    {
        var plist = new PlistBuilder();
        var key = plist.String("block");
        var item = plist.Dictionary([key], [plist.String(new string('a', 100_000))]);
        var top = plist.Array(Enumerable.Repeat(item, 400).ToArray());

        var root = BinaryPlist.Parse(plist.Build(top));

        Assert.Throws<PlistFormatException>(() => root.Items().Select(i => i.Get("block")?.AsString()).ToList());
    }

    [Theory]
    [InlineData(-9e10)]
    [InlineData(-6.4e10)]
    [InlineData(3e11)]
    [InlineData(1e12)]
    [InlineData(double.NaN)]
    public void ADateThatDateTimeOffsetCannotHoldIsAFormatError(double seconds)
    {
        var plist = new PlistBuilder();
        var root = BinaryPlist.Parse(plist.Build(plist.Date(seconds)));

        Assert.Throws<PlistFormatException>(() => root.AsDate());
    }

    [Theory]
    [InlineData(-6.2e10)]
    [InlineData(9e10)]
    public void ADateNearTheEdgesOfTheRangeIsRead(double seconds)
    {
        var plist = new PlistBuilder();
        var root = BinaryPlist.Parse(plist.Build(plist.Date(seconds)));

        Assert.NotNull(root.AsDate());
    }

    // 2^61 offsets of 8 bytes come to 2^64 bytes, which wraps to zero.
    [Fact]
    public void AnObjectCountWhoseTableSizeWrapsAroundIsAFormatError()
    {
        var plist = new PlistBuilder();
        var top = plist.String("x");

        Assert.Throws<PlistFormatException>(() => BinaryPlist.Parse(plist.Build(top, objectCount: 1L << 61, offsetSize: 8)));
    }

    // The dictionary says 2^62 pairs, so the position of the value for the
    // first key, 2^62 references on, wraps around to a valid place.
    [Fact]
    public void ADictionaryWhoseCountPutsItsValuesBeyondAnyFileIsAFormatError()
    {
        var plist = new PlistBuilder();
        var key = plist.String("k");
        var top = plist.DictionaryClaiming(1L << 62, [key], [key]);

        var root = BinaryPlist.Parse(plist.Build(top));

        Assert.Throws<PlistFormatException>(() => root.Get("k"));
    }
}
