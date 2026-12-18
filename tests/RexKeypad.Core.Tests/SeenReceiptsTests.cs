namespace RexKeypad.Tests;

public class SeenReceiptsTests
{
    private const string Home = "/home/test";
    private const string PreferencesPath = "/home/test/Library/Preferences/com.superlogical.rex.plist";
    private const string Block = "block:01a00000-0000-7000-8000-000000000004";

    // The fixture's receipt for Block: its root record, at this time cut to
    // milliseconds. The status itself carries microseconds.
    private static readonly DateTimeOffset DoneAt = DateTimeOffset.Parse(
        "2026-12-15T14:49:39.360588-03:00", System.Globalization.CultureInfo.InvariantCulture);

    private static byte[] Preferences =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "rex-preferences.plist"));

    // Stands in for the preferences file: what it holds, when it changed, and
    // how often it was looked at and read.
    private sealed class FakeFile
    {
        public byte[]? Content { get; set; } = Preferences;
        public DateTime Modified { get; set; } = new(2026, 12, 15, 18, 0, 0, DateTimeKind.Utc);
        public long? Length { get; set; }
        public Exception? ReadFailure { get; set; }
        public int Stamps { get; private set; }
        public int Reads { get; private set; }

        public RexAppReceipts Receipts() => new(
            path =>
            {
                Assert.Equal(PreferencesPath, path);
                Stamps++;
                return Content is null ? null : new FileStamp(Modified, Length ?? Content.Length);
            },
            _ =>
            {
                Reads++;
                return ReadFailure is null ? Content! : throw ReadFailure;
            },
            Home);
    }

    private static Agent Done(string block, DateTimeOffset? at, string record = "") =>
        new() { BlockId = block, Status = AgentStatus.Done, DoneRecordId = record, DoneAt = at };

    [Fact]
    public void AnAgentWhoseFinishedStatusHasAReceiptIsSeen()
    {
        var seen = new FakeFile().Receipts().SeenAmong([Done(Block, DoneAt), Done("block:other", DoneAt)]);

        Assert.Equal([Block], seen);
    }

    [Fact]
    public void AReceiptForAnotherTimeOrAnotherRecordOfTheSameBlockDoesNotCount()
    {
        var receipts = new FakeFile().Receipts();

        Assert.Empty(receipts.SeenAmong([Done(Block, DoneAt.AddMilliseconds(3))]));
        Assert.Empty(receipts.SeenAmong([Done(Block, DoneAt, record: "leaf/reader")]));
    }

    [Fact]
    public void ANestedRecordIsMatchedByItsId()
    {
        var at = new DateTimeOffset(2026, 12, 15, 17, 50, 0, 125, TimeSpan.Zero);
        const string block = "block:01a00000-0000-7000-8000-000000000005";

        Assert.Equal([block], new FakeFile().Receipts().SeenAmong([Done(block, at, record: "leaf/reader")]));
    }

    [Fact]
    public void WithNoFinishedAgentToAskAboutTheFileIsNotTouched()
    {
        var file = new FakeFile();
        var receipts = file.Receipts();

        Assert.Empty(receipts.SeenAmong([]));
        Assert.Empty(receipts.SeenAmong([Done(Block, at: null)]));

        Assert.Equal((0, 0), (file.Stamps, file.Reads));
    }

    [Fact]
    public void AnUnchangedFileIsNotReadAgainForTheSameAgents()
    {
        var file = new FakeFile();
        var receipts = file.Receipts();
        var unseen = Done("block:other", DoneAt);

        receipts.SeenAmong([unseen]);
        receipts.SeenAmong([unseen]);

        Assert.Equal((2, 1), (file.Stamps, file.Reads));
    }

    // Its receipt may have been written before the last read, which did not
    // look for it.
    [Fact]
    public void AnUnchangedFileIsReadAgainForAnAgentThatWasNotLookedUp()
    {
        var file = new FakeFile();
        var receipts = file.Receipts();

        receipts.SeenAmong([Done("block:other", DoneAt)]);
        var seen = receipts.SeenAmong([Done("block:other", DoneAt), Done(Block, DoneAt)]);

        Assert.Equal([Block], seen);
        Assert.Equal(2, file.Reads);
    }

    // The builder asks again about an agent it already matched only when the
    // mark was lost, as after a poll that missed the agent.
    [Fact]
    public void AnAgentThatMatchedIsLookedUpAgainWhenItIsAskedAboutAgain()
    {
        var file = new FakeFile();
        var receipts = file.Receipts();

        Assert.Equal([Block], receipts.SeenAmong([Done(Block, DoneAt)]));
        Assert.Equal([Block], receipts.SeenAmong([Done(Block, DoneAt)]));
    }

    [Fact]
    public void FinishedAgentsRexGaveNoTimeForAreLoggedOnceAndTheFileIsNotTouched()
    {
        var file = new FakeFile();
        var receipts = file.Receipts();
        using var log = new LogCapture();

        Assert.Empty(receipts.SeenAmong([Done(Block, at: null)]));
        Assert.Empty(receipts.SeenAmong([Done(Block, at: null)]));

        Assert.Contains("no time", Assert.Single(log.Warnings));
        Assert.Equal((0, 0), (file.Stamps, file.Reads));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFileThatChangedIsReadAgain(bool byTime)
    {
        var file = new FakeFile();
        var receipts = file.Receipts();
        var unseen = Done("block:other", DoneAt);

        receipts.SeenAmong([unseen]);
        if (byTime) file.Modified = file.Modified.AddSeconds(1);
        else file.Length = file.Content!.Length + 1;
        receipts.SeenAmong([unseen]);

        Assert.Equal(2, file.Reads);
    }

    private static FakeFile Broken(string how) => how switch
    {
        "missing" => new FakeFile { Content = null },
        "no receipts" => new FakeFile { Content = Preferences.Select(b => b == (byte)'W' ? (byte)'X' : b).ToArray() },
        "malformed" => new FakeFile { Content = Preferences[..^40] },
        "too large" => new FakeFile { Length = RexAppReceipts.MaxLength + 1 },
        _ => new FakeFile { ReadFailure = new IOException("disk says no") },
    };

    [Theory]
    [InlineData("missing", "is not there")]
    [InlineData("no receipts", "not in the expected shape")]
    [InlineData("malformed", "not in the expected shape")]
    [InlineData("too large", "too large")]
    [InlineData("unreadable", "disk says no")]
    public void AFileThatCannotBeUsedMarksNothingAndIsLoggedOnceWhileItRepeats(string how, string expected)
    {
        var file = Broken(how);
        var receipts = file.Receipts();
        using var log = new LogCapture();

        Assert.Empty(receipts.SeenAmong([Done(Block, DoneAt)]));
        Assert.Empty(receipts.SeenAmong([Done(Block, DoneAt)]));

        var warning = Assert.Single(log.Warnings);
        Assert.Contains(expected, warning);
        Assert.Contains("stay filled green", warning);
    }

    [Fact]
    public void AFileThatIsTooLargeIsNeverRead()
    {
        var file = Broken("too large");

        file.Receipts().SeenAmong([Done(Block, DoneAt)]);

        Assert.Equal(0, file.Reads);
    }

    // Receipts whose date no DateTimeOffset can hold: a damaged file, not a
    // read that failed, so it is not parsed again until it changes.
    [Fact]
    public void AReceiptWithADateOutOfRangeIsAFormatProblemAndTheFileIsNotParsedAgain()
    {
        var plist = new PlistBuilder();
        var receipt = plist.Dictionary(
            [plist.String("block"), plist.String("record"), plist.String("date")],
            [plist.String(Block), plist.String(""), plist.Date(-9e10)]);
        var seen = plist.Dictionary([plist.String("receipts")], [plist.Array(receipt)]);
        var top = plist.Dictionary([plist.String("Workspace.programActivitySeen")], [seen]);
        var file = new FakeFile { Content = plist.Build(top) };
        var receipts = file.Receipts();
        using var log = new LogCapture();

        Assert.Empty(receipts.SeenAmong([Done(Block, DoneAt)]));
        Assert.Empty(receipts.SeenAmong([Done(Block, DoneAt)]));

        Assert.Equal(1, file.Reads);
        Assert.Contains("not in the expected shape", Assert.Single(log.Warnings));
    }

    [Fact]
    public void AProblemThatComesBackAfterAGoodReadIsLoggedAgainAndAGoodFileIsUsedAgain()
    {
        var file = Broken("missing");
        var receipts = file.Receipts();
        using var log = new LogCapture();

        receipts.SeenAmong([Done(Block, DoneAt)]);
        file.Content = Preferences;
        Assert.Equal([Block], receipts.SeenAmong([Done(Block, DoneAt)]));
        file.Content = null;
        receipts.SeenAmong([Done(Block, DoneAt)]);

        Assert.Equal(2, log.Warnings.Count);
    }
}
