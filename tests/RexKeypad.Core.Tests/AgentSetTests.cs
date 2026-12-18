namespace RexKeypad.Tests;

public class AgentSetTests
{
    [Fact]
    public void RanksBlockedThenDoneWorkingIdleAndAnythingElseLast()
    {
        Assert.Equal([4, 3, 2, 1, 0, 0], new[] { "blocked", "done", "working", "idle", "unknown", null }.Select(AgentSet.Rank));
    }

    [Fact]
    public void MostUrgentOfSeveralStatusesWins()
    {
        Assert.Equal("blocked", AgentSet.MostUrgent(["working", "blocked", "idle"]));
        Assert.Equal("done", AgentSet.MostUrgent(["idle", "done", "working"]));
        Assert.Null(AgentSet.MostUrgent([]));
    }

    private static readonly DateTimeOffset Noon = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    private static Agent Only(params RexStatusRecord[] records) => Assert.Single(AgentSet.Collect(new RexState(
        [new RexSession("s", "a", [new RexWindow("w", "logs", [new RexPane("p", "shell", "t", records)])])], null)));

    [Fact]
    public void AFinishedAgentCarriesTheRecordAndTimeOfItsLatestFinishedStatus()
    {
        var agent = Only(new(null, "done", Noon), new("leaf/reader", "done", Noon.AddMinutes(5)), new("old", "idle", Noon.AddHours(1)));

        Assert.Equal(("done", "leaf/reader", Noon.AddMinutes(5)), (agent.Status, agent.DoneRecordId, agent.DoneAt));
    }

    [Fact]
    public void TheRootRecordOfAFinishedAgentHasAnEmptyId()
    {
        var agent = Only(new RexStatusRecord(null, "done", Noon));

        Assert.Equal(("", Noon), (agent.DoneRecordId, agent.DoneAt));
    }

    [Fact]
    public void AFinishedAgentWithNoTimeFromRexHasNone()
    {
        Assert.Null(Only(new RexStatusRecord(null, "done")).DoneAt);
    }

    [Fact]
    public void AnAgentThatIsNotFinishedCarriesNoFinishedTime()
    {
        // The pane also has a finished record, which the blocked one outranks.
        var blocked = Only(new(null, "blocked", Noon), new("leaf/reader", "done", Noon));
        var working = Only(new RexStatusRecord(null, "working", Noon));

        Assert.Equal(("blocked", "", null), (blocked.Status, blocked.DoneRecordId, blocked.DoneAt));
        Assert.Equal(("working", "", null), (working.Status, working.DoneRecordId, working.DoneAt));
    }
}
