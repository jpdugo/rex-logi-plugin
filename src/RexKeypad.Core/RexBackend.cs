namespace RexKeypad;

// The keys' view of Rex. Nothing reads Rex yet, so every key shows offline and
// a press only brings Rex forward.
public sealed class RexBackend(IWindowActivator activator) : IRexBackend
{
    public static RexBackend CreateDefault() => new(new WindowActivator(new ProcessRunner()));

    public Task<Snapshot?> GetSnapshotAsync() => Task.FromResult<Snapshot?>(null);

    public Task ShowSpaceAsync(Space space) => throw new NotSupportedException("Rex is not read yet");

    public Task FocusAgentAsync(Agent agent) => throw new NotSupportedException("Rex is not read yet");

    public Task BringWindowForwardAsync() => activator.ActivateAsync();
}
