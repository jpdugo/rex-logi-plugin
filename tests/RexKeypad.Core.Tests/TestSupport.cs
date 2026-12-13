// The tests swap the static Log sinks, so they must not run concurrently.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace RexKeypad.Tests;

// Collects what the code under test logs, and restores the console sinks after.
sealed class LogCapture : IDisposable
{
    public List<string> Infos { get; } = [];
    public List<string> Warnings { get; } = [];
    public List<string> Errors { get; } = [];

    public LogCapture()
    {
        Log.Info = Infos.Add;
        Log.Warning = Warnings.Add;
        Log.Error = Errors.Add;
    }

    public void Dispose()
    {
        Log.Info = Console.WriteLine;
        Log.Warning = Console.Error.WriteLine;
        Log.Error = Console.Error.WriteLine;
    }
}
