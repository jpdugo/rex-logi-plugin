namespace RexKeypad;

// Finished agents the user opened from the keypad. Rex keeps reporting `done`
// until the agent's program says something else: it has no notion of "seen".
// So the plugin remembers, by block id, each finished agent a key press opened,
// and shows it as idle until it stops reporting `done` or goes away. Memory
// only: a restart of the Plugin Service forgets every mark.
//
// The poll applies the marks and the press queue adds them, on different
// threads, so one lock guards the set.
public sealed class SeenAgents
{
    private readonly HashSet<string> marked = [];

    // Only a finished agent can be seen: a blocked one still needs the user,
    // and one that is working or idle has nothing to read.
    public void Mark(Agent agent)
    {
        if (agent.Status != AgentStatus.Done) return;
        lock (marked) marked.Add(agent.BlockId);
    }

    // Takes the agents as Rex reports them. A mark ends when its agent reports
    // anything but `done` or is missing, so its next `done` shows as finished
    // again. Every marked agent that is still `done` comes out idle.
    public IReadOnlyList<Agent> Apply(IReadOnlyList<Agent> agents)
    {
        lock (marked)
        {
            marked.IntersectWith(agents.Where(a => a.Status == AgentStatus.Done).Select(a => a.BlockId));
            return agents.Select(a => marked.Contains(a.BlockId) ? a with { Status = AgentStatus.Idle } : a).ToList();
        }
    }
}
