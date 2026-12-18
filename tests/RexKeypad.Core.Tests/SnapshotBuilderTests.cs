namespace RexKeypad.Tests;

public class SnapshotBuilderTests
{
    private static RexStatusRecord Rec(string state, string? id = null) => new(id, state);

    private static RexPane Pane(string block, string state, string title = "t", string label = "notes.md") =>
        new(block, label, title, [Rec(state)]);

    private static RexWindow Win(string id, string label, params RexPane[] panes) => new(id, label, panes);

    private static RexSession Session(string id, string label, params RexWindow[] windows) => new(id, label, windows);

    private static RexState State(params RexSession[] sessions) => new(sessions, null);

    private static Snapshot Build(params RexSession[] sessions) => new SnapshotBuilder().Build(State(sessions));

    [Fact]
    public void AgentsOfEverySessionFormOneListMostUrgentFirst()
    {
        var snapshot = Build(
            Session("sa", "a", Win("w1", "logs", Pane("idle1", "idle"))),
            Session("sb", "b", Win("w2", "logs", Pane("done1", "done"))),
            Session("sc", "c", Win("w3", "logs", Pane("work1", "working"), Pane("block1", "blocked"))));

        Assert.Equal(["block1", "done1", "work1", "idle1"], snapshot.Agents.Select(a => a.BlockId));
        var blocked = snapshot.Agents[0];
        Assert.Equal(("sc", "w3", "blocked"), (blocked.SessionId, blocked.WindowId, blocked.Status));
    }

    [Fact]
    public void EqualAgentsKeepSessionThenWindowOrder()
    {
        var snapshot = Build(
            Session("sa", "a", Win("w1", "x", Pane("p1", "working")), Win("w2", "y", Pane("p2", "working"))),
            Session("sb", "b", Win("w3", "z", Pane("p3", "working"))));

        Assert.Equal(["p1", "p2", "p3"], snapshot.Agents.Select(a => a.BlockId));
    }

    [Fact]
    public void PaneWithoutRecordsIsNotAnAgentButItsWindowStillGetsASpace()
    {
        var snapshot = Build(Session("sa", "a", Win("w1", "logs", new RexPane("p1", "shell", "", []))));

        Assert.Empty(snapshot.Agents);
        var space = Assert.Single(snapshot.Spaces);
        Assert.Null(space.Status);
    }

    [Fact]
    public void PaneShowsItsMostUrgentRecord()
    {
        var pane = new RexPane("p1", "shell", "t", [Rec("working"), Rec("blocked", "leaf/reader")]);
        var snapshot = Build(Session("sa", "a", Win("w1", "logs", pane)));

        Assert.Equal("blocked", Assert.Single(snapshot.Agents).Status);
    }

    [Fact]
    public void WindowStatusIsItsMostUrgentAgent()
    {
        var snapshot = Build(Session("sa", "a", Win("w1", "logs", Pane("p1", "idle"), Pane("p2", "working"))));

        Assert.Equal("working", Assert.Single(snapshot.Spaces).Status);
    }

    [Fact]
    public void SpacesListEachSessionsWindowsInOrder()
    {
        var snapshot = Build(
            Session("sa", "a", Win("w1", "one", Pane("p1", "idle")), Win("w2", "two", Pane("p2", "idle"))),
            Session("sb", "b", Win("w3", "three", Pane("p3", "idle"))));

        Assert.Equal([("sa", "w1"), ("sa", "w2"), ("sb", "w3")], snapshot.Spaces.Select(s => (s.SessionId, s.WindowId)));
    }

    [Fact]
    public void GeneratedWindowLabelFallsBackToTheSessionLabel()
    {
        var snapshot = Build(Session("sa", "wispy-valley",
            Win("w1", "Window f8d3e745", Pane("p1", "idle")),
            Win("w2", "logs", Pane("p2", "idle"))));

        Assert.Equal(["wispy-valley", "logs"], snapshot.Spaces.Select(s => s.Name));
    }

    [Fact]
    public void AgentIsLabelledWithItsTerminalTitleCutWhenDrawn()
    {
        var snapshot = Build(Session("sa", "a", Win("w1", "logs", Pane("p1", "idle", title: "Plan de HANDOFF.md"))));

        var label = Assert.Single(snapshot.Agents).Label;
        Assert.Equal("Plan de HANDOFF.md", label);
        Assert.NotEqual(label, TileFaces.LabelText(label));
        Assert.EndsWith("…", TileFaces.LabelText(label));
    }

