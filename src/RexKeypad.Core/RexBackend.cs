namespace RexKeypad;

// The keys' view of Rex: one read per poll through the `rex` command, and a
// press that focuses its target on the server and then asks the Rex app to
// show that session. The read reports an unreachable server as null; commands
// throw, so the press that issued one logs it. A press that Rex accepted on a
// finished agent marks it seen, so the next poll shows it idle.
public sealed class RexBackend(RexCli cli, SnapshotBuilder builder, IWindowActivator activator) : IRexBackend
{
    // The poll writes these and presses read them, on different threads.
    private readonly object stateLock = new();
    private string? appClientId;
    private bool remoteControlOffLogged;

    public static RexBackend CreateDefault()
    {
        var runner = new ProcessRunner();
        return new RexBackend(new RexCli(runner), new SnapshotBuilder(new RexAppReceipts()), new WindowActivator(runner));
    }

    public async Task<Snapshot?> GetSnapshotAsync()
    {
        var state = await cli.ReadAsync();
        lock (stateLock) appClientId = state?.AppClientId;
        return state is null ? null : builder.Build(state);
    }

    // A space whose window has an agent waiting for the user goes to that
    // agent, as its agent key would; otherwise it shows the window.
    public Task ShowSpaceAsync(Space space) => space.Attention is { } agent
        ? FocusAgentAsync(agent)
        : NavigateAsync(() => cli.FocusWindowAsync(space.SessionId, space.WindowId), space.SessionId, space.WindowId);

    public async Task FocusAgentAsync(Agent agent)
    {
        if (await NavigateAsync(() => cli.FocusBlockAsync(agent.SessionId, agent.BlockId), agent.SessionId, agent.WindowId))
        {
            builder.MarkSeen(agent);
        }
    }

    public Task BringWindowForwardAsync() => activator.ActivateAsync();

    // The server call makes the target current inside its session; the app
    // action then makes Rex show that session. With the app closed there is
    // nothing to navigate: the press has already opened Rex, and the next one
    // navigates. True only when Rex accepted both calls, which is when the
    // user is shown the target.
    private async Task<bool> NavigateAsync(Func<Task> focus, string sessionId, string windowId)
    {
        string? client;
        lock (stateLock) client = appClientId;
        if (client is null) return false;
        await focus();
        try
        {
            await cli.SelectSessionAsync(client, sessionId, windowId);
            return true;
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
            return false;
        }
    }
}
