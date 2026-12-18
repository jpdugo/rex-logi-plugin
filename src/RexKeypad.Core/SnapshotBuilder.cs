using System.Text.RegularExpressions;

namespace RexKeypad;

// Turns one read of the Rex state into the lists the tiles show. It keeps the
// recency tracker so Recent carries across reads, and the finished agents the
// user has seen, from a key press or in the Rex app, which it shows as idle.
public sealed partial class SnapshotBuilder(ISeenReceipts? receipts = null)
{
    // Rex names a window it was not given a name `Window` plus eight hex digits.
    [GeneratedRegex("^Window [0-9a-f]{8}$")]
    private static partial Regex GeneratedWindowLabel();

    private readonly RecencyTracker recency = new();

    private readonly SeenAgents seen = new();

    // Without one, only key presses mark agents seen.
    private readonly ISeenReceipts receipts = receipts ?? new NoReceipts();
    private string? receiptsFailure;

    // Called after a key press that Rex accepted opened the agent.
    public void MarkSeen(Agent agent) => seen.Mark(agent);

    public Snapshot Build(RexState state)
    {
        // A seen agent turns idle before ordering, so it sorts among idle
        // agents in Rex order, and Recent sees no status change: it treats
        // done and idle alike.
        var reported = AgentSet.Collect(state);
        MarkSeenInRex(reported);
        var agents = AgentSet.Order(seen.Apply(reported));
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

    // A finished agent the user looked at in the Rex app is seen like one a
    // key press opened. Only agents not yet marked are asked about, so a poll
    // with nothing new to learn costs nothing.
    private void MarkSeenInRex(IReadOnlyList<Agent> reported)
    {
        var unseen = seen.Unseen(reported);
        if (unseen.Count == 0) return;
        try
        {
            var inRex = receipts.SeenAmong(unseen);
            foreach (var agent in unseen.Where(a => inRex.Contains(a.BlockId))) seen.Mark(agent);
            receiptsFailure = null;
        }
        catch (Exception e)
        {
            // The keys still show what Rex reports; only key presses mark.
            if (e.Message != receiptsFailure) Log.Error($"Could not ask which finished agents were seen in Rex: {e.Message}");
            receiptsFailure = e.Message;
        }
    }

    private sealed class NoReceipts : ISeenReceipts
    {
        public IReadOnlyCollection<string> SeenAmong(IReadOnlyList<Agent> finished) => [];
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