    [Fact]
    public void EmptyTitleFallsBackToPaneLabelThenSessionForShell()
    {
        var snapshot = Build(Session("rex-plugin", "rex-plugin", Win("w1", "logs",
            Pane("p1", "idle", title: "", label: "shell"),
            Pane("p2", "idle", title: "  ", label: "notes.md"))));

        Assert.Equal(["rex-plugin", "notes.md"], snapshot.Agents.Select(a => a.Label));
    }

    [Fact]
    public void RecentMovesAnAgentWhoseStatusChangedButNotDoneTurningIdle()
    {
        var builder = new SnapshotBuilder();
        RexState At(string statusA, string statusC) => State(Session("sa", "a", Win("w1", "logs",
            Pane("a", statusA), Pane("b", "idle"), Pane("c", statusC))));

        Assert.Equal(["c", "a", "b"], builder.Build(At("working", "done")).Recent.Select(a => a.BlockId));
        // a goes working -> blocked and moves to the front; c goes done -> idle and stays where it was.
        var next = builder.Build(At("blocked", "idle"));
        Assert.Equal(["a", "c", "b"], next.Recent.Select(a => a.BlockId));
        Assert.Equal("blocked", next.Recent[0].Status);
    }

    // Marks an agent of the last build as seen, as an accepted key press does.
    private static void MarkSeen(SnapshotBuilder builder, Snapshot snapshot, string block) =>
        builder.MarkSeen(snapshot.Agents.Single(a => a.BlockId == block));

    [Fact]
    public void ASeenFinishedAgentIsListedAsIdleBelowAWorkingOne()
    {
        var builder = new SnapshotBuilder();
        var state = State(Session("sa", "a", Win("w1", "logs", Pane("a", "done"), Pane("b", "working"))));

        MarkSeen(builder, builder.Build(state), "a");
        var next = builder.Build(state);

        Assert.Equal([("b", "working"), ("a", "idle")], next.Agents.Select(a => (a.BlockId, a.Status)));
    }

    [Fact]
    public void SeenAgentsSortAmongIdleOnesInRexOrder()
    {
        var builder = new SnapshotBuilder();
        var state = State(Session("sa", "a", Win("w1", "logs", Pane("i", "idle"), Pane("d1", "done"), Pane("d2", "done"))));

        var first = builder.Build(state);
        MarkSeen(builder, first, "d2");
        MarkSeen(builder, first, "d1");

        Assert.Equal(["i", "d1", "d2"], builder.Build(state).Agents.Select(a => a.BlockId));
    }

    [Fact]
    public void ASeenAgentThatReportsAnotherStatusIsFinishedAgainWhenItNextReportsDone()
    {
        var builder = new SnapshotBuilder();
        RexState At(string status) => State(Session("sa", "a", Win("w1", "logs", Pane("a", status))));

        MarkSeen(builder, builder.Build(At("done")), "a");
        Assert.Equal("idle", Assert.Single(builder.Build(At("done")).Agents).Status);
        builder.Build(At("working"));

        Assert.Equal("done", Assert.Single(builder.Build(At("done")).Agents).Status);
    }

    [Fact]
    public void ASeenAgentMissingFromOneReadLosesItsMark()
    {
        var builder = new SnapshotBuilder();
        var with = State(Session("sa", "a", Win("w1", "logs", Pane("a", "done"))));

        MarkSeen(builder, builder.Build(with), "a");
        builder.Build(State(Session("sa", "a", Win("w1", "logs"))));

        Assert.Equal("done", Assert.Single(builder.Build(with).Agents).Status);
    }

    [Theory]
    [InlineData("blocked")]
    [InlineData("working")]
    public void PressingAnAgentThatIsNotFinishedMarksNothing(string status)
    {
        var builder = new SnapshotBuilder();
        RexState At(string s) => State(Session("sa", "a", Win("w1", "logs", Pane("a", s))));

        MarkSeen(builder, builder.Build(At(status)), "a");

        Assert.Equal(status, Assert.Single(builder.Build(At(status)).Agents).Status);
        Assert.Equal("done", Assert.Single(builder.Build(At("done")).Agents).Status);
    }

    [Fact]
    public void AWindowWhoseOnlyFinishedAgentIsSeenIsIdle()
    {
        var builder = new SnapshotBuilder();
        var state = State(Session("sa", "a", Win("w1", "logs", Pane("a", "done"), Pane("b", "idle"))));

        MarkSeen(builder, builder.Build(state), "a");

        Assert.Equal("idle", Assert.Single(builder.Build(state).Spaces).Status);
    }

