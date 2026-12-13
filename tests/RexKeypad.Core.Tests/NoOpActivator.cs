namespace RexKeypad.Tests;

// Stands in for bringing Rex forward, so no test opens the app. It counts the
// calls and can be told to hang.
sealed class NoOpActivator : IWindowActivator
{
    private readonly TaskCompletionSource activated = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int count;

    public int Count => Volatile.Read(ref count);

    // The tiles start bringing the window forward on the thread pool without
    // waiting, so a test waits on this before counting.
    public Task Activated => activated.Task.WaitAsync(TimeSpan.FromSeconds(5));

    // Each press brings the window forward on its own pool thread, so a test
    // that pressed several keys waits for all of them before counting.
    public bool WaitForCount(int expected) =>
        SpinWait.SpinUntil(() => Count >= expected, TimeSpan.FromSeconds(5));

    public bool Hang { get; set; }

    public Task ActivateAsync()
    {
        Interlocked.Increment(ref count);
        activated.TrySetResult();
        return Hang ? new TaskCompletionSource().Task : Task.CompletedTask;
    }
}
