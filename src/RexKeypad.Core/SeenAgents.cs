namespace RexKeypad;

// Finished agents the user has seen. Rex keeps reporting `done` until the
// agent's program says something else: its server has no notion of "seen". So
// the plugin remembers, by block id, each finished agent that a key press
// opened or that the Rex app holds a receipt for, and shows it as idle until
// it stops reporting `done` or goes away. Memory only: a restart of the Plugin
// Service forgets every mark, and the next poll finds the receipts again.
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

    // The finished agents nobody has marked, as Rex reports them.
    public IReadOnlyList<Agent> Unseen(IReadOnlyList<Agent> agents)
    {
        lock (marked) return agents.Where(a => a.Status == AgentStatus.Done && !marked.Contains(a.BlockId)).ToList();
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