    [Fact]
    public void MarkingAnAgentSeenDoesNotMoveItInRecentButItsNextStatusChangeDoes()
    {
        var builder = new SnapshotBuilder();
        RexState At(string statusA, string statusC) => State(Session("sa", "a", Win("w1", "logs",
            Pane("a", statusA), Pane("b", "idle"), Pane("c", statusC))));

        builder.Build(At("working", "done"));
        // a turns blocked and moves ahead of c.
        var before = builder.Build(At("blocked", "done"));
        Assert.Equal(["a", "c", "b"], before.Recent.Select(a => a.BlockId));

        MarkSeen(builder, before, "c");
        var seen = builder.Build(At("blocked", "done"));
        Assert.Equal("idle", seen.Recent[1].Status);
        Assert.Equal(["a", "c", "b"], seen.Recent.Select(a => a.BlockId));

        Assert.Equal(["c", "a", "b"], builder.Build(At("blocked", "working")).Recent.Select(a => a.BlockId));
    }

    [Fact]
    public void ASpaceNeedsItsBlockedAgentBeforeAFinishedOne()
    {
        var snapshot = Build(Session("sa", "a", Win("w1", "logs", Pane("d", "done"), Pane("b", "blocked"))));

        Assert.Equal("b", Assert.Single(snapshot.Spaces).Attention?.BlockId);
    }

    [Fact]
    public void ASpaceWithTwoFinishedAgentsNeedsTheFirstInRexOrder()
    {
        var snapshot = Build(Session("sa", "a", Win("w1", "logs", Pane("w", "working"), Pane("d1", "done"), Pane("d2", "done"))));

        Assert.Equal("d1", Assert.Single(snapshot.Spaces).Attention?.BlockId);
    }

    [Fact]
    public void ASpaceWhoseFinishedAgentIsSeenNeedsNothing()
    {
        var builder = new SnapshotBuilder();
        var state = State(Session("sa", "a", Win("w1", "logs", Pane("d", "done"), Pane("w", "working"))));

        MarkSeen(builder, builder.Build(state), "d");

        Assert.Null(Assert.Single(builder.Build(state).Spaces).Attention);
    }

    // Stands in for the Rex app's receipts: says the user has looked at these
    // blocks, and records which agents it was asked about.
    private sealed class FakeReceipts(params string[] seen) : ISeenReceipts
    {
        public List<string[]> Asked { get; } = [];
        public HashSet<string> Seen { get; } = [.. seen];

        public IReadOnlyCollection<string> SeenAmong(IReadOnlyList<Agent> finished)
        {
            Asked.Add(finished.Select(a => a.BlockId).ToArray());
            return Seen;
        }
    }

    [Fact]
    public void AFinishedAgentTheUserLookedAtInRexIsListedAsIdleBelowAWorkingOne()
    {
        var builder = new SnapshotBuilder(new FakeReceipts("a"));
        var state = State(Session("sa", "a", Win("w1", "logs", Pane("a", "done"), Pane("b", "working"), Pane("c", "done"))));

        var snapshot = builder.Build(state);

        Assert.Equal([("c", "done"), ("b", "working"), ("a", "idle")], snapshot.Agents.Select(a => (a.BlockId, a.Status)));
        Assert.Equal("c", Assert.Single(snapshot.Spaces).Attention?.BlockId);
    }

    [Fact]
    public void AnAgentSeenInRexThatReportsAnotherStatusIsFinishedAgainAndAskedAboutAgain()
    {
        var receipts = new FakeReceipts("a");
        var builder = new SnapshotBuilder(receipts);
        RexState At(string status) => State(Session("sa", "a", Win("w1", "logs", Pane("a", status))));

        Assert.Equal("idle", Assert.Single(builder.Build(At("done")).Agents).Status);
        builder.Build(At("working"));
        receipts.Seen.Clear();

        Assert.Equal("done", Assert.Single(builder.Build(At("done")).Agents).Status);
        Assert.Equal([["a"], ["a"]], receipts.Asked);
    }

    [Fact]
    public void OnlyFinishedAgentsNobodyHasMarkedAreAskedAbout()
    {
        var receipts = new FakeReceipts();
        var builder = new SnapshotBuilder(receipts);
        var state = State(Session("sa", "a", Win("w1", "logs",
            Pane("pressed", "done"), Pane("unseen", "done"), Pane("b", "blocked"), Pane("w", "working"), Pane("i", "idle"))));

        MarkSeen(builder, builder.Build(state), "pressed");
        builder.Build(state);

        Assert.Equal([["pressed", "unseen"], ["unseen"]], receipts.Asked);
    }

    [Fact]
    public void WithNoFinishedAgentLeftUnseenRexIsNotAsked()
    {
        var receipts = new FakeReceipts("a");
        var builder = new SnapshotBuilder(receipts);
        var state = State(Session("sa", "a", Win("w1", "logs", Pane("a", "done"), Pane("w", "working"))));

        builder.Build(state);
        builder.Build(state);

        Assert.Single(receipts.Asked);
    }

