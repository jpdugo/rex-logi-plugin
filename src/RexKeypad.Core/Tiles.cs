namespace RexKeypad;

public abstract class Tile
{
    public const int SlotCount = 9;

    // Presses are applied one at a time so rapid taps each see the focus state
    // left by the previous one instead of racing each other.
    private static readonly SemaphoreSlim PressGate = new(1, 1);

    protected Tile(IRexBackend backend, string kind, int slot, string description, string groupName)
    {
        Backend = backend;
        Slot = slot;
        Name = $"rex_{kind.ToLowerInvariant()}_{slot}";
        Placeholder = $"{kind} {slot}";
        DisplayName = Placeholder;
        Label = Placeholder;
        Description = description;
        GroupName = groupName;
    }

    protected IRexBackend Backend { get; }
    public int Slot { get; }
    public string Name { get; }
    public string DisplayName { get; protected init; }
    public string Description { get; }
    public string GroupName { get; }
    public string Status { get; set; } = TileStatus.None;
    public string Label { get; set; }
    // Shown while nothing occupies the slot. Options+ reserves the label row
    // either way, so a blank label leaves the ring looking too high on the key.
    public string Placeholder { get; }

    public abstract void Update(Snapshot snapshot);

    // While the keys show offline every press, empty slots included, only
    // brings Rex forward: that opens it when it is closed. Online, null when
    // nothing occupies the slot, so the press does nothing.
    public Task? Press()
    {
        if (Status != TileStatus.Offline) return Act();
        BringWindowForward();
        return Task.CompletedTask;
    }

    protected abstract Task? Act();

    // Not awaited, so a call that hangs never holds up the command after it or
    // the press queue. Run on the pool so even a call that blocks or throws
    // before returning its task cannot.
    protected void BringWindowForward()
    {
        Task.Run(Backend.BringWindowForwardAsync).ContinueWith(
            t => Log.Warning($"{Name}: bringing Rex forward failed: {t.Exception?.GetBaseException().Message}"),
            TaskContinuationOptions.OnlyOnFaulted);
    }

    public byte[] Image => TileFaces.ImageFor(Status);

    // A slot is a position: Space N is the Nth window, Agent N the Nth agent.
    protected T? AtSlot<T>(IReadOnlyList<T> items) where T : class => Slot <= items.Count ? items[Slot - 1] : null;

    protected string LabelOrPlaceholder(string? text) => string.IsNullOrEmpty(text) ? Placeholder : text;

    // A failed command is logged and ends its press. It is not retried, and the
    // next press runs as usual.
    protected async Task Enqueue(Func<Task> task)
    {
        await PressGate.WaitAsync();
        try
        {
            await task();
        }
        catch (Exception e)
        {
            Log.Error($"{Name}: press failed: {e.Message}");
        }
        finally
        {
            PressGate.Release();
        }
    }

    // The 27 keys, in the order Options+ lists them.
    public static IReadOnlyList<Tile> CreateAll(IRexBackend backend)
    {
        var slots = Enumerable.Range(1, SlotCount).ToList();
        return
        [
            .. slots.Select(n => new SpaceTile(backend, n)),
            .. slots.Select(n => new AgentTile(backend, n)),
            .. slots.Select(n => new RecentAgentTile(backend, n)),
        ];
    }

    public static string Ordinal(int n)
    {
        string[] suffixes = ["th", "st", "nd", "rd"];
        var v = n % 100;
        var tens = (v - 20) % 10;
        return n + (tens is > 0 and < 4 ? suffixes[tens] : v < 4 ? suffixes[v] : suffixes[0]);
    }
}

public sealed class SpaceTile(IRexBackend backend, int slot) : Tile(
    backend,
    "Space",
    slot,
    $"Status of the {Ordinal(slot)} Rex window; press to show it",
    "Spaces")
{
    private Space? space;

    public override void Update(Snapshot snapshot)
    {
        space = AtSlot(snapshot.Spaces);
        Status = space?.Status ?? TileStatus.None;
        Label = LabelOrPlaceholder(space?.Name);
    }

    // The press acts on the window the last poll put in this slot, without
    // reading Rex again.
    protected override Task? Act()
    {
        if (space is not { } target) return null;
        BringWindowForward();
        return Enqueue(() => Backend.ShowSpaceAsync(target));
    }
}

public class AgentTile : Tile
{
    private Agent? agent;

    public AgentTile(IRexBackend backend, int slot)
        : this(backend, slot, "Agent", $"Status of the {Ordinal(slot)} most urgent Rex agent; press to focus it", "Agents")
    {
    }

    protected AgentTile(IRexBackend backend, int slot, string kind, string description, string groupName)
        : base(backend, kind, slot, description, groupName)
    {
    }

    public override void Update(Snapshot snapshot) => Apply(snapshot.Agents);

    protected void Apply(IReadOnlyList<Agent> agents)
    {
        agent = AtSlot(agents);
        Status = agent?.Status ?? TileStatus.None;
        Label = LabelOrPlaceholder(agent?.Label);
    }

    protected override Task? Act()
    {
        if (agent is not { } target) return null;
        BringWindowForward();
        return Enqueue(() => Backend.FocusAgentAsync(target));
    }
}

// The most recently active agents, so a handful of keys can cover more agents
// than there are tiles.
public sealed class RecentAgentTile : AgentTile
{
    public RecentAgentTile(IRexBackend backend, int slot)
        : base(backend, slot, "Recent", $"Status of the {Ordinal(slot)} most recently active Rex agent; press to focus it", "Recent Agents")
    {
        DisplayName = $"Recent Agent {slot}";
    }

    public override void Update(Snapshot snapshot) => Apply(snapshot.Recent);
}
