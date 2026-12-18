namespace RexKeypad.Tests;

public class SeenAgentsTests
{
    private static Agent A(string block, string status) => new() { BlockId = block, Status = status };

    [Fact]
    public void AMarkedDoneAgentComesOutIdleAndTheOthersAsTheyAre()
    {
        var seen = new SeenAgents();
        seen.Mark(A("a", "done"));

        var shown = seen.Apply([A("a", "done"), A("b", "done"), A("c", "working")]);

        Assert.Equal([("a", "idle"), ("b", "done"), ("c", "working")], shown.Select(x => (x.BlockId, x.Status)));
    }

    [Theory]
    [InlineData("blocked")]
    [InlineData("working")]
    [InlineData("idle")]
    public void OnlyADoneAgentCanBeMarked(string status)
    {
        var seen = new SeenAgents();
        seen.Mark(A("a", status));

        Assert.Equal("done", Assert.Single(seen.Apply([A("a", "done")])).Status);
    }

    [Fact]
    public void TheUnseenAreTheFinishedAgentsNobodyMarked()
    {
        var seen = new SeenAgents();
        seen.Mark(A("a", "done"));

        var unseen = seen.Unseen([A("a", "done"), A("b", "done"), A("c", "working"), A("d", "blocked")]);

        Assert.Equal(["b"], unseen.Select(x => x.BlockId));
    }

    // The poll applies the marks while key presses add them, on other threads.
    [Fact]
    public void MarkingWhileApplyingFromOtherThreadsIsSafeAndKeepsEveryMark()
    {
        var seen = new SeenAgents();
        var agents = Enumerable.Range(0, 200).Select(n => A($"p{n}", "done")).ToList();

        Parallel.For(0, 400, i =>
        {
            if (i % 2 == 0) seen.Mark(agents[i / 2]);
            else Assert.Equal(agents.Count, seen.Apply(agents).Count);
        });

        Assert.All(seen.Apply(agents), a => Assert.Equal("idle", a.Status));
    }
}
