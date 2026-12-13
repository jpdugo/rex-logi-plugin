namespace RexKeypad;

// Rex reports no time of a status change, so recency is tracked here: an item
// moves to the front when its status changes. Merely focusing it is not
// activity — keys would reorder under the press that focused them. A finished
// agent opened from the keypad is shown `idle` instead of `done` (SeenAgents),
// so those two count as one status.
public sealed class RecencyTracker
{
    private sealed class Entry(string status, int seq)
    {
        public string Status = status;
        public int Seq = seq;
    }

    private readonly Dictionary<string, Entry> seen = [];
    private int activitySeq;
    private int firstSeenSeq;
    // Items present in the first call keep their given order (they get
    // descending sequence numbers); items appearing later count as activity.
    private bool bootstrapped;

    private static string Normalize(string status) => status == AgentStatus.Done ? AgentStatus.Idle : status;

    public IReadOnlyList<T> Rank<T>(IReadOnlyList<T> items, Func<T, string> keyOf, Func<T, string> statusOf)
    {
        lock (seen)
        {
            foreach (var item in items)
            {
                var key = keyOf(item);
                var status = Normalize(statusOf(item));
                if (!seen.TryGetValue(key, out var entry))
                {
                    seen[key] = new Entry(status, bootstrapped ? ++activitySeq : --firstSeenSeq);
                }
                else if (entry.Status != status)
                {
                    entry.Status = status;
                    entry.Seq = ++activitySeq;
                }
            }
            var live = items.Select(keyOf).ToHashSet();
            foreach (var key in seen.Keys.Where(k => !live.Contains(k)).ToList()) seen.Remove(key);
            bootstrapped = true;
            // OrderByDescending is stable, so equal sequence numbers keep their order.
            return items.OrderByDescending(i => seen.TryGetValue(keyOf(i), out var e) ? e.Seq : 0).ToList();
        }
    }
}
