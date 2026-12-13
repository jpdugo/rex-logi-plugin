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
}
