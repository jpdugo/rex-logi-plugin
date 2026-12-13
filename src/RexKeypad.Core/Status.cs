namespace RexKeypad;

// Statuses are kept as strings: one the plugin does not know must reach the
// keys, which show it as unknown, rather than fail to draw.
public static class AgentStatus
{
    public const string Idle = "idle";
    public const string Working = "working";
    public const string Blocked = "blocked";
    public const string Done = "done";
    public const string Unknown = "unknown";
}

// What a key shows besides an agent's status. `None`: nothing occupies the
// slot. `Offline`: the Rex server cannot be reached.
public static class TileStatus
{
    public const string None = "none";
    public const string Offline = "offline";
}
