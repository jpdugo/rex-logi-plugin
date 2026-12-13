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

    // Every pane with a status record, most urgent first.
    public static IReadOnlyList<Agent> Build(RexState state) => Order(Collect(state));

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
            .Select(x => new Agent
            {
                BlockId = x.Pane.BlockId,
                SessionId = x.Session.SessionId,
                WindowId = x.Window.WindowId,
                Status = MostUrgent(x.Pane.Records.Select(r => r.State))!,
                Label = LabelOf(x.Session, x.Pane),
            })
            .ToList();

    private static string LabelOf(RexSession session, RexPane pane)
    {
        if (!string.IsNullOrWhiteSpace(pane.Title)) return pane.Title;
        return pane.Label == "shell" ? session.Label : pane.Label;
    }
}
