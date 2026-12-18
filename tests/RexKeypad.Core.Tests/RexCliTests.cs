namespace RexKeypad.Tests;

public class RexCliTests
{
    private const string Home = "/home/test";
    private const string Command =
        "/home/test/Library/Application Support/com.superlogical.rex/RexServer/Versions/Current/Rex Server.app/Contents/MacOS/rex";
    private const string Session = "session:01a00000-0000-7000-8000-000000000002";
    private const string Window = "window:01a00000-0000-7000-8000-000000000003";
    private const string Block = "block:01a00000-0000-7000-8000-000000000004";
    private const string Client = "client:01a00000-0000-7000-8000-000000000001";

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private static string ThreeSessions => Fixture("snapshot-three-sessions.json");

    private static RexCli Cli(FakeProcessRunner runner, bool commandExists = true) =>
        new(runner, path => commandExists && path == Command, Home);

    [Fact]
    public async Task TheCapturedReplyParsesIntoThreeSessionsWithWindowsAndPanesInReplyOrder()
    {
        var runner = new FakeProcessRunner().Reply(0, ThreeSessions);

        var state = await Cli(runner).ReadAsync();

        Assert.NotNull(state);
        Assert.Equal(["alpha", "beta", "gamma"], state.Sessions.Select(s => s.Label));
        Assert.Equal(Session, state.Sessions[0].SessionId);
        Assert.Equal([1, 2, 1], state.Sessions.Select(s => s.Windows.Count));
        Assert.Equal(["Window f8d3e745", "logs"], state.Sessions[1].Windows.Select(w => w.Label));
        var window = state.Sessions[0].Windows[0];
        Assert.Equal(Window, window.WindowId);
        Assert.Equal(["Fix login", "notes"], window.Panes.Select(p => p.Title));
        Assert.Equal(["shell", "notes.md"], window.Panes.Select(p => p.Label));
        Assert.Equal(Block, window.Panes[0].BlockId);
        Assert.Equal(Client, state.AppClientId);
    }

    [Fact]
    public async Task APaneWithARootRecordAndANestedOneKeepsBoth()
    {
        var runner = new FakeProcessRunner().Reply(0, ThreeSessions);

        var state = await Cli(runner).ReadAsync();

        var records = state!.Sessions[0].Windows[0].Panes[1].Records;
        Assert.Equal([(null, "idle"), ("leaf/reader", "idle")], records.Select(r => (r.Id, r.State)));
    }

    [Fact]
    public async Task ARecordCarriesTheInstantOfItsStatusWhateverTheOffsetItWasWrittenIn()
    {
        var runner = new FakeProcessRunner().Reply(0, ThreeSessions);

        var state = await Cli(runner).ReadAsync();

        var done = state!.Sessions[0].Windows[0].Panes[0].Records[0];
        Assert.Equal(new DateTimeOffset(2026, 12, 15, 17, 49, 39, 360, 588, TimeSpan.Zero), done.UpdatedAt);
    }

    [Theory]
    [InlineData("\"updated_at\": \"yesterday\",")]
    [InlineData("\"updated_at\": 12,")]
    [InlineData("")]
    public async Task ARecordWhoseTimeIsMissingOrUnreadableStillCountsWithNoTime(string field)
    {
        var reply = $$"""
            { "app_clients": {}, "sessions": [ { "session_id": "s", "label": "a", "windows": [ { "window_id": "w", "label": "l",
              "blocks": [ { "block_id": "b", "label": "shell", "title": "t", "records": [ { {{field}} "state": "done" } ] } ] } ] } ] }
            """;
        var runner = new FakeProcessRunner().Reply(0, reply);

        var state = await Cli(runner).ReadAsync();

        Assert.Equal(new RexStatusRecord(null, "done"), Assert.Single(state!.Sessions[0].Windows[0].Panes[0].Records));
    }

    // An empty Lua table reaches the reader as `{}`, and a pane that is not a
    // terminal has no title.
    [Fact]
    public async Task APaneWithNoRecordsAndNoTitleIsKeptWithEmptyOnes()
    {
        var runner = new FakeProcessRunner().Reply(0, ThreeSessions);

        var state = await Cli(runner).ReadAsync();

        var plain = state!.Sessions[1].Windows[1].Panes[1];
        Assert.Empty(plain.Records);
        Assert.Equal("", plain.Title);
    }

