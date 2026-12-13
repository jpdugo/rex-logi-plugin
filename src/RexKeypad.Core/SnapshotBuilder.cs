using System.Text.RegularExpressions;

namespace RexKeypad;

// Turns one read of the Rex state into the lists the tiles show. It keeps the
// recency tracker so Recent carries across reads, and the finished agents the
// user has seen, which it shows as idle.
public sealed partial class SnapshotBuilder
{
    // Rex names a window it was not given a name `Window` plus eight hex digits.
    [GeneratedRegex("^Window [0-9a-f]{8}$")]
    private static partial Regex GeneratedWindowLabel();

    private readonly RecencyTracker recency = new();

    private readonly SeenAgents seen = new();

    // Called after a key press that Rex accepted opened the agent.
    public void MarkSeen(Agent agent) => seen.Mark(agent);

    public Snapshot Build(RexState state)
    {
        // A seen agent turns idle before ordering, so it sorts among idle
        // agents in Rex order, and Recent sees no status change: it treats
        // done and idle alike.
        var agents = AgentSet.Order(seen.Apply(AgentSet.Collect(state)));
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

    private static Space ToSpace(RexSession session, RexWindow window, IReadOnlyList<Agent> agents)
    {
        // In agent order: blocked before done, and Rex order within each. A
        // seen agent is idle by now, so it never needs the user.
        var inWindow = agents.Where(a => a.SessionId == session.SessionId && a.WindowId == window.WindowId).ToList();
        return new()
        {
            SessionId = session.SessionId,
            WindowId = window.WindowId,
            Name = GeneratedWindowLabel().IsMatch(window.Label) ? session.Label : window.Label,
            Status = AgentSet.MostUrgent(inWindow.Select(a => a.Status)),
            Attention = inWindow.FirstOrDefault(a => a.Status is AgentStatus.Blocked or AgentStatus.Done),
        };
    }
}
