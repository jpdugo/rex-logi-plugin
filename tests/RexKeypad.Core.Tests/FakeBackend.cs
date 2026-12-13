namespace RexKeypad.Tests;

// Records every call instead of reaching Rex. Each command can be replaced to
// fail, hang or block until a test releases it.
sealed class FakeBackend : IRexBackend
{
    public Snapshot? Snapshot { get; set; }
    public List<string> Calls { get; } = [];
    public int BringForwardCount { get; private set; }
    private readonly TaskCompletionSource broughtForward = new(TaskCreationOptions.RunContinuationsAsynchronously);

    // Tiles start bringing the window forward on the thread pool and do not
    // wait for it, so a test waits on this before counting.
    public Task BroughtForward => broughtForward.Task.WaitAsync(TimeSpan.FromSeconds(5));

    public Func<string, Task> OnCommand { get; set; } = _ => Task.CompletedTask;
    public Func<Task> OnBringForward { get; set; } = () => Task.CompletedTask;

    public int SnapshotReads { get; private set; }

    public Task<Snapshot?> GetSnapshotAsync()
    {
        SnapshotReads++;
        return Task.FromResult(Snapshot);
    }

    public Task ShowSpaceAsync(Space space) => Command($"show {space.SessionId}/{space.WindowId}");

    public Task FocusAgentAsync(Agent agent) => Command($"focus {agent.SessionId}/{agent.WindowId}/{agent.BlockId}");

    public Task BringWindowForwardAsync()
    {
        lock (Calls) BringForwardCount++;
        broughtForward.TrySetResult();
        return OnBringForward();
    }

    private Task Command(string call)
    {
        lock (Calls) Calls.Add(call);
        return OnCommand(call);
    }
}