    [Fact]
    public async Task AnErrorReadsAsBlockedAndAnUnknownStateReadsAsIdleAndIsLoggedOnce()
    {
        var reply = ThreeSessions.Replace("\"blocked\"", "\"error\"").Replace("\"done\"", "\"paused\"");
        var runner = new FakeProcessRunner().Reply(0, reply).Reply(0, reply);
        var cli = Cli(runner);
        using var log = new LogCapture();

        await cli.ReadAsync();
        var state = await cli.ReadAsync();

        Assert.Equal("blocked", state!.Sessions[2].Windows[0].Panes[0].Records[0].State);
        Assert.Equal("idle", state.Sessions[0].Windows[0].Panes[0].Records[0].State);
        var warning = Assert.Single(log.Warnings);
        Assert.Contains("'paused'", warning);
    }

    [Fact]
    public async Task TheAppClientIsTheConnectedOneOnThisMac()
    {
        var clients = """
            "app_clients": [
                { "client_id": "client:phone", "connection_state": "connected", "platform": "ios", "principal_kind": "paired_device" },
                { "client_id": "client:other-mac", "connection_state": "connected", "platform": "macos", "principal_kind": "tailscale" },
                { "client_id": "client:gone", "connection_state": "lost", "platform": "macos", "principal_kind": "peer" },
                { "client_id": "client:mac", "connection_state": "connected", "platform": "macos", "principal_kind": "peer" }
              ]
            """;
        var runner = new FakeProcessRunner()
            .Reply(0, $$"""{ {{clients}}, "sessions": {} }""")
            .Reply(0, """{ "app_clients": {}, "sessions": {} }""");
        var cli = Cli(runner);

        var open = await cli.ReadAsync();
        var closed = await cli.ReadAsync();

        Assert.Equal("client:mac", open!.AppClientId);
        Assert.Empty(open.Sessions);
        Assert.NotNull(closed);
        Assert.Null(closed.AppClientId);
    }

    [Fact]
    public async Task EveryReadNeverStartsTheServerAndPassesTheScriptAsOneArgument()
    {
        var runner = new FakeProcessRunner().Reply(0, ThreeSessions);

        await Cli(runner).ReadAsync();

        var call = Assert.Single(runner.Calls);
        Assert.Equal(Command, call.Path);
        Assert.Equal(["--autostart=false", "--timeout", "3s", "do", "-e", SnapshotScript.Lua, "--json"], call.Arguments);
        Assert.Equal(TimeSpan.FromSeconds(3), call.Timeout);
    }

    [Fact]
    public async Task NoServerRunningIsNotAFault()
    {
        var runner = new FakeProcessRunner()
            .Reply(4, "", "Error: no Rex server is running at /x/server.sock, and autostart is disabled");
        using var log = new LogCapture();

        var state = await Cli(runner).ReadAsync();

        Assert.Null(state);
        Assert.Empty(log.Warnings);
        Assert.Empty(log.Errors);
    }

    private static FakeProcessRunner Fail(FakeProcessRunner runner, string failure) => failure switch
    {
        "timeout" => runner.Throw(new TimeoutException("rex did not finish within 3 s")),
        "script error" => runner.Reply(1, "", "Error: -e:1: boom"),
        "not json" => runner.Reply(0, "not json"),
        _ => runner.Reply(0, "null"),
    };

    [Theory]
    [InlineData("timeout", "timed out")]
    [InlineData("script error", "boom")]
    [InlineData("not json", "not valid JSON")]
    [InlineData("null reply", "no sessions")]
    public async Task AFailedReadReturnsNothingAndIsLoggedOnceWhileItRepeats(string failure, string expected)
    {
        var cli = Cli(Fail(Fail(new FakeProcessRunner(), failure), failure));
        using var log = new LogCapture();

        Assert.Null(await cli.ReadAsync());
        Assert.Null(await cli.ReadAsync());

        var warning = Assert.Single(log.Warnings);
        Assert.Contains(expected, warning);
    }

    [Fact]
    public async Task AProblemThatComesBackAfterAGoodReadIsLoggedAgain()
    {
        var runner = new FakeProcessRunner().Reply(0, "not json").Reply(0, ThreeSessions).Reply(0, "not json");
        var cli = Cli(runner);
        using var log = new LogCapture();

        await cli.ReadAsync();
        await cli.ReadAsync();
        await cli.ReadAsync();

        Assert.Equal(2, log.Warnings.Count);
    }

