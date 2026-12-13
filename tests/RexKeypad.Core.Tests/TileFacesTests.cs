namespace RexKeypad.Tests;

public class TileFacesTests
{
    [Fact]
    public void EveryKnownStatusHasItsOwnFace()
    {
        var images = TileFaces.KnownStatuses.Select(TileFaces.ImageFor).ToList();
        Assert.Equal(7, images.Select(Convert.ToBase64String).Distinct().Count());
        Assert.All(images, image => Assert.NotEmpty(image));
    }

    [Fact]
    public void AStatusThePluginDoesNotKnowRendersAsUnknownAndIsReportedOnce()
    {
        using var log = new LogCapture();
        Assert.Equal(TileFaces.ImageFor("unknown"), TileFaces.ImageFor("paused"));
        Assert.Equal(TileFaces.ImageFor("unknown"), TileFaces.ImageFor("paused"));
        TileFaces.StyleFor("paused");
        var warning = Assert.Single(log.Warnings);
        Assert.Contains("'paused'", warning);
    }

    [Fact]
    public void LabelsAreTruncatedByCharacterAndNeverEmpty()
    {
        Assert.Equal(TileFaces.Blank, TileFaces.LabelText(""));
        Assert.Equal("exactly 10", TileFaces.LabelText("exactly 10"));
        Assert.Equal("a longer …", TileFaces.LabelText("a longer title"));
        Assert.Equal("🐑🐑🐑🐑🐑🐑🐑🐑🐑…", TileFaces.LabelText("🐑🐑🐑🐑🐑🐑🐑🐑🐑🐑🐑"));
    }
}
