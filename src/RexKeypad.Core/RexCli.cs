using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

namespace RexKeypad;

// Rex refused to switch sessions because its Remote Control setting is off.
// The press that hit it has still focused its target inside the session.
public sealed class RemoteControlOffException(string message) : InvalidOperationException(message);

// Reads and drives Rex through its `rex` command, one process per call, never
// a shell. The read reports "Rex is not there" as null: a missing command, no
// server, a timeout and a reply that does not parse all look the same to the
// keys, which then show offline. Commands throw instead, so the press that
// issued one can log it.
public sealed class RexCli(IProcessRunner runner, Func<string, bool>? fileExists = null, string? home = null)
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    // `rex` exits with 4 when no server is running and it may not start one.
    private const int NoServerExitCode = 4;
    private const string RemoteControlOffText = "not accepting actions";

    // The Plugin Service does not have the user's shell PATH, so the command
    // is found by path. Rex keeps the current server build under this name.
    private const string CommandUnderHome =
        "Library/Application Support/com.superlogical.rex/RexServer/Versions/Current/Rex Server.app/Contents/MacOS/rex";

    // Without `--autostart=false` a poll would start the server again right
    // after the user quit it.
    private static readonly string[] BaseArguments = ["--autostart=false", "--timeout", $"{Timeout.TotalSeconds:0}s"];

    private readonly Func<string, bool> fileExists = fileExists ?? File.Exists;
    private readonly string home = home ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private readonly object commandLock = new();
    private string? commandPath;
    private bool commandMissLogged;
    // The last problem logged, so a Rex that stays broken is logged once and
    // not on every poll. A good read clears it.
    private string? lastProblem;
    private readonly ConcurrentDictionary<string, bool> warnedStates = new();

    public async Task<RexState?> ReadAsync()
    {
        var path = ResolveCommand();
        if (path is null) return null;
        ProcessResult result;
        try
        {
            result = await runner.RunAsync(path, [.. BaseArguments, "do", "-e", SnapshotScript.Lua, "--json"], Timeout);
        }
        catch (TimeoutException)
        {
            return Problem($"timed out after {Timeout.TotalSeconds:0} s");
        }
        catch (Exception e)
        {
            return Problem($"could not run: {e.Message}");
        }
        // The board logs the online/offline change; a stopped server is not a fault.
        if (result.ExitCode == NoServerExitCode) return null;
        if (result.ExitCode != 0) return Problem($"exited with {result.ExitCode}: {result.Detail}");
        try
        {
            using var document = JsonDocument.Parse(result.Output);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("sessions", out _))
            {
                return Problem("the reply has no sessions");
            }
            var state = new RexState(Items(root, "sessions").Select(ToSession).ToList(), AppClientIn(root));
            lastProblem = null;
            return state;
        }
        catch (JsonException e)
        {
            return Problem($"the reply is not valid JSON: {e.Message}");
        }
    }

    // Makes the block current inside its session, and its window the active one.
    public Task FocusBlockAsync(string sessionId, string blockId) =>
        CallAsync("session.focus_block", new Dictionary<string, string> { ["session_id"] = sessionId, ["block_id"] = blockId });

    public Task FocusWindowAsync(string sessionId, string windowId) =>
        CallAsync("session.focus_window", new Dictionary<string, string> { ["session_id"] = sessionId, ["window_id"] = windowId });

    // Asks the Rex app to show the session on that window. Rex refuses it
    // while Remote Control is off.
    public async Task SelectSessionAsync(string clientId, string sessionId, string windowId)
    {
        var result = await RunAsync(["-C", clientId, "do", "session.select", $"session_id={sessionId}", $"window_id={windowId}"]);
        if (result.ExitCode == 0) return;
        var message = $"rex do session.select exited with {result.ExitCode}: {result.Detail}";
        if (result.Detail.Contains(RemoteControlOffText, StringComparison.OrdinalIgnoreCase))
        {
            throw new RemoteControlOffException(message);
        }
        throw new InvalidOperationException(message);
    }

    private async Task CallAsync(string method, Dictionary<string, string> arguments)
    {
        var result = await RunAsync(["api", "call", method, JsonSerializer.Serialize(arguments)]);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"rex api call {method} exited with {result.ExitCode}: {result.Detail}");
        }
    }

    private Task<ProcessResult> RunAsync(IReadOnlyList<string> arguments)
    {
        var path = ResolveCommand() ?? throw new InvalidOperationException("the rex command was not found");
        return runner.RunAsync(path, [.. BaseArguments, .. arguments], Timeout);
    }

    // The poll loop and key presses both get here, so a lock guards it. Only
    // a found path is kept: Rex may be installed after the plugin loads, so a
    // miss is checked again on the next call and logged once.
    private string? ResolveCommand()
    {
        lock (commandLock)
        {
            if (commandPath is not null) return commandPath;
            var candidate = Path.Combine(home, CommandUnderHome);
            if (fileExists(candidate))
            {
                commandPath = candidate;
            }
            else if (!commandMissLogged)
            {
                commandMissLogged = true;
                Log.Warning($"rex not found at {candidate}; the keys stay offline until it is there");
            }
            return commandPath;
        }
    }

    // Only the poll loop reads, one read at a time, so nothing guards lastProblem.
    private RexState? Problem(string message)
    {
        var line = $"rex: {message}";
        if (line != lastProblem) Log.Warning(line);
        lastProblem = line;
        return null;
    }

    // An empty Lua table prints as `{}`, so anything that is not an array is
    // an empty list.
    private static IEnumerable<JsonElement> Items(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray() : [];

    private static string? Text(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private RexSession ToSession(JsonElement session) => new(
        Text(session, "session_id") ?? "",
        Text(session, "label") ?? "",
        Items(session, "windows").Select(ToWindow).ToList());

    private RexWindow ToWindow(JsonElement window) => new(
        Text(window, "window_id") ?? "",
        Text(window, "label") ?? "",
        Items(window, "blocks").Select(ToPane).ToList());

    private RexPane ToPane(JsonElement block) => new(
        Text(block, "block_id") ?? "",
        Text(block, "label") ?? "",
        Text(block, "title") ?? "",
        Items(block, "records")
            .Select(r => new RexStatusRecord(Text(r, "id"), StateOf(Text(r, "state")), TimeOf(Text(r, "updated_at"))))
            .ToList());

    // A time Rex did not give, or one that does not parse, is no time: the
    // record still counts.
    private static DateTimeOffset? TimeOf(string? text) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time) ? time : null;

    // An agent in error needs the person as much as a blocked one. Any state
    // this plugin does not know shows as idle, and each name is reported once.
    private string StateOf(string? state)
    {
        switch (state)
        {
            case AgentStatus.Idle or AgentStatus.Working or AgentStatus.Blocked or AgentStatus.Done:
                return state;
            case "error":
                return AgentStatus.Blocked;
            default:
                if (warnedStates.TryAdd(state ?? "", true))
                {
                    Log.Warning($"Rex reported agent state '{state}', which this plugin does not know; showing it as idle");
                }
                return AgentStatus.Idle;
        }
    }

    // A paired device and a Rex app on another Mac are app clients too;
    // presses go to the Rex app on this Mac, the one connected through the
    // local socket, which Rex reports as a `peer`. A client with no
    // connection state counts as connected.
    private static string? AppClientIn(JsonElement root) => Items(root, "app_clients")
        .Where(c => Text(c, "platform") == "macos" && Text(c, "principal_kind") == "peer"
            && Text(c, "connection_state") != "lost")
        .Select(c => Text(c, "client_id"))
        .FirstOrDefault(id => !string.IsNullOrEmpty(id));
}
