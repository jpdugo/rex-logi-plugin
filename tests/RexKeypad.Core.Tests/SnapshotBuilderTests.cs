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
