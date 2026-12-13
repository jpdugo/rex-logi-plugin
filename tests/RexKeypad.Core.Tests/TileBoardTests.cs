namespace RexKeypad.Tests;

public class TileBoardTests
{
    private static readonly FakeBackend NoRex = new();

    private sealed class FakeTile : Tile
    {
        private readonly Action<FakeTile>? update;

        public FakeTile(int slot, string status = "none", Action<FakeTile>? update = null)
            : base(NoRex, "Fake", slot, "", "")
        {
            Status = status;
            this.update = update;
        }

        public override void Update(Snapshot snapshot) => update?.Invoke(this);

        protected override Task? Act() => null;
    }

    [Fact]
    public void ATileThatCannotBeUpdatedIsReportedOnceAndDoesNotStopTheOthers()
    {
        using var log = new LogCapture();
        var broken = new FakeTile(1, update: _ => throw new InvalidOperationException("snapshot shape changed"));
        var after = new FakeTile(2, update: t => t.Status = "done");
        var changed = new List<Tile>();
        var board = new TileBoard(NoRex, [broken, after], changed.Add);

        board.Apply(Snapshot.Empty);
        board.Apply(Snapshot.Empty);

        var error = Assert.Single(log.Errors);
        Assert.Contains("rex_fake_1", error);
        // The tile after the broken one still updated, and only announced the change.
        Assert.Equal([after], changed);
        Assert.Equal("done", after.Status);
    }

    [Fact]
    public void NoSnapshotShowsEveryOneOfTheTwentySevenTilesAsOffline()
    {
        var tiles = Tile.CreateAll(NoRex);
        var changed = new List<Tile>();
        var board = new TileBoard(NoRex, tiles, changed.Add);
        board.Apply(new Snapshot
        {
            Spaces = [new() { SessionId = "s1", WindowId = "w1", Name = "web", Status = "working" }],
            Agents = [new() { BlockId = "b1", SessionId = "s1", WindowId = "w1", Status = "idle", Label = "x" }],
        });

        board.Apply(null);

        Assert.Equal(27, tiles.Count);
        Assert.All(tiles, t => Assert.Equal(("offline", "offline"), (t.Status, t.Label)));
    }

    [Fact]
    public void ATileIsRedrawnOnlyWhenItsStatusOrLabelChanged()
    {
        var label = "a";
        var tile = new FakeTile(1, "idle", update: t => t.Label = label);
        var changed = new List<Tile>();
        var board = new TileBoard(NoRex, [tile], changed.Add);
        board.Apply(Snapshot.Empty);
        changed.Clear();

        board.Apply(Snapshot.Empty);
        Assert.Empty(changed);

        label = "b";
        board.Apply(Snapshot.Empty);
        Assert.Equal([tile], changed);
    }

    [Fact]
    public async Task TheFirstPollRedrawsEveryTileEvenWhenNothingChanged()
    {
        var tiles = new[] { new FakeTile(1, "idle"), new FakeTile(2, "idle") };
        var changed = new List<Tile>();
        using var stop = new CancellationTokenSource();
        var backend = new FakeBackend { Snapshot = Snapshot.Empty };
        var board = new TileBoard(backend, tiles, tile =>
        {
            changed.Add(tile);
            if (changed.Count == tiles.Length) stop.Cancel();
        });

        var run = board.RunAsync(stop.Token);

        Assert.Same(run, await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(5))));
        Assert.Equal(tiles, changed);
    }

    [Fact]
    public async Task ABackendThatThrowsIsShownAsOffline()
    {
        var tile = new FakeTile(1, "idle");
        using var stop = new CancellationTokenSource();
        using var log = new LogCapture();
        var board = new TileBoard(new ThrowingBackend(), [tile], _ => stop.Cancel());

        await board.RunAsync(stop.Token);

        Assert.Equal("offline", tile.Status);
    }

    private sealed class ThrowingBackend : IRexBackend
    {
        public Task<Snapshot?> GetSnapshotAsync() => throw new InvalidOperationException("reader broke");
        public Task ShowSpaceAsync(Space space) => throw new NotSupportedException();
        public Task FocusAgentAsync(Agent agent) => throw new NotSupportedException();
        public Task BringWindowForwardAsync() => throw new NotSupportedException();
    }
}