    [Fact]
    public async Task WithNoRexCommandTheReadReturnsNothingNamesThePathOnceAndStartsNoProcess()
    {
        var runner = new FakeProcessRunner();
        var cli = Cli(runner, commandExists: false);
        using var log = new LogCapture();

        Assert.Null(await cli.ReadAsync());
        Assert.Null(await cli.ReadAsync());

        Assert.Empty(runner.Calls);
        var warning = Assert.Single(log.Warnings);
        Assert.Contains(Command, warning);
    }

    [Fact]
    public async Task ARexCommandThatAppearsLaterIsFoundOnTheNextRead()
    {
        var installed = false;
        var runner = new FakeProcessRunner().Reply(0, ThreeSessions);
        var cli = new RexCli(runner, path => installed && path == Command, Home);
        using var log = new LogCapture();

        Assert.Null(await cli.ReadAsync());
        installed = true;
        var state = await cli.ReadAsync();

        Assert.NotNull(state);
        Assert.Equal(Command, Assert.Single(runner.Calls).Path);
        Assert.Single(log.Warnings);
    }

    [Fact]
    public async Task FocusingABlockCallsTheServerWithItsSessionAndBlock()
    {
        var runner = new FakeProcessRunner().Reply(0, """{"revision":37}""");

        await Cli(runner).FocusBlockAsync(Session, Block);

        var call = Assert.Single(runner.Calls);
        Assert.Equal(
            ["--autostart=false", "--timeout", "3s", "api", "call", "session.focus_block",
                $$"""{"session_id":"{{Session}}","block_id":"{{Block}}"}"""],
            call.Arguments);
        Assert.Equal(TimeSpan.FromSeconds(3), call.Timeout);
    }

    [Fact]
    public async Task FocusingAWindowCallsTheServerWithItsSessionAndWindow()
    {
        var runner = new FakeProcessRunner().Reply(0, """{"revision":37}""");

        await Cli(runner).FocusWindowAsync(Session, Window);

        Assert.Equal(
            ["--autostart=false", "--timeout", "3s", "api", "call", "session.focus_window",
                $$"""{"session_id":"{{Session}}","window_id":"{{Window}}"}"""],
            Assert.Single(runner.Calls).Arguments);
    }

    [Fact]
    public async Task SelectingASessionAsksTheAppClientToShowItsWindow()
    {
        var runner = new FakeProcessRunner().Reply(0, "");

        await Cli(runner).SelectSessionAsync(Client, Session, Window);

        Assert.Equal(
            ["--autostart=false", "--timeout", "3s", "-C", Client, "do", "session.select",
                $"session_id={Session}", $"window_id={Window}"],
            Assert.Single(runner.Calls).Arguments);
    }

    [Fact]
    public async Task ACommandThatRexRefusesThrowsWithRexsErrorText()
    {
        var runner = new FakeProcessRunner().Reply(
            3, "", $"Error: stream response \"control-2\" failed: block {Block} not found in any window (status=404 code=not_found)");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Cli(runner).FocusBlockAsync(Session, Block));

        Assert.Contains("code=not_found", error.Message);
        Assert.IsNotType<RemoteControlOffException>(error);
    }

    [Fact]
    public async Task ASelectThatFailsThrowsWithRexsErrorText()
    {
        var runner = new FakeProcessRunner().Reply(3, "", "Error: client target \"client:x\" not found");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Cli(runner).SelectSessionAsync("client:x", Session, Window));

        Assert.Contains("client target \"client:x\" not found", error.Message);
        Assert.IsNotType<RemoteControlOffException>(error);
    }

    // The refusal was not captured live: Remote Control was on while this was
    // written. The text is the one Rex printed when it was off.
    [Fact]
    public async Task ASelectRefusedBecauseRemoteControlIsOffThrowsItsOwnError()
    {
        var runner = new FakeProcessRunner().Reply(1, "", "Error: Rex.app is not accepting actions");

        await Assert.ThrowsAsync<RemoteControlOffException>(() => Cli(runner).SelectSessionAsync(Client, Session, Window));
    }

    [Fact]
    public async Task ACommandWithNoRexCommandThrowsAndStartsNoProcess()
    {
        var runner = new FakeProcessRunner();
        using var log = new LogCapture();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Cli(runner, commandExists: false).FocusWindowAsync(Session, Window));

        Assert.Empty(runner.Calls);
    }
}
