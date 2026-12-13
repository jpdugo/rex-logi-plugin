namespace RexKeypad.Tests;

// Drives the real backend and the real tiles over a fake process runner, so a
// press is checked by the `rex` commands it issues.
public class RexBackendTests
{
    private const string Command = "/home/test/Library/Application Support/com.superlogical.rex/RexServer/Versions/Current/Rex Server.app/Contents/MacOS/rex";
    private const string Client = "client:01a00000-0000-7000-8000-000000000001";
    private const string BetaSession = "session:01a00000-0000-7000-8000-000000000006";
    private const string LogsWindow = "window:01a00000-0000-7000-8000-000000000009";
    private const string GammaSession = "session:01a00000-0000-7000-8000-000000000011";
    private const string GammaWindow = "window:01a00000-0000-7000-8000-000000000012";
    private const string BlockedBlock = "block:01a00000-0000-7000-8000-000000000013";
    private const string NotFound = "Error: stream response \"control-2\" failed: block not found in any window (status=404 code=not_found)";
    private const string RemoteControlOff = "Error: Rex.app is not accepting actions";

    private static readonly string ThreeSessions =
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "snapshot-three-sessions.json"));

    private sealed record Rig(FakeProcessRunner Runner, NoOpActivator Activator, IReadOnlyList<Tile> Tiles)
    {
        public Tile Tile(string name) => Tiles.Single(t => t.Name == name);

        // What each press ran, without the options every call carries and
        // without the poll's read.
        public IEnumerable<string> Commands => Runner.Calls.Skip(1).Select(c => string.Join(' ', c.Arguments.Skip(3)));
    }

    // One poll of the given reply, applied to the 27 tiles.
    private static async Task<Rig> Polled(string reply, int exitCode = 0, IWindowActivator? activator = null)
    {
        var runner = new FakeProcessRunner().Reply(exitCode, reply);
        var noOp = new NoOpActivator();
        var backend = new RexBackend(new RexCli(runner, path => path == Command, "/home/test"), new SnapshotBuilder(), activator ?? noOp);
        var tiles = Tile.CreateAll(backend);
        new TileBoard(backend, tiles, _ => { }).Apply(await backend.GetSnapshotAsync());
        return new Rig(runner, noOp, tiles);
    }

    private static string FocusBlock(string session, string block) =>
        $$"""api call session.focus_block {"session_id":"{{session}}","block_id":"{{block}}"}""";

    private static string FocusWindow(string session, string window) =>
        $$"""api call session.focus_window {"session_id":"{{session}}","window_id":"{{window}}"}""";

    private static string Select(string session, string window) =>
        $"-C {Client} do session.select session_id={session} window_id={window}";

    [Fact]
    public async Task ThePollShowsTheAgentsAndWindowsOfEverySession()
    {
        var rig = await Polled(ThreeSessions);

        Assert.Equal(("blocked", "Run tests"), (rig.Tile("rex_agent_1").Status, rig.Tile("rex_agent_1").Label));
        Assert.Equal(("done", "Fix login"), (rig.Tile("rex_agent_2").Status, rig.Tile("rex_agent_2").Label));
        Assert.Equal(
            [("done", "alpha"), ("done", "beta"), ("done", "logs"), ("blocked", "gamma"), ("none", "Space 5")],
            Enumerable.Range(1, 5).Select(n => rig.Tile($"rex_space_{n}")).Select(t => (t.Status, t.Label)));
    }

    [Fact]
    public async Task AnAgentPressFocusesItsPaneAndThenAsksTheAppToShowItsSession()
    {
        var rig = await Polled(ThreeSessions);
        rig.Runner.Reply(0, """{"revision":37}""").Reply(0, "");

        await rig.Tile("rex_agent_1").Press()!;

        Assert.Equal([FocusBlock(GammaSession, BlockedBlock), Select(GammaSession, GammaWindow)], rig.Commands);
        await rig.Activator.Activated;
        Assert.Equal(1, rig.Activator.Count);
    }

    [Fact]
    public async Task ASpacePressFocusesItsWindowAndThenAsksTheAppToShowItsSession()
    {
        var rig = await Polled(ThreeSessions);
        rig.Runner.Reply(0, """{"revision":37}""").Reply(0, "");

        await rig.Tile("rex_space_3").Press()!;

        Assert.Equal([FocusWindow(BetaSession, LogsWindow), Select(BetaSession, LogsWindow)], rig.Commands);
    }

    [Fact]
    public async Task APaneThatClosedSinceThePollEndsThePressAndTheNextPressRunsNormally()
    {
        var rig = await Polled(ThreeSessions);
        rig.Runner.Reply(3, "", NotFound).Reply(0, """{"revision":38}""").Reply(0, "");
        using var log = new LogCapture();

        await rig.Tile("rex_agent_1").Press()!;
        await rig.Tile("rex_space_4").Press()!;

        Assert.Equal(
            [FocusBlock(GammaSession, BlockedBlock), FocusWindow(GammaSession, GammaWindow), Select(GammaSession, GammaWindow)],
            rig.Commands);
        var error = Assert.Single(log.Errors);
        Assert.Contains("rex_agent_1", error);
        Assert.Contains("code=not_found", error);
    }

    [Fact]
    public async Task WithTheRexAppClosedAPressOnlyOpensRex()
    {
        var rig = await Polled(ThreeSessions.Replace("\"platform\": \"macos\"", "\"platform\": \"ios\""));

        Assert.Equal("blocked", rig.Tile("rex_agent_1").Status);
        await rig.Tile("rex_agent_1").Press()!;
        await rig.Tile("rex_space_1").Press()!;

        Assert.True(rig.Activator.WaitForCount(2));
        Assert.Equal(2, rig.Activator.Count);
        Assert.Empty(rig.Commands);
    }

    [Fact]
    public async Task WithRemoteControlOffThePressStillFocusesAndTheReasonIsLoggedOnce()
    {
        var rig = await Polled(ThreeSessions);
        rig.Runner.Reply(0, """{"revision":37}""").Reply(1, "", RemoteControlOff)
            .Reply(0, """{"revision":37}""").Reply(1, "", RemoteControlOff);
        using var log = new LogCapture();

        await rig.Tile("rex_agent_1").Press()!;
        await rig.Tile("rex_agent_1").Press()!;

        Assert.Equal(
            [FocusBlock(GammaSession, BlockedBlock), Select(GammaSession, GammaWindow),
                FocusBlock(GammaSession, BlockedBlock), Select(GammaSession, GammaWindow)],
            rig.Commands);
        var warning = Assert.Single(log.Warnings);
        Assert.Contains("Remote Control", warning);
        Assert.Empty(log.Errors);
    }

    [Fact]
    public async Task WithNoServerEveryKeyIsOfflineAndAPressOnlyOpensRex()
    {
        var rig = await Polled("", exitCode: 4);

        Assert.All(rig.Tiles, t => Assert.Equal("offline", t.Status));
        await rig.Tile("rex_recent_9").Press()!;

        await rig.Activator.Activated;
        Assert.Equal(1, rig.Activator.Count);
        Assert.Empty(rig.Commands);
    }

    private sealed class FailingActivator : IWindowActivator
    {
        public Task ActivateAsync() => throw new InvalidOperationException("open failed");
    }

    [Fact]
    public async Task AnActivatorThatThrowsDoesNotFailThePress()
    {
        var rig = await Polled(ThreeSessions, activator: new FailingActivator());
        rig.Runner.Reply(0, """{"revision":37}""").Reply(0, "");
        using var log = new LogCapture();

        await rig.Tile("rex_agent_1").Press()!;

        Assert.Equal([FocusBlock(GammaSession, BlockedBlock), Select(GammaSession, GammaWindow)], rig.Commands);
        Assert.Empty(log.Errors);
    }
}
