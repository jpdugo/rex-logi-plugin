namespace Loupedeck.RexKeypadPlugin;

using RexKeypad;

// One key action per tile, added by RexKeypadPlugin. Each keeps the tile's name
// (`rex_space_1` and so on): profiles refer to keys by it, and it names the
// icon in actionicons/ and actionsymbols/. The service also tries to create one
// itself and logs a harmless warning because there is no parameterless
// constructor.
public sealed class TileCommand : PluginDynamicCommand
{
    private readonly Tile tile;

    // A face that fails to draw is reported once per tile, not on every redraw.
    private bool imageFailureLogged;

    public TileCommand(Tile tile)
        : base(tile.DisplayName, tile.Description, tile.GroupName, DeviceType.All)
    {
        this.tile = tile;
        this.Name = tile.Name;
    }

    public void Redraw()
    {
        try
        {
            this.ActionImageChanged();
        }
        catch (Exception e)
        {
            this.Log.Error(e, $"could not redraw '{this.Name}'");
        }
    }

    // Tile.Press never lets a command failure escape (it logs and ends the
    // press), so this only catches a fault in the press itself.
    protected override void RunCommand(string actionParameter)
    {
        this.tile.Press()?.ContinueWith(
            press => this.Log.Warning($"'{this.Name}' press failed: {press.Exception?.GetBaseException().Message}"),
            TaskContinuationOptions.OnlyOnFaulted);
    }

    // An exception here shows Logitech's yellow warning sign on the key, so a
    // face that cannot be drawn is logged and answered with a blank image.
    protected override BitmapImage GetCommandImage(string actionParameter, PluginImageSize imageSize)
    {
        try
        {
            return BitmapImage.FromArray(this.tile.Image);
        }
        catch (Exception e)
        {
            if (!this.imageFailureLogged)
            {
                this.imageFailureLogged = true;
                this.Log.Error(e, $"could not draw '{this.Name}', showing a blank key");
            }
            using var blank = new BitmapBuilder(imageSize);
            return blank.ToImage();
        }
    }

    protected override string GetCommandDisplayName(string actionParameter, PluginImageSize imageSize) =>
        TileFaces.LabelText(this.tile.Label);
}
