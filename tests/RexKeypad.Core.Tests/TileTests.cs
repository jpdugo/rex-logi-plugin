namespace RexKeypad.Tests;

public class TileTests
{
    private static readonly Agent[] Agents =
    [
        new() { BlockId = "b1", SessionId = "s1", WindowId = "w1", Status = "working", Label = "Fix login" },
        new() { BlockId = "b2", SessionId = "s2", WindowId = "w2", Status = "blocked", Label = "api" },
        new() { BlockId = "b3", SessionId = "s2", WindowId = "w2", Status = "done", Label = "" },
    ];

    private static readonly Snapshot Snapshot = new()
    {
        Spaces =
        [
            new() { SessionId = "s1", WindowId = "w1", Name = "web", Status = "working" },
            new() { SessionId = "s2", WindowId = "w2", Name = "api", Status = "blocked" },
        ],
        Agents = Agents,
        Recent = [Agents[1], Agents[0], Agents[2]],
    };

    private static (FakeBackend Backend, IReadOnlyList<Tile> Tiles) Board(Snapshot? snapshot)
    {
        var backend = new FakeBackend { Snapshot = snapshot };
        var tiles = Tile.CreateAll(backend);
        new TileBoard(backend, tiles, _ => { }).Apply(snapshot);
        return (backend, tiles);
    }

    private static Tile Find(IReadOnlyList<Tile> tiles, string name) => tiles.Single(t => t.Name == name);

    [Fact]
    public void Ordinals()
    {
        Assert.Equal(
            ["1st", "2nd", "3rd", "4th", "9th", "11th", "12th", "13th", "21st", "22nd", "23rd", "101st"],
            new[] { 1, 2, 3, 4, 9, 11, 12, 13, 21, 22, 23, 101 }.Select(Tile.Ordinal));
    }

    [Fact]
    public void NamesGroupsAndDescriptions()
    {
        var backend = new FakeBackend();
        var space = new SpaceTile(backend, 3);
        Assert.Equal("rex_space_3", space.Name);
        Assert.Equal("Space 3", space.DisplayName);
        Assert.Equal("Spaces", space.GroupName);
        Assert.Contains("3rd Rex window", space.Description);
        var agent = new AgentTile(backend, 2);
        Assert.Equal("rex_agent_2", agent.Name);
        Assert.Contains("2nd most urgent", agent.Description);
        var recent = new RecentAgentTile(backend, 1);
        Assert.Equal("rex_recent_1", recent.Name);
        Assert.Equal("Recent Agent 1", recent.DisplayName);
        Assert.Contains("1st most recently", recent.Description);
    }

    [Fact]
    public void ThereAreTwentySevenKeysNamedByKindAndSlot()
    {
        var names = Tile.CreateAll(new FakeBackend()).Select(t => t.Name).ToList();
        string[] kinds = ["space", "agent", "recent"];
        Assert.Equal(kinds.SelectMany(kind => Enumerable.Range(1, 9).Select(n => $"rex_{kind}_{n}")), names);
    }

    [Fact]
    public void TwoSpacesAndThreeAgentsFillTheirSlotsAndLeaveTheRestAsPlaceholders()
    {
        var (_, tiles) = Board(Snapshot);

        var filled = new Dictionary<string, (string, string)>
        {
            ["rex_space_1"] = ("working", "web"),
            ["rex_space_2"] = ("blocked", "api"),
            ["rex_agent_1"] = ("working", "Fix login"),
            ["rex_agent_2"] = ("blocked", "api"),
            // An agent with no label keeps the placeholder.
            ["rex_agent_3"] = ("done", "Agent 3"),
            ["rex_recent_1"] = ("blocked", "api"),
            ["rex_recent_2"] = ("working", "Fix login"),
            ["rex_recent_3"] = ("done", "Recent 3"),
        };
        foreach (var tile in tiles)
        {
            if (filled.TryGetValue(tile.Name, out var face))
            {
                Assert.Equal(face, (tile.Status, tile.Label));
            }
            else
            {
                Assert.Equal((TileStatus.None, tile.Placeholder), (tile.Status, tile.Label));
                Assert.Null(tile.Press());
            }
        }
    }

    [Fact]
    public void TilesClearOnAnEmptySnapshot()
    {
        var backend = new FakeBackend();
        Tile[] tiles = [new SpaceTile(backend, 2), new AgentTile(backend, 1), new RecentAgentTile(backend, 1)];
        foreach (var tile in tiles) tile.Update(Snapshot);
        foreach (var tile in tiles) tile.Update(Snapshot.Empty);
        Assert.Equal(
            [("none", "Space 2"), ("none", "Agent 1"), ("none", "Recent 1")],
            tiles.Select(t => (t.Status, t.Label)));
    }

