namespace Loupedeck.RexKeypadPlugin;

using RexKeypad;

public class RexKeypadPlugin : Plugin
{
    private readonly Dictionary<string, TileCommand> commands = [];
    private CancellationTokenSource? stop;

    public override bool UsesApplicationApiOnly => true;

    public override bool HasNoApplication => true;

    public RexKeypadPlugin()
    {
        RexKeypad.Log.Info = text => this.Log.Info(text);
        RexKeypad.Log.Warning = text => this.Log.Warning(text);
        RexKeypad.Log.Error = text => this.Log.Error(text);
    }

    public override void Load()
    {
        var backend = RexBackend.CreateDefault();
        var tiles = Tile.CreateAll(backend);
        foreach (var tile in tiles)
        {
            var command = new TileCommand(tile);
            this.commands[tile.Name] = command;
            this.AddDynamicAction(command);
        }
        RexKeypad.Log.Info($"{tiles.Count} tiles registered, polling Rex every second");
        var board = new TileBoard(backend, tiles, tile => this.commands[tile.Name].Redraw());
        this.stop = new CancellationTokenSource();
        var token = this.stop.Token;
        _ = Task.Run(() => board.RunAsync(token));
    }

    // Every reload creates a new copy of the plugin; a loop left running here
    // would keep polling and redrawing next to the new one.
    public override void Unload()
    {
        this.stop?.Cancel();
        this.stop?.Dispose();
        this.stop = null;
    }
}
