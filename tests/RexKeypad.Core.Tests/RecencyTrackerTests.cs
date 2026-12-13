namespace RexKeypad.Tests;

public class RecencyTrackerTests
{
    private sealed record Item(string Id, string Status = "idle");

    private static Item I(string id, string status = "idle") => new(id, status);

    private static IReadOnlyList<Item> Rank(RecencyTracker tracker, params Item[] items) =>
        tracker.Rank(items, i => i.Id, i => i.Status);

    private static IEnumerable<string> Ids(IEnumerable<Item> items) => items.Select(i => i.Id);

    [Fact]
    public void FirstCallKeepsTheGivenOrder()
    {
        var tracker = new RecencyTracker();
        Assert.Equal(["a", "b", "c"], Ids(Rank(tracker, I("a"), I("b"), I("c"))));
    }

    [Fact]
    public void AStatusChangeMovesTheItemToTheFront()
    {
        var tracker = new RecencyTracker();
        Rank(tracker, I("a"), I("b"), I("c"));
        Assert.Equal(["c", "a", "b"], Ids(Rank(tracker, I("a"), I("b"), I("c", "working"))));
    }

    [Fact]
    public void AnItemThatAppearsLaterCountsAsActivity()
    {
        var tracker = new RecencyTracker();
        Rank(tracker, I("a"), I("b"));
        Assert.Equal(["d", "a", "b"], Ids(Rank(tracker, I("a"), I("b"), I("d"))));
    }

    [Fact]
    public void RepeatedCallsWithoutStatusChangesKeepTheOrder()
    {
        var tracker = new RecencyTracker();
        Rank(tracker, I("a"), I("b"), I("c"));
        Assert.Equal(["a", "b", "c"], Ids(Rank(tracker, I("a"), I("b"), I("c"))));
    }

    [Fact]
    public void AnItemThatDisappearsAndComesBackIsTreatedAsNewActivity()
    {
        var tracker = new RecencyTracker();
        Rank(tracker, I("a"), I("b"));
        Rank(tracker, I("b"));
        Assert.Equal(["a", "b"], Ids(Rank(tracker, I("a"), I("b"))));
    }

    // Pressing a Recent key on a finished agent marks it seen, so the plugin
    // shows its `done` as `idle`. Ranking must not read that as activity, or
    // the pressed key would move.
    [Theory]
    [InlineData("done", "idle")]
    [InlineData("idle", "done")]
    public void ChangingBetweenDoneAndIdleKeepsThePosition(string from, string to)
    {
        var tracker = new RecencyTracker();
        Rank(tracker, I("a"), I("b", from), I("c"));
        Assert.Equal(["a", "b", "c"], Ids(Rank(tracker, I("a"), I("b", to), I("c"))));
    }

    [Fact]
    public void AgentsThatFinishAndAreThenLookedAtStayWhereTheFinishPutThem()
    {
        var tracker = new RecencyTracker();
        Rank(tracker, I("a"), I("b", "working"), I("c"));
        Assert.Equal(["b", "a", "c"], Ids(Rank(tracker, I("a"), I("b", "done"), I("c"))));
        Assert.Equal(["b", "a", "c"], Ids(Rank(tracker, I("a"), I("b", "idle"), I("c"))));
    }

    [Fact]
    public void FocusingAKeyDoesNotReorderButAStatusChangeDoes()
    {
        var tracker = new RecencyTracker();
        Rank(tracker, I("a"), I("b", "working"), I("c"));
        Assert.Equal(["a", "b", "c"], Ids(Rank(tracker, I("a"), I("b", "working"), I("c"))));
        Assert.Equal(["b", "a", "c"], Ids(Rank(tracker, I("a"), I("b", "done"), I("c"))));
    }

    // The poll loop and a key press both rank on different threads.
    [Fact]
    public void RankingFromSeveralThreadsAtOnceIsSafe()
    {
        var tracker = new RecencyTracker();
        string[] statuses = ["idle", "working", "blocked", "done"];
        Parallel.For(0, 2000, i =>
        {
            // Items come and go and change status, so every call adds, updates and removes.
            var items = Enumerable.Range(0, 1 + i % 20).Select(n => new Item($"w{n}:p{i % 3}", statuses[(i + n) % 4])).ToArray();
            Assert.Equal(items.Length, Rank(tracker, items).Count);
        });
    }
}