    [Fact]
    public void ASpaceWithNoAgentsShowsItsNameAndCanStillBePressed()
    {
        var (_, tiles) = Board(new Snapshot { Spaces = [new() { SessionId = "s1", WindowId = "w1", Name = "notes", Status = null }] });
        var space = Find(tiles, "rex_space_1");

        Assert.Equal((TileStatus.None, "notes"), (space.Status, space.Label));
        Assert.NotNull(space.Press());
    }

    [Theory]
    [InlineData("rex_space_9")]
    [InlineData("rex_agent_1")]
    [InlineData("rex_recent_9")]
    public async Task OfflineAnyPressOnlyBringsTheWindowForward(string name)
    {
        var (backend, tiles) = Board(null);

        await Find(tiles, name).Press()!;

        await backend.BroughtForward;
        Assert.Equal(1, backend.BringForwardCount);
        Assert.Empty(backend.Calls);
    }

    [Theory]
    [InlineData("rex_agent_2", "focus s2/w2/b2")]
    [InlineData("rex_recent_1", "focus s2/w2/b2")]
    public async Task AnAgentOrRecentPressBringsTheWindowForwardAndFocusesTheAgent(string name, string call)
    {
        var (backend, tiles) = Board(Snapshot);

        await Find(tiles, name).Press()!;

        await backend.BroughtForward;
        Assert.Equal(1, backend.BringForwardCount);
        Assert.Equal([call], backend.Calls);
    }

    [Fact]
    public async Task BringingTheWindowForwardThatNeverFinishesDoesNotHoldUpThePress()
    {
        var (backend, tiles) = Board(Snapshot);
        backend.OnBringForward = () => new TaskCompletionSource().Task;

        var press = Find(tiles, "rex_agent_1").Press()!;

        Assert.Same(press, await Task.WhenAny(press, Task.Delay(TimeSpan.FromSeconds(5))));
        Assert.Equal(["focus s1/w1/b1"], backend.Calls);
    }

    [Fact]
    public async Task ASpacePressBringsTheWindowForwardAndShowsItsWindowWithoutReadingRex()
    {
        var (backend, tiles) = Board(Snapshot);
        // A read during the press would hit this and fail it.
        backend.Snapshot = null;

        await Find(tiles, "rex_space_2").Press()!;

        Assert.Equal(["show s2/w2"], backend.Calls);
        Assert.Equal(0, backend.SnapshotReads);
        await backend.BroughtForward;
        Assert.Equal(1, backend.BringForwardCount);
    }

    [Fact]
    public async Task AFailedCommandIsLoggedAndTheNextPressStillRuns()
    {
        var (backend, tiles) = Board(Snapshot);
        backend.OnCommand = call => call == "focus s1/w1/b1"
            ? Task.FromException(new InvalidOperationException("pane gone"))
            : Task.CompletedTask;
        using var log = new LogCapture();

        await Find(tiles, "rex_agent_1").Press()!;
        await Find(tiles, "rex_agent_2").Press()!;

        Assert.Equal(["focus s1/w1/b1", "focus s2/w2/b2"], backend.Calls);
        var error = Assert.Single(log.Errors);
        Assert.Contains("rex_agent_1", error);
        Assert.Contains("pane gone", error);
    }

    [Fact]
    public async Task TwoPressesIssuedTogetherRunOneAfterTheOther()
    {
        var (backend, tiles) = Board(Snapshot);
        var firstMayFinish = new TaskCompletionSource();
        backend.OnCommand = call => call == "focus s1/w1/b1" ? firstMayFinish.Task : Task.CompletedTask;
        try
        {
            var first = Find(tiles, "rex_agent_1").Press()!;
            var second = Find(tiles, "rex_agent_2").Press()!;
            await Task.Delay(50);

            Assert.Equal(["focus s1/w1/b1"], backend.Calls);
            Assert.False(second.IsCompleted);

            firstMayFinish.SetResult();
            await Task.WhenAll(first, second);
            Assert.Equal(["focus s1/w1/b1", "focus s2/w2/b2"], backend.Calls);
        }
        finally
        {
            // The press gate is shared by every tile; never leave it held.
            firstMayFinish.TrySetResult();
        }
    }
}
