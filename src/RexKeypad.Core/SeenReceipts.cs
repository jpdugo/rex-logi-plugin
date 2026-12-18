namespace RexKeypad;

// Tells which finished agents the user has already looked at in the Rex app.
public interface ISeenReceipts
{
    // Takes finished agents nobody has marked seen and returns the block ids
    // of those the user has had on screen since they finished.
    IReadOnlyCollection<string> SeenAmong(IReadOnlyList<Agent> finished);
}

// When a file last changed and how long it is: enough to tell it changed.
public readonly record struct FileStamp(DateTime ModifiedUtc, long Length);

// Reads the receipts the Rex app keeps in its preferences file. Rex's server
// has no notion of "seen", but the app writes a receipt, with the pane's block
// id, the status record's id and the time of that status, as soon as the pane
// is on screen while Rex is the front app. A receipt whose time is the time of
// an agent's `done` status means the user has looked at that result.
//
// This is Rex's private storage, with no promise it stays this way. When the
// file or the list is not there, or not in this shape, nothing is reported as
// seen and the reason is logged once: agents opened with the mouse then stay
// filled green, and key presses go on marking theirs.
//
// The file is read only when it can change a key: some finished agent is
// unseen, and either the file changed since the last read or one of those
// agents was not looked up then. The second case is a receipt written between
// the poll that missed the agent and that read. Nothing is kept between reads
// but what was asked, so the receipts never sit in memory.
//
// Only the poll calls this, one call at a time, so nothing guards its state.
public sealed class RexAppReceipts(
    Func<string, FileStamp?>? stamp = null, Func<string, byte[]>? read = null, string? home = null) : ISeenReceipts
{
    // The file is a few tens of kilobytes. One far larger is not worth a read
    // on the poll.
    public const long MaxLength = 4 * 1024 * 1024;

    private const string PreferencesUnderHome = "Library/Preferences/com.superlogical.rex.plist";
    private const string SeenKey = "Workspace.programActivitySeen";
    private const string ReceiptsKey = "receipts";

    // Rex stores the receipt's time cut to milliseconds; the status has microseconds.
    private static readonly TimeSpan Tolerance = TimeSpan.FromMilliseconds(1);

    private readonly Func<string, FileStamp?> stamp = stamp ?? StampOf;
    private readonly Func<string, byte[]> read = read ?? ReadBounded;
    private readonly string path = Path.Combine(
        home ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), PreferencesUnderHome);

    private FileStamp? lastStamp;
    private HashSet<Finished> lastAsked = [];
    private string? lastProblem;

    private readonly record struct Finished(string BlockId, string RecordId, DateTimeOffset At);

    public IReadOnlyCollection<string> SeenAmong(IReadOnlyList<Agent> finished)
    {
        var asked = finished
            .Where(a => a.DoneAt is not null)
            .Select(a => new Finished(a.BlockId, a.DoneRecordId, a.DoneAt!.Value))
            .ToHashSet();
        if (asked.Count == 0)
        {
            return finished.Count == 0 ? [] : Problem("Rex gave no time for the finished statuses");
        }
        try
        {
            var current = stamp(path);
            if (current is null)
            {
                lastStamp = null;
                return Problem($"{path} is not there");
            }
            if (current == lastStamp && asked.IsSubsetOf(lastAsked)) return [];
            // A file that is too large or in another shape stays so until it
            // changes, so it is remembered like a good read.
            lastStamp = current;
            lastAsked = asked;
            if (current.Value.Length > MaxLength) return Problem($"{path} is {current.Value.Length} bytes, too large to read");
            var seen = Matches(asked);
            // A matched agent is asked about again only when its mark was
            // lost, and then it has to be found again in the same file.
            lastAsked.RemoveWhere(a => seen.Contains(a.BlockId));
            lastProblem = null;
            return seen;
        }
        catch (PlistFormatException e)
        {
            return Problem($"{path} is not in the expected shape: {e.Message}");
        }
        catch (Exception e)
        {
            // The file could not be read this time; the next poll tries again.
            lastStamp = null;
            return Problem($"could not read {path}: {e.Message}");
        }
    }

    private List<string> Matches(HashSet<Finished> asked)
    {
        var receipts = BinaryPlist.Parse(read(path)).Get(SeenKey)?.Get(ReceiptsKey)
            ?? throw new PlistFormatException($"no {SeenKey} {ReceiptsKey}");
        var seen = new List<string>();
        foreach (var receipt in receipts.Items())
        {
            var block = receipt.Get("block")?.AsString();
            var record = receipt.Get("record")?.AsString();
            var date = receipt.Get("date")?.AsDate();
            if (block is null || record is null || date is null) continue;
            if (asked.Any(a => a.BlockId == block && a.RecordId == record && (a.At - date.Value).Duration() <= Tolerance))
            {
                seen.Add(block);
            }
        }
        return seen;
    }

    private string[] Problem(string message)
    {
        var line = $"Rex's seen receipts: {message}; finished agents opened in Rex itself stay filled green";
        if (line != lastProblem) Log.Warning(line);
        lastProblem = line;
        return [];
    }

    // The size was checked with a stat, but the file can change after it, and a
    // link or a special file has a size that says nothing. So this reads from
    // one open handle, never more than the cap and never from a pipe, which
    // would block the poll.
    internal static byte[] ReadBounded(string path)
    {
        if (new FileInfo(path).LinkTarget is not null) throw new IOException($"{path} is a link, not the preferences file");
        using var handle = NonBlocking.Open(path);
        using var stream = new FileStream(handle, FileAccess.Read, bufferSize: 1, isAsync: false);
        if (!stream.CanSeek) throw new IOException($"{path} is not a regular file");
        // The buffer starts at the size the handle reports and grows only if
        // the file turns out longer, so a small file never costs the whole cap.
        var buffer = new byte[(int)Math.Clamp(stream.Length + 1, 4096, MaxLength + 1)];
        var filled = 0;
        while (true)
        {
            if (filled == buffer.Length)
            {
                if (buffer.Length > MaxLength) throw new IOException($"{path} is more than {MaxLength} bytes, too large to read");
                Array.Resize(ref buffer, (int)Math.Min(buffer.Length * 2L, MaxLength + 1));
            }
            var n = stream.Read(buffer, filled, buffer.Length - filled);
            if (n == 0) return buffer[..filled];
            filled += n;
        }
    }

    private static FileStamp? StampOf(string path)
    {
        var info = new FileInfo(path);
        return info.Exists ? new FileStamp(info.LastWriteTimeUtc, info.Length) : null;
    }
}
