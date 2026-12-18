namespace RexKeypad;

// What one read of the Rex server returns: every session with its windows and
// panes, in the order Rex lists them. Plain data; nothing here calls Rex.
//
// AppClientId is the connected Rex app on this Mac, which a press asks to show
// a session. Null while the app is closed.
public sealed record RexState(IReadOnlyList<RexSession> Sessions, string? AppClientId);

public sealed record RexSession(string SessionId, string Label, IReadOnlyList<RexWindow> Windows);

public sealed record RexWindow(string WindowId, string Label, IReadOnlyList<RexPane> Panes);

// Title is the terminal's title, empty when the pane has none. Records holds
// what the pane's programs reported; a pane with none is not an agent.
public sealed record RexPane(string BlockId, string Label, string Title, IReadOnlyList<RexStatusRecord> Records);

// One status a program reported. Id is null for the pane's root record and
// names a nested one otherwise, as in `leaf/reader`. State is always one of
// idle, working, blocked or done: the reader maps anything else before it
// gets here. UpdatedAt is when the program last reported, null when Rex gave
// no time; it moves with the record's message too, so it is not the time the
// state changed.
public sealed record RexStatusRecord(string? Id, string State, DateTimeOffset? UpdatedAt = null);
