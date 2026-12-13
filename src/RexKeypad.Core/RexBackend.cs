namespace RexKeypad;

// The keys' view of Rex: one read per poll through the `rex` command, and a
// press that focuses its target on the server and then asks the Rex app to
// show that session. The read reports an unreachable server as null; commands
// throw, so the press that issued one logs it.
public sealed class RexBackend(RexCli cli, SnapshotBuilder builder, IWindowActivator activator) : IRexBackend
{
    // The poll writes these and presses read them, on different threads.
    private readonly object stateLock = new();
    private string? appClientId;
    private bool remoteControlOffLogged;

    public static RexBackend CreateDefault()
    {
        var runner = new ProcessRunner();
        return new RexBackend(new RexCli(runner), new SnapshotBuilder(), new WindowActivator(runner));
    }

    public async Task<Snapshot?> GetSnapshotAsync()
    {
        var state = await cli.ReadAsync();
        lock (stateLock) appClientId = state?.AppClientId;
        return state is null ? null : builder.Build(state);
    }

    public Task ShowSpaceAsync(Space space) =>
        NavigateAsync(() => cli.FocusWindowAsync(space.SessionId, space.WindowId), space.SessionId, space.WindowId);

    public Task FocusAgentAsync(Agent agent) =>
        NavigateAsync(() => cli.FocusBlockAsync(agent.SessionId, agent.BlockId), agent.SessionId, agent.WindowId);

    public Task BringWindowForwardAsync() => activator.ActivateAsync();

    // The server call makes the target current inside its session; the app
    // action then makes Rex show that session. With the app closed there is
    // nothing to navigate: the press has already opened Rex, and the next one
    // navigates.
    private async Task NavigateAsync(Func<Task> focus, string sessionId, string windowId)
    {
        string? client;
        lock (stateLock) client = appClientId;
        if (client is null) return;
        await focus();
        try
        {
            await cli.SelectSessionAsync(client, sessionId, windowId);
        }
        catch (RemoteControlOffException)
        {
            bool first;
            lock (stateLock)
            {
                first = !remoteControlOffLogged;
                remoteControlOffLogged = true;
            }
            if (first)
            {
                Log.Warning("Rex did not switch sessions because its Remote Control setting is off "
                    + "(Settings, General); a press only reaches agents in the session Rex shows");
            }
        }
    }
}
