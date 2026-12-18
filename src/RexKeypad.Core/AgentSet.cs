namespace RexKeypad;

// Which panes are agents and how urgent they are. Pure: the Rex state in, the
// agents out.
public static class AgentSet
{
    // Any other status, or none, ranks below all four.
    public static int Rank(string? status) => status switch
    {
        AgentStatus.Blocked => 4,
        AgentStatus.Done => 3,
        AgentStatus.Working => 2,
        AgentStatus.Idle => 1,
        _ => 0,
    };

    public static string? MostUrgent(IEnumerable<string> statuses) =>
        statuses.OrderByDescending(Rank).FirstOrDefault();

    // Most urgent first. OrderByDescending is stable, so ties keep the order
    // they are given in.
    public static IReadOnlyList<Agent> Order(IEnumerable<Agent> agents) =>
        agents.OrderByDescending(a => Rank(a.Status)).ToList();

    // Every pane with a status record, in the order Rex lists them: session,
    // window, pane.
    public static IReadOnlyList<Agent> Collect(RexState state) =>
        state.Sessions
            .SelectMany(s => s.Windows.SelectMany(w => w.Panes.Select(p => (Session: s, Window: w, Pane: p))))
            .Where(x => x.Pane.Records.Count > 0)
            .Select(x => ToAgent(x.Session, x.Window, x.Pane))
            .ToList();

    private static Agent ToAgent(RexSession session, RexWindow window, RexPane pane)
    {
        var status = MostUrgent(pane.Records.Select(r => r.State))!;
        // A pane can hold several finished records; the one reported last is
        // the result the user has or has not looked at.
        var done = status == AgentStatus.Done
            ? pane.Records.Where(r => r.State == AgentStatus.Done).MaxBy(r => r.UpdatedAt ?? DateTimeOffset.MinValue)
            : null;
        return new Agent
        {
            BlockId = pane.BlockId,
            SessionId = session.SessionId,
            WindowId = window.WindowId,
            Status = status,
            Label = LabelOf(session, pane),
            DoneRecordId = done?.Id ?? "",
            DoneAt = done?.UpdatedAt,
        };
    }

    private static string LabelOf(RexSession session, RexPane pane)
    {
        if (!string.IsNullOrWhiteSpace(pane.Title)) return pane.Title;
        return pane.Label == "shell" ? session.Label : pane.Label;
    }
}