    [Fact]
    public void ABlockedAgentIsNeverSeenEvenWhenRexNamesIt()
    {
        var builder = new SnapshotBuilder(new FakeReceipts("b", "d"));
        var state = State(Session("sa", "a", Win("w1", "logs", Pane("b", "blocked"), Pane("d", "done"))));

        Assert.Equal([("b", "blocked"), ("d", "idle")], builder.Build(state).Agents.Select(a => (a.BlockId, a.Status)));
    }

    [Fact]
    public void WhenRexNamesNothingAKeyPressStillMarksItsAgent()
    {
        var builder = new SnapshotBuilder(new FakeReceipts());
        var state = State(Session("sa", "a", Win("w1", "logs", Pane("a", "done"), Pane("b", "done"))));

        MarkSeen(builder, builder.Build(state), "a");

        Assert.Equal([("b", "done"), ("a", "idle")], builder.Build(state).Agents.Select(a => (a.BlockId, a.Status)));
    }

    [Fact]
    public void BecomingSeenInRexDoesNotMoveAnAgentInRecent()
    {
        var receipts = new FakeReceipts();
        var builder = new SnapshotBuilder(receipts);
        RexState At(string statusA, string statusC) => State(Session("sa", "a", Win("w1", "logs",
            Pane("a", statusA), Pane("b", "idle"), Pane("c", statusC))));

        builder.Build(At("working", "done"));
        Assert.Equal(["a", "c", "b"], builder.Build(At("blocked", "done")).Recent.Select(a => a.BlockId));

        receipts.Seen.Add("c");
        var seen = builder.Build(At("blocked", "done"));

        Assert.Equal("idle", seen.Recent[1].Status);
        Assert.Equal(["a", "c", "b"], seen.Recent.Select(a => a.BlockId));
    }

    private sealed class BrokenReceipts : ISeenReceipts
    {
        public IReadOnlyCollection<string> SeenAmong(IReadOnlyList<Agent> finished) => throw new InvalidOperationException("boom");
    }

    [Fact]
    public void AReceiptSourceThatThrowsLeavesTheSnapshotBuiltAndIsLoggedOnceWhileItRepeats()
    {
        var builder = new SnapshotBuilder(new BrokenReceipts());
        var state = State(Session("sa", "a", Win("w1", "logs", Pane("a", "done"))));
        using var log = new LogCapture();

        builder.Build(state);
        var snapshot = builder.Build(state);

        Assert.Equal("done", Assert.Single(snapshot.Agents).Status);
        Assert.Contains("boom", Assert.Single(log.Errors));
    }

    // The whole chain on the captured files: Rex's reply, the app's
    // preferences, and the keys' list.
    [Fact]
    public async Task TheCapturedReplyAndPreferencesShowTheAgentWithAReceiptAsSeen()
    {
        static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);
        const string command = "/home/test/Library/Application Support/com.superlogical.rex/RexServer/Versions/Current/Rex Server.app/Contents/MacOS/rex";
        var runner = new FakeProcessRunner().Reply(0, File.ReadAllText(Fixture("snapshot-three-sessions.json")));
        var cli = new RexCli(runner, path => path == command, "/home/test");
        var receipts = new RexAppReceipts(
            _ => new FileStamp(DateTime.UnixEpoch, 1), _ => File.ReadAllBytes(Fixture("rex-preferences.plist")), "/home/test");

        var snapshot = new SnapshotBuilder(receipts).Build((await cli.ReadAsync())!);

        Assert.Equal(
            [("0013", "blocked"), ("0008", "done"), ("0010", "done"), ("0004", "idle"), ("0005", "idle"), ("0014", "idle")],
            snapshot.Agents.Select(a => (a.BlockId[^4..], a.Status)));
    }

    [Fact]
    public void TenthAgentIsListedButHasNoKey()
    {
        var panes = Enumerable.Range(1, 10).Select(n => Pane($"p{n}", "working", title: $"agent {n}")).ToArray();
        var snapshot = Build(Session("sa", "a", Win("w1", "logs", panes)));
        var backend = new FakeBackend { Snapshot = snapshot };
        var tiles = Tile.CreateAll(backend);
        new TileBoard(backend, tiles, _ => { }).Apply(snapshot);

        Assert.Equal(10, snapshot.Agents.Count);
        Assert.Equal(9, tiles.Count(t => t.Name.StartsWith("rex_agent_") && t.Status != TileStatus.None));
        Assert.Equal("agent 9", tiles.Single(t => t.Name == "rex_agent_9").Label);
    }
}
