namespace RexKeypad;

// One window of one Rex session. Rex has no window numbers, so a space's key
// slot is its position in Snapshot.Spaces. The ids are what a press sends back
// to Rex.
public sealed record Space
{
    public string SessionId { get; init; } = "";
    public string WindowId { get; init; } = "";
    public string Name { get; init; } = "";
    // The most urgent status among the window's agents; null when it has none.
    public string? Status { get; init; }
    // The agent a press goes to: the window's first blocked agent in Rex
    // order, or else its first finished agent the user has not seen. Null
    // when none needs the user; a press then shows the window.
    public Agent? Attention { get; init; }
}

// A pane whose program reports a status to Rex.
public sealed record Agent
{
    // Stable for the pane's life, so it is what the recency tracker keys on.
    public string BlockId { get; init; } = "";
    public string SessionId { get; init; } = "";
    public string WindowId { get; init; } = "";
    public string Status { get; init; } = AgentStatus.Idle;
    public string Label { get; init; } = "";
    // For a finished agent, the status record that says so and when it said
    // it: what a receipt of the Rex app names. The id is empty for the pane's
    // root record. DoneAt is null for any other status, and when Rex gave no
    // time.
    public string DoneRecordId { get; init; } = "";
    public DateTimeOffset? DoneAt { get; init; }
}

// What the keys show on one poll. Agents holds the agents of every session,
// most urgent first; Recent holds the same agents, most recently active first.
public sealed record Snapshot
{
    public IReadOnlyList<Space> Spaces { get; init; } = [];
    public IReadOnlyList<Agent> Agents { get; init; } = [];
    public IReadOnlyList<Agent> Recent { get; init; } = [];

    public static readonly Snapshot Empty = new();
}
