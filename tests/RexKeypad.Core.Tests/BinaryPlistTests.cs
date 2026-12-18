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
}
