using System.Text.RegularExpressions;

namespace RexKeypad;

// Turns one read of the Rex state into the lists the tiles show. It keeps the
// recency tracker so Recent carries across reads.
public sealed partial class SnapshotBuilder
{
    // Rex names a window it was not given a name `Window` plus eight hex digits.
    [GeneratedRegex("^Window [0-9a-f]{8}$")]
    private static partial Regex GeneratedWindowLabel();

    private readonly RecencyTracker recency = new();

    public Snapshot Build(RexState state)
    {
        var agents = AgentSet.Build(state);
        var spaces = state.Sessions
            .SelectMany(s => s.Windows.Select(w => ToSpace(s, w, agents)))
            .ToList();
        return new Snapshot
        {
            Spaces = spaces,
            Agents = agents,
            Recent = recency.Rank(agents, a => a.BlockId, a => a.Status),
        };
    }

    private static Space ToSpace(RexSession session, RexWindow window, IReadOnlyList<Agent> agents) => new()
    {
        SessionId = session.SessionId,
        WindowId = window.WindowId,
        Name = GeneratedWindowLabel().IsMatch(window.Label) ? session.Label : window.Label,
        Status = AgentSet.MostUrgent(
            agents.Where(a => a.SessionId == session.SessionId && a.WindowId == window.WindowId).Select(a => a.Status)),
    };
}
