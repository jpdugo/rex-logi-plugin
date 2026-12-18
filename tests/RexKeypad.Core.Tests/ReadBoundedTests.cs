using System.Runtime.InteropServices;

namespace RexKeypad.Tests;

// The default way the preferences file is read, on files in a temporary
// directory. The real preferences file is never touched.
public sealed class ReadBoundedTests : IDisposable
{
    private readonly string directory = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), "rexkeypad-" + Guid.NewGuid().ToString("N"))).FullName;

    [DllImport("libc", SetLastError = true)]
    private static extern int mkfifo(string path, uint mode);

    public void Dispose() => Directory.Delete(directory, recursive: true);

    private string PathOf(string name) => Path.Combine(directory, name);

    [Fact]
    public void ARegularFileIsReadWhole()
    {
        File.WriteAllBytes(PathOf("a"), [1, 2, 3]);

        Assert.Equal([1, 2, 3], RexAppReceipts.ReadBounded(PathOf("a")));
    }

    [Fact]
    public void AFileOverTheCapIsRefusedWithoutReadingItAll()
    {
        File.WriteAllBytes(PathOf("big"), new byte[RexAppReceipts.MaxLength + 1]);

        Assert.Contains("too large", Assert.Throws<IOException>(() => RexAppReceipts.ReadBounded(PathOf("big"))).Message);
    }

    [Fact]
    public void AFileOfExactlyTheCapIsRead()
    {
        File.WriteAllBytes(PathOf("max"), new byte[RexAppReceipts.MaxLength]);

        Assert.Equal(RexAppReceipts.MaxLength, RexAppReceipts.ReadBounded(PathOf("max")).Length);
    }

    [Fact]
    public void ALinkIsRefused()
    {
        File.WriteAllBytes(PathOf("target"), [1]);
        File.CreateSymbolicLink(PathOf("link"), PathOf("target"));

        Assert.Throws<IOException>(() => RexAppReceipts.ReadBounded(PathOf("link")));
    }

    // Opening a pipe the usual way waits for a writer for ever.
    [Fact]
    public async Task ANamedPipeIsRefusedInsteadOfBlockingTheRead()
    {
        Assert.Equal(0, mkfifo(PathOf("pipe"), 0b110_000_000));

        var read = Task.Run(() => Assert.Throws<IOException>(() => RexAppReceipts.ReadBounded(PathOf("pipe"))));

        await read.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void ASpecialFileThatNeverEndsIsStoppedAtTheCap()
    {
        Assert.Throws<IOException>(() => RexAppReceipts.ReadBounded("/dev/zero"));
    }
}
