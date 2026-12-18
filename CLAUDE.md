# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

A Logi Plugin Service plugin (C#, .NET 10, `LogiPluginApi` 6.4.2.3567) that shows live status of
the coding agents and windows of every local Rex session on the MX Keypad / Loupedeck, and brings
Rex forward on one of them on a key press. macOS only. Tested against Rex 1.0.1 (API revision 31),
which promises no stable interface. It is a separate plugin from the Herdr plugins and loads next
to them. README.md is the user guide.

## Commands

Prefix every `dotnet` command with `CI=true` unless you mean to load the plugin into your live
Logi Plugin Service. A Debug build of `src/RexKeypadPlugin` on a Mac without it writes a link into
`~/Library/Application Support/Logi/LogiPluginService/Plugins/` and asks the service to reload.

```sh
CI=true dotnet test RexKeypad.slnx                                     # all unit tests (xUnit)
CI=true dotnet test RexKeypad.slnx --filter "FullyQualifiedName~AgentSetTests"   # one test class
CI=true dotnet build RexKeypad.slnx -c Release                        # package layout in build/Release
logiplugintool pack build/Release RexKeypad.lplug4 && logiplugintool verify RexKeypad.lplug4
dotnet build src/RexKeypadPlugin                                       # Debug, live: links build/Debug into the Plugin Service and reloads it
dotnet clean src/RexKeypadPlugin                                       # removes the dev link
CI=true dotnet run --project tools/Images -- icon                     # regenerate package/metadata/Icon256x256.png
```

- `logiplugintool` is a .NET global tool (`dotnet tool install --global LogiPluginTool`); it lives
  in `~/.dotnet/tools`, which may not be on `PATH`. CI installs it through
  `.github/scripts/install-logiplugintool.sh`, which checks a pinned SHA-512 first.
- `global.json` pins the SDK (10.0.403, rolling forward to newer feature bands locally).
- `TreatWarningsAsErrors` is on for every project (`Directory.Build.props`): analyzer warnings fail the build.
- CI (`.github/workflows/ci.yml`) runs on Ubuntu: test, Release build, pack, verify. The Debug
  link/reload targets are skipped off macOS and when `CI=true`.
- Dev link and an installed `.lplug4` cannot coexist ("plugin 'RexKeypad' is already loaded"). If a
  reload does not take, `killall LogiPluginService`.
- Plugin log: `~/Library/Application Support/Logi/LogiPluginService/Logs/plugin_logs/RexKeypad.log`.
- `docs/solutions/`: documented solutions to past problems (build errors, CI), by category with YAML
  frontmatter (`module`, `tags`, `problem_type`); relevant when debugging in documented areas.
- Use the `mx-keypad-claude-code-codex` skill for SDK and device knowledge.

## Architecture

Two projects, split by whether code needs the Logi SDK:

- `src/RexKeypad.Core/`: everything SDK-free: the reader, the agent list rule, the snapshot, the
  seen receipts with their binary property list reader, the tiles, the poll loop and PNG rendering. Tests (`tests/RexKeypad.Core.Tests`) and `tools/Images`
  reference it.
- `src/RexKeypadPlugin/`: thin SDK glue. It does **not** reference RexKeypad.Core; it compiles its
  sources in (`<Compile Include="../RexKeypad.Core/*.cs" />`) so the plugin ships as one
  `RexKeypadPlugin.dll`. Anything that touches `Loupedeck.*` types stays in this project and is not
  unit-tested; it is checked on the device.

Rex is read and driven through its `rex` command only (`RexCli`), one process per call through
`IProcessRunner`, never a shell:

- **One read per poll.** `rex do -e <script> --json` runs the Lua script in `SnapshotScript`, which
  lists the sessions, attaches to each, and returns every window and pane with its terminal title
  and status records, plus the connected app clients. About 25 ms for four sessions.
- **Every call passes `--autostart=false` and `--timeout`.** Autostart defaults to true, so
  without the flag a poll would restart the server right after the user quit it. With it, a
  stopped server answers at once with exit code 4, which the reader takes as offline.
- **The command is found by path**, not through `PATH`, which the Plugin Service does not have:
  `~/Library/Application Support/com.superlogical.rex/RexServer/Versions/Current/Rex Server.app/Contents/MacOS/rex`.
  No `REX_*` variable is needed; the default socket is used.
- **A press is two calls.** `rex api call session.focus_block` (or `session.focus_window` for a
  Space key whose window has no agent waiting) makes the target current inside its session.
  `rex -C <app client> do session.select` then makes the Rex app show that session. Rex refuses
  the second one, with "not accepting actions", while its Remote Control setting is off. This
  route needs no macOS Automation permission, which AppleScript would.

Rex facts that shaped the reader: `rex.call` in a script returns nil for a refused call instead of
raising; an empty Lua table prints as `{}`, not `[]`; `program_status` and `title` are block
methods that need `session_id` and `block_id` in their arguments; the Rex app on this Mac is the app client whose
`principal.kind` is `peer` (the local socket), which is the only one presses go to; a status record's `updated_at`
changes with its message, so it cannot stand for the time of a status change. The Rex app (not the
server) records what the user has seen in `~/Library/Preferences/com.superlogical.rex.plist`, a
binary property list, under `Workspace.programActivitySeen` → `receipts`: one entry per seen
status with `block`, `record` (empty for the root record) and `date`, which is that status's
`updated_at` cut to milliseconds. It writes one within a second of the pane being on screen while
Rex is the front app, and none while Rex is behind another app.

Runtime flow:

1. `RexKeypadPlugin.Load()` is the composition root: `RexBackend.CreateDefault()` (the real runner
   and default paths), `Tile.CreateAll(backend)` for the 3 tile kinds × 9 slots (`SpaceTile`,
   `AgentTile`, `RecentAgentTile`), one `TileCommand` per tile registered via `AddDynamicAction`,
   then `TileBoard.RunAsync` on a background task. `Unload()` cancels the loop and disposes its
   cancellation source; the backend holds nothing to dispose.
2. `TileBoard` asks the backend for a `Snapshot` every second (never overlapping), calls
   `Tile.Update` on each tile, and invokes `TileCommand.Redraw()` (→ `ActionImageChanged()`) only
   when status or label changed. On the first poll it redraws everything, because the service keeps
   stale faces from earlier runs. A null snapshot (server unreachable or unreadable) shows every
   tile as `offline`.
3. `RexBackend.GetSnapshotAsync` reads a `RexState` with `RexCli`, remembers the app client for
   presses, and hands the state to `SnapshotBuilder`. `AgentSet` keeps the panes with a status
   record, gives each the most urgent of its records and orders them blocked, done, working, idle;
   ties keep Rex's order. Before ordering, `SeenAgents` (held by `SnapshotBuilder`) turns each
   finished agent the user has seen into `idle`, and drops the mark of any agent that no longer
   reports `done` or is missing. An agent is seen after an accepted key press, or when
   `RexAppReceipts` finds the Rex app's receipt for its `done` status; the builder asks only about
   `done` agents nobody has marked. `RecencyTracker` ranks the same agents for the
   Recent keys. A space is one window of one session, with the most urgent status among its
   agents and the agent a press goes to: its first blocked agent, else its first unseen `done`.
4. A press goes `TileCommand.RunCommand` → `Tile.Press()`. Offline, every press only calls
   `BringWindowForwardAsync` (which runs `open -b` with the app's bundle id). Online, a press that
   acts brings Rex forward without awaiting it, then runs its two calls through one static
   `SemaphoreSlim` (`Tile.Enqueue`) so rapid taps run one after the other. With no app client in the
   last poll (the Rex app is closed) the backend issues no call: the press has opened Rex. A
   press Rex accepted (app client present, focus and session switch both succeeded) on a `done`
   agent marks it seen. A Space press with an agent waiting focuses that pane like an Agent key.

Invariants to preserve:

- **Tile names are a public contract.** `rex_<kind>_<slot>` (e.g. `rex_space_1`) is how user
  profiles reference keys and how icons in `package/actionicons/` and `package/actionsymbols/` are
  matched. They differ from the Herdr plugins' names so all of them load together. A new tile kind
  needs a matching icon set for slots 1–9 in both folders. The manifest name `RexKeypad` is
  permanent once published.
- **The reader owns the status vocabulary.** It turns `error` into `blocked` and any state it
  does not know into `idle`, logging each new name once, so no other code sees them.
- **A slot is a position.** Space N is the Nth window counting every session, and Agent N is the
  Nth agent of the ordered list. Each tile keeps the session, window and block ids the last poll
  gave it, and a press uses them without reading Rex again. If the target closed since, Rex answers
  `not_found` and the press is logged and ends.
- **Recent ordering changes only on agent status changes, never on focus** (`RecencyTracker`),
  and `done` → `idle` (the user opened it from the keypad) is not a change, so keys don't reorder
  under the press that focused them. The block id identifies an agent.
- **Seen has two sources and one store.** Rex's server keeps `done` until the program reports
  something else. The plugin marks an agent seen after a press Rex accepted, or when the Rex
  app's preferences hold a receipt for its `done` status. Both land in `SeenAgents`, in memory
  only, and never for a `blocked` agent. A press with Remote Control off marks nothing.
- **Receipts are Rex's private storage.** When the file, the key or its shape is missing, nothing
  is marked from receipts, the cause is logged once per streak, and agents opened in Rex itself
  stay filled green on purpose: that is how a Rex change shows. Do not add a fallback that hides it.
- **The preferences file is read within bounds.** One non-blocking open, at most 4 MB from that
  handle, and a link, a pipe or any file that cannot seek is refused, so a swapped or special file
  cannot hang the poll. The parser caps the work of one parse, and a file past it is a format
  problem like any other.
- **The preferences file is read only when it can change a key**: some `done` agent is unseen,
  and the file changed or one of those agents was not looked up in the last read. Only the
  `receipts` list is decoded; `announcements` next to it holds prompt text and is never read.
- **Offline has one cause: the server cannot be read.** A closed Rex app is not offline; the keys
  keep showing status.
- **Polling never starts the Rex server.**
- **Failures degrade, they don't throw.** The reader turns a missing command, a stopped server, a
  timeout and an unreadable reply into a null read, each distinct problem logged once per streak.
  `TileBoard.Apply`, `Tile.Enqueue`, `TileCommand.Redraw` and `TileCommand.GetCommandImage` catch
  and log, so one bad tile or one failed command never stops the poll loop or the other keys. A
  face that cannot be drawn returns a blank image instead of Logitech's warning mark. Nothing is
  retried. Core code logs through the static `RexKeypad.Log` delegates, which the plugin rewires to
  the Plugin Service log.
- **Nothing that can hang holds the press queue.** Every `rex` call has a 3 s limit, and bringing
  Rex forward is never awaited.
- **No macOS permission prompt and no network code.** The plugin runs only the local `rex` command
  and `open`, and reads one file, the Rex app's preferences.
- `RexKeypadApplication` (an empty `ClientApplication`) must exist or the service refuses to load
  the plugin with only "Cannot load plugin".
- Key faces are 80×80 PNGs drawn without image libraries (`RingPng`).
- Tests never start a real process, open an app or touch the Rex socket. They use
  `FakeProcessRunner` with a reply of the snapshot script in `Fixtures/` (captured from a live Rex,
  with ids and names replaced), `NoOpActivator`, and `FakeBackend` for the tiles and board, and
  capture `RexKeypad.Log` with `LogCapture`. They never read the real
  preferences file either: `RexAppReceipts` takes its file access as functions, and
  `Fixtures/rex-preferences.plist` has the file's shape with made-up content.

Left out on purpose: sessions on remote hosts, Windows, a key that creates tabs or panes, following
Rex's event stream instead of polling, and cycling panes with repeated Space presses (wanted next;
the open problem is telling a first press from a second without knowing which session Rex shows).

## Standards

- `CODING_STANDARDS.md` holds the rules code in this repository follows. Read it before writing or
  reviewing code, and update it when a change establishes or retires a rule.

## Versioning and releases

The version lives only in `package/metadata/LoupedeckPackage.yaml`; `Directory.Build.props` reads it.
To release: bump it there, move the Unreleased notes in `CHANGELOG.md` under the dated version, run
the tests, then push a `vX.Y.Z` tag. The release workflow fails if the tag and manifest disagree and
publishes `RexKeypad_X.Y.Z.lplug4`. See RELEASE.md.
