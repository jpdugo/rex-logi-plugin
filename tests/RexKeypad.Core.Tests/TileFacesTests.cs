namespace RexKeypad.Tests;

public class TileFacesTests
{
    [Fact]
    public void EveryKnownStatusHasItsOwnFace()
    {
        var images = TileFaces.KnownStatuses.Select(TileFaces.ImageFor).ToList();
        Assert.Equal(6, images.Select(Convert.ToBase64String).Distinct().Count());
        Assert.All(images, image => Assert.NotEmpty(image));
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
