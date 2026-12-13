namespace RexKeypad;

// The four statuses a key shows for an agent. The reader maps anything else
// Rex reports onto one of them.
public static class AgentStatus
{
    public const string Idle = "idle";
    public const string Working = "working";
    public const string Blocked = "blocked";
    public const string Done = "done";
}

// What a key shows besides an agent's status. `None`: nothing occupies the
// slot. `Offline`: the Rex server cannot be reached.
public static class TileStatus
{
    public const string None = "none";
    public const string Offline = "offline";
}
