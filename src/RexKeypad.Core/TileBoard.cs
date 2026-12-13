namespace RexKeypad;

// Polls Rex and keeps every tile's status and label current, calling
// `changed` for each tile whose face needs redrawing.
public sealed class TileBoard(IRexBackend backend, IReadOnlyList<Tile> tiles, Action<Tile> changed)
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    // A tile whose snapshot cannot be applied is left showing what it showed
    // before. Each failure is reported once per tile, because the poll runs every
    // second and would otherwise fill the log with the same line.
    private readonly HashSet<string> warnedTiles = [];

    public IReadOnlyList<Tile> Tiles => tiles;

    // Never throws. A single bad tile must not stop the remaining slots from
    // updating, nor take down the poll loop that schedules the next run.
    public void Apply(Snapshot? snapshot)
    {
        foreach (var tile in tiles)
        {
            try
            {
                var (status, label) = (tile.Status, tile.Label);
                tile.Update(snapshot ?? Snapshot.Empty);
                if (snapshot is null)
                {
                    tile.Status = TileStatus.Offline;
                    tile.Label = "offline";
                }
                if (status != tile.Status || label != tile.Label) changed(tile);
            }
            catch (Exception e)
            {
                if (warnedTiles.Add(tile.Name))
                {
                    Log.Error($"tile '{tile.Name}' could not be updated and keeps its last state: {e.Message}");
                }
            }
        }
    }

    // Each poll starts only after the previous one finished, so a slow Rex
    // never produces overlapping polls that could apply snapshots out of order.
    //
    // `Update()` is also what gives each tile the window or agent its press
    // acts on, so without this loop the keys would go stale as well as static.
    public async Task RunAsync(CancellationToken cancel)
    {
        var online = true;
        var first = true;
        while (!cancel.IsCancellationRequested)
        {
            // The backend reports an unreachable Rex as null and logs why. An
            // exception is a backend bug, and also reads as offline. Either way
            // only the change is logged, not every second it lasts.
            Snapshot? snapshot = null;
            var reason = "";
            try
            {
                snapshot = await backend.GetSnapshotAsync();
            }
            catch (Exception e)
            {
                reason = $": {e.Message}";
            }
            if (snapshot is null && online) Log.Warning($"Rex is not reachable, tiles show offline{reason}");
            if (snapshot is not null && !online) Log.Info("Rex is reachable again");
            online = snapshot is not null;
            Apply(snapshot);
            // The service keeps faces from an earlier run (or an earlier install)
            // and only asks again when told, so a tile whose state matches its
            // initial one would never be refreshed.
            if (first)
            {
                first = false;
                foreach (var tile in tiles) changed(tile);
            }
            try
            {
                await Task.Delay(PollInterval, cancel);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
