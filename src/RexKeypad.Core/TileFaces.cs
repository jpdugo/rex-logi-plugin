using System.Collections.Concurrent;
using System.Text;

namespace RexKeypad;

public static class TileFaces
{
    public const int ImageSize = 80;
    private const int MaxLabelChars = 10;

    private static readonly Dictionary<string, (Rgb Rgb, RingStyle Style)> Styles = new()
    {
        [AgentStatus.Blocked] = (new Rgb(230, 40, 40), RingStyle.Filled),
        [AgentStatus.Working] = (new Rgb(240, 180, 0), RingStyle.Filled),
        [AgentStatus.Done] = (new Rgb(0, 200, 80), RingStyle.Filled),
        [AgentStatus.Idle] = (new Rgb(0, 120, 48), RingStyle.Outline),
        [TileStatus.None] = (new Rgb(70, 70, 70), RingStyle.Dotted),
        [TileStatus.Offline] = (new Rgb(140, 50, 50), RingStyle.Dotted),
    };

    public static IReadOnlyCollection<string> KnownStatuses => Styles.Keys;

    // The reader hands over only the four agent statuses, so every status a
    // tile holds has a style.
    public static (Rgb Rgb, RingStyle Style) StyleFor(string status) => Styles[status];

    private static readonly ConcurrentDictionary<string, byte[]> ImageCache = new();

    public static byte[] ImageFor(string status) => ImageCache.GetOrAdd(status, s =>
    {
        var (rgb, style) = StyleFor(s);
        return RingPng.Circle(ImageSize, rgb, style);
    });

    // The Plugin Service falls back to the action's display name when the text is
    // empty or whitespace, so an unused slot answers with a zero-width space.
    public const string Blank = "​";

    // Truncates by character (code point), not UTF-16 unit, so emoji survive.
    public static string LabelText(string text)
    {
        if (string.IsNullOrEmpty(text)) return Blank;
        var runes = text.EnumerateRunes().ToList();
        if (runes.Count <= MaxLabelChars) return text;
        var builder = new StringBuilder();
        foreach (var rune in runes.Take(MaxLabelChars - 1)) builder.Append(rune.ToString());
        return builder.Append('…').ToString();
    }
}
