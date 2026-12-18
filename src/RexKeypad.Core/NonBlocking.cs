using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace RexKeypad;

// Opens a file for reading without waiting for a writer. Opening a named pipe
// the usual way blocks until another process opens its other end, which would
// freeze the poll; with O_NONBLOCK the open returns at once and the caller can
// see the file is not a regular one.
internal static class NonBlocking
{
    private const int ReadOnly = 0;
    private static readonly int NonBlock = OperatingSystem.IsMacOS() ? 0x4 : 0x800;

    [DllImport("libc", EntryPoint = "open", SetLastError = true)]
    private static extern int Open(string path, int flags);

    public static SafeFileHandle Open(string path)
    {
        var fd = Open(path, ReadOnly | NonBlock);
        if (fd < 0) throw new IOException($"could not open {path}: error {Marshal.GetLastPInvokeError()}");
        return new SafeFileHandle(fd, ownsHandle: true);
    }
}
