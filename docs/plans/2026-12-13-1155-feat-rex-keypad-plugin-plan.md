---
title: Rex Keypad Plugin - Plan
type: feat
date: 2026-12-13
artifact_contract: ce-unified-plan/v1
product_contract_source: ce-plan-bootstrap
execution: code
---

# Rex Keypad Plugin - Plan

## Goal Capsule

- **Objective:** With coding agents running in several Rex sessions and Rex in the background, the MX Keypad shows each agent's status, and one key press lands on that agent's pane in Rex.
- **Means:** A new Logi Plugin Service plugin built from a copy of `HerdrApp.Core`, with the Herdr readers replaced by one Rex reader that polls the `rex` command (KTD1, KTD4, KTD9).
- **Authority:** The Product Contract in this plan wins over `HANDOFF.md` where they differ. `HANDOFF.md` decision 2 (a Space key is a window of the active session) is superseded by R5.
- **Execution profile:** One pull request, built unit by unit as atomic commits on a feature branch. The repository has no commits and no remote yet.
- **Stop conditions:**
  - Stop and ask if the `rex` command cannot be found at a path that survives a Rex update.
- **Who finishes:** The implementer delivers the code, tests, package and docs. The user runs the on-device checks in the Verification Contract, because they need the keypad and the live Logi Plugin Service.

---

## Product Contract

### Summary

A macOS-only plugin for the MX Keypad and Loupedeck devices. Its keys show the status of the agents and windows of every session on the local Rex server, and a press brings Rex forward on the matching pane or window. It loads next to the two Herdr plugins.

### Problem Frame

The user runs coding agents in several Rex sessions and works in other applications while they run. To learn that an agent finished or is waiting for an answer, the user has to bring Rex forward and look through its sessions. The Herdr App plugin already solves this for Herdr. Rex has no counterpart.

The user reads the keypad from outside the Rex window, so which session Rex happens to show carries no meaning for the keys.

### Key Decisions

- **A separate repository, built from a copy of `HerdrApp.Core`.** Decided before planning and recorded in `HANDOFF.md`. Research found nothing against it: the tiles, the poll loop and the rendering depend only on the backend interface. Governs R11.
- **Agent and Recent keys list agents from every session** (session-settled: user-directed — chosen over listing only the session Rex shows: the keypad is used from outside the Rex window, so sessions are not a useful boundary). Governs R1, R4.
- **A Space key is a window of any session** (session-settled: user-approved — chosen over windows of the session Rex shows: that needs the macOS Automation permission and depends on what Rex displays). Governs R5, R8, R12.
- **No key that creates tabs or panes** (session-settled: user-directed — chosen over one New Tab key or nine New Pane keys: the flow that matters is agent status and focus). Governs R11.

### Requirements

**Status keys**

- R1. Agent keys 1–9 show the agents of every session on the local Rex server as one list, most urgent first.
- R2. An agent is a pane whose program reports a status to Rex, whichever program it is.
- R3. A key shows one of working, blocked, done or idle. An agent in error shows as blocked, and a state the plugin does not know shows as idle.
- R4. Recent keys 1–9 show the same agents, the one whose status changed last first. Focusing an agent does not reorder them, and done turning into idle is not a change.
- R5. Space keys 1–9 show every window of every session, in session order and then window order. A Space key shows the most urgent status among its window's agents.
- R6. An agent key is labelled with its terminal's title, then with its pane's label when the title is empty, then with its session's name when the pane has only the default label. A Space key is labelled with its window's label, or with its session's name when the window has only the generated label.

**Presses**

- R7. Pressing an Agent or Recent key brings Rex to the front, shows the agent's session and window, and focuses its pane.
- R8. Pressing a Space key brings Rex to the front and shows that window.
- R9. When the Rex server cannot be reached, every key shows offline and any press opens Rex. Polling never starts the Rex server.
- R10. When the server runs but the Rex app is closed, the keys keep showing status and a press opens Rex without navigating.

**Coexistence and footprint**

- R11. The plugin loads next to the Herdr TUI and Herdr App plugins. Its keys are named `rex_space_N`, `rex_agent_N` and `rex_recent_N`, for N from 1 to 9.
- R12. The plugin needs no macOS permission prompt and has no network code. It runs only the local `rex` command and `open`.
- R14. Switching the session Rex shows needs the Remote Control setting turned on in Rex (Settings, General). With it off, a press still opens Rex and focuses the target inside its own session, and the log says once why Rex did not switch sessions.
- R13. A failure in one read, one key or one press is logged and leaves the other keys and later presses working.

### Success Criteria

- With agents in at least two sessions and another application in front, a status change reaches the keypad within two seconds.
- One press on an Agent key for an agent in a session Rex is not showing leaves Rex in front with that pane focused.
- An idle poll costs one short-lived process per second.

### Scope Boundaries

Not built, by decision or by judgement:

- A sessions page, pins, nested sub-agents and a grouped sort. `HANDOFF.md` drops them, and Rex has no pins or nesting.
- Sessions on remote hosts. The plugin reads the local server only.
- Windows support.
- Following Rex's event stream instead of polling. One poll is a single 20 ms process, so events would add a long-lived child process for no visible gain. This changes if on-device CPU use proves noticeable.
- A list of programs that count as agents. Any program that reports status gets a key, and idle ones sort last. This changes if non-agent programs crowd the nine keys in daily use.
- Waiting for the Rex app to connect after a press opens it, so the same press can navigate. The next press navigates.

#### Deferred to Follow-Up Work

- Cycling panes with repeated Space presses, wanted for the next iteration. The open problem is telling a first press from a second: the plugin cannot learn which session Rex shows without the Automation permission. Candidate routes are remembering the last key pressed, or a `rex` command that reports the shown session.
- `CONCEPTS.md` with the project vocabulary, created with `ce-compound` after this plan is implemented.

### Open Questions

None block the plan.

---

## Planning Contract

### Key Technical Decisions

- KTD1. **One read per poll, through a Lua script passed to `rex do -e`.** The script lists the sessions, attaches to each, reads its `session.view`, reads `program_status` and `title` for every terminal block, and lists the app clients. It returns one JSON document. Measured on Rex 1.0.1 without the title read: 20 ms for four sessions, against one process per session and per block for separate `rex api call` runs. The script travels as a command argument, so `IProcessRunner` stays unchanged.
- KTD2. **Every `rex` call passes `--autostart=false` and a time limit.** `--autostart` defaults to true, so a one-second poll would restart the Rex server after the user quits it. With the flag, a missing server answers in 20 ms with exit code 4 and "no Rex server is running", which the reader treats as offline and not as a fault. Governs R9.
- KTD3. **The `rex` command is found by path, never through `PATH`.** The Logi Plugin Service does not have the user's shell `PATH`, and `~/.local/bin/rex` named in `HANDOFF.md` does not exist. The first candidate is `~/Library/Application Support/com.superlogical.rex/RexServer/Versions/Current/Rex Server.app/Contents/MacOS/rex`. Calls work with no `REX_*` variables, because the default socket is used.
- KTD4. **A press navigates in two steps: a server call, then an app action.** `session.focus_block` (or `session.focus_window` for a Space key) makes the target current inside its session. `rex -C <app client> do session.select session_id=… window_id=…` then makes the Rex app show that session. The app client is the connected client of kind `app` on platform `macos` from the last poll. This replaces AppleScript's `current session` and `show`, which need the Automation permission. Rex refuses app actions from outside with "Rex.app is not accepting actions" until Remote Control is on. With it on, both steps were run during planning from a process with no `REX_*` variables: Rex switched to another session and back in 30 ms per call. The first step needs no setting. Governs R7, R8, R12, R14.
- KTD5. **A pane's status is the most urgent among its status records.** A pane can hold several records, such as a parent and `parent/child`. The rank is the one `AgentSet.Rank` already uses: blocked, done, working, idle. Error is turned into blocked and an unknown state into idle where the reply is parsed, so no other code sees them. Governs R2, R3.
- KTD6. **Agents are ordered by urgency, then by their place in Rex.** Ties keep session order, window order and layout order. Rex's `updated_at` changes whenever the status message changes, so it cannot stand for the time of a status change and is not used. Governs R1.
- KTD7. **The block ID identifies an agent.** `RecencyTracker` keys on it, and presses send it back to Rex. Governs R4.
- KTD8. **Each key keeps the session, window and block IDs of its last poll.** A press uses them without reading Rex again. If the target closed in the meantime, Rex answers `not_found` and the press is logged and ends.
- KTD9. **The plugin is named `RexKeypad`, and its tiles use the `rex_` prefix.** The manifest name is permanent once published and also names the log file, so it avoids the bare name `Rex`, which a plugin from Rex's own makers might take. Projects are `RexKeypad.Core`, `RexKeypadPlugin` and `RexKeypad.Core.Tests`. Governs R11.
- KTD10. **Code Rex has no use for is deleted, not left unused.** That covers the `herdr-app` reader, the herdr-core client, the sort setting, pins and nesting in `AgentSet`, the grouped order and the order interface, the pane cycle, the shown-state read, the New Tab tile and its icon. One fixed order needs no strategy interface.
- KTD11. **The `LICENSE` copyright lines and the README acknowledgement are carried over.** The copied code descends from the herdr TUI plugin by Niklas Berglund, under MIT.

### High-Level Technical Design

Components and data flow on a poll:

```mermaid
flowchart TB
  Board[TileBoard: one poll per second] --> Backend[RexBackend]
  Backend --> Cli[RexCli: runs rex do -e script]
  Cli --> Runner[IProcessRunner]
  Runner --> Rex[(Rex server socket)]
  Cli --> State[RexState: sessions, windows, panes, records, app client]
  State --> Builder[SnapshotBuilder]
  Builder --> Set[AgentSet: which panes are agents, status, urgency]
  Builder --> Recency[RecencyTracker]
  Builder --> Snapshot[Snapshot: Spaces, Agents, Recent]
  Snapshot --> Tiles[27 tiles: Space, Agent, Recent]
  Tiles --> Glue[TileCommand in RexKeypadPlugin: redraw]
```

A press on an Agent key:

```mermaid
sequenceDiagram
  participant Key as AgentTile
  participant Backend as RexBackend
  participant Open as open -b
  participant Server as Rex server
  participant App as Rex app
  Key->>Open: bring Rex forward (not awaited)
  Key->>Backend: focus agent (inside the press queue)
  Backend->>Server: session.focus_block
  Server-->>Backend: ok, or not_found
  Backend->>App: session.select with session and window
  App-->>Backend: performed, or failure
  Note over Key,Backend: with no app client the press ends after open -b
```

Shape of the script's reply, as directional guidance. Field names follow what Rex returns:

```text
{ sessions: [ { session_id, label,
                windows: [ { window_id, label,
                             blocks: [ { block_id, label, title, records: [ { id?, state, kind?, app?, title? } ] } ] } ] } ],
  app_clients: [ { client_id, platform, connection_state } ] }
```

Offline has one cause, and a closed app is not it:

| Situation | Keys show | A press does |
|---|---|---|
| Server reachable, app connected | status | opens Rex, focuses the target, selects its session |
| Server reachable, no app client | status | opens Rex only (R10) |
| Server unreachable or `rex` not found | offline | opens Rex only (R9) |

### Output Structure

```text
src/RexKeypad.Core/        SDK-free: reader, agent list, snapshot, tiles, poll loop, PNG rendering
src/RexKeypadPlugin/       thin Logi SDK glue; compiles the Core sources in
tests/RexKeypad.Core.Tests/
  Fixtures/                captured replies of the snapshot script
tools/Images/              regenerates the package icon
package/
  metadata/LoupedeckPackage.yaml
  actionicons/             rex_<kind>_<slot>.svg, 27 files
  actionsymbols/           rex_<kind>_<slot>.svg, 27 files
.github/workflows/         ci.yml, release.yml
docs/plans/
```

### Assumptions

- `Versions/Current` in the Rex server path stays valid across Rex updates. It is a directory today, next to one named for the build number. U2 confirms it or picks another path.
- A script run by `rex do -e` may call `session.attach` for every session without any effect the user can see. The test run during planning showed none.
- Rex's API is at revision 31 and promises no stability. The plugin is tested against Rex 1.0.1 only.

### Risks

| Risk | Effect | Response |
|---|---|---|
| The user leaves Remote Control off | Presses reach only agents in the session Rex shows | R14: the press degrades, the log and the README say why |
| A Rex update changes the Lua API or the reply shape | Keys go offline | The reader reports an unreadable reply as offline and logs it once per streak; fixtures make the change easy to see |
| Several app clients are connected, such as a paired device | `session.select` reaches the wrong client | Pick the connected macOS app client; documented as an accepted limit |
| Non-agent programs report status | They take Agent keys | They are idle most of the time and sort last; listed in Scope Boundaries |
| The `rex` path moves | Keys stay offline | One log line names the paths tried; README troubleshooting covers it |

### Sources

- `HANDOFF.md`: goal, prior decisions, and the first Rex API findings.
- `~/Github/herdrApp-logi-plugin`: the code to copy. Its `CLAUDE.md` lists the invariants that carry over, and `CODING_STANDARDS.md` the rules.
- `rex api describe <method>` and `rex api list`: the schemas for `session.view`, `session.focus_block`, `session.focus_window`, `client.list` and `com.superlogical.terminal.program_status`.
- `rex -C <client> actions --json`: the arguments of the app action `session.select`.
- Corrections to `HANDOFF.md` found during planning: `program_status` needs `session_id` and `block_id` in its arguments, the `-s <block>` form fails; the `rex` binary is not at `~/.local/bin/rex`.

---

## Implementation Units

### U1. Bring the Herdr App code over and cut it down

- **Goal:** The repository builds and its tests pass with the copied code renamed for Rex and everything Herdr-specific removed.
- **Requirements:** R11; KTD9, KTD10, KTD11.
- **Dependencies:** none.
- **Files:**
  - `RexKeypad.slnx`, `Directory.Build.props`, `.gitignore`, `LICENSE`
  - `src/RexKeypad.Core/` (from `src/HerdrApp.Core/`): `Tiles.cs`, `TileBoard.cs`, `TileFaces.cs`, `RingPng.cs`, `RecencyTracker.cs`, `Snapshot.cs` (the `Snapshot`, `Space` and `Agent` records only), `Status.cs`, `Log.cs`, `IProcessRunner.cs`, `ProcessRunner.cs`, `IWindowActivator.cs`, `WindowActivator.cs`, the backend interface, `RexKeypad.Core.csproj`
  - `src/RexKeypadPlugin/`: `RexKeypadPlugin.cs`, `RexKeypadApplication.cs`, `TileCommand.cs`, `RexKeypadPlugin.csproj`
  - `tests/RexKeypad.Core.Tests/`: the tests and fakes for the files kept, `RexKeypad.Core.Tests.csproj`
  - `tools/Images/`
  - `.agents/skills/mx-keypad-claude-code-codex/`, `.claude/skills/`, `skills-lock.json`
- **Approach:**
  1. Copy the source repository's tracked files, leaving out `docs/plans/`, build output and everything KTD10 names.
  2. Do not carry over `AgentSet.cs`, `SnapshotBuilder.cs`, `AgentFacts.cs`, `WindowState.cs`, the sort setting, the order files, or their tests. They depend on the herdr-core types, and U3 writes `AgentSet` and `SnapshotBuilder` fresh. Give `WindowActivator` its own time limit, since it borrowed one from the removed reader.
  3. Rename namespaces, projects, the plugin class, the application class and the tile-name prefix per KTD9.
  4. Remove the New Tab tile, the pane cycle and the shown-state read from the tiles and the backend interface. A Space press shows its space and nothing more.
  5. Point `WindowActivator` at the bundle ID `com.superlogical.rex`.
- **Patterns to follow:** the two-project split and the `<Compile Include="../…Core/*.cs" />` line in the source `HerdrAppPlugin.csproj`.
- **Test scenarios:**
  - `Tile.CreateAll` returns 27 tiles named `rex_space_1` to `rex_recent_9`, with no `new` kind.
  - A Space tile holding a space asks the backend to show it when pressed, and makes no read first.
  - The carried tests for `TileBoard`, `RecencyTracker`, `RingPng` and `TileFaces` pass unchanged apart from names.
- **Verification:** the solution builds with warnings as errors and every remaining test passes. No file mentions `herdr-app`, herdr-core or a sort setting.

### U2. Read Rex in one call

- **Goal:** One call returns the state of every session as typed records, and every way Rex can be missing reads as "not there".
- **Requirements:** R9, R12, R13; KTD1, KTD2, KTD3, KTD5.
- **Dependencies:** U1.
- **Files:** `src/RexKeypad.Core/RexCli.cs`, `src/RexKeypad.Core/SnapshotScript.cs`, `src/RexKeypad.Core/RexState.cs`, `tests/RexKeypad.Core.Tests/RexCliTests.cs`, `tests/RexKeypad.Core.Tests/Fixtures/*.json`
- **Approach:**
  1. `RexState` holds sessions, windows, panes, each pane's status records, and the app client, as plain records.
  2. `RexCli` resolves the command per KTD3, runs the script per KTD1 with the flags of KTD2, and parses the reply.
  3. Error-to-blocked and unknown-to-idle happen here, with one log line per unknown state name.
  4. A read returns null for a missing command, exit code 4, a timeout, and a reply that does not parse. Each distinct problem is logged once per streak, as `HerdrAppCli.Problem` does.
  5. Commands (`FocusBlock`, `FocusWindow`, `SelectSession`) throw on a non-zero exit, so the press that issued one logs it.
- **Execution note:** Before writing the parser, run the script from a shell with no `REX_*` variables and save the replies as fixtures: several sessions, a pane with parent and child records, a pane with no records, a blocked agent with a `kind`. In the same sitting confirm that `Versions/Current` resolves, and save the refusal Rex gives with Remote Control off as a fixture too.
- **Patterns to follow:** `HerdrAppCli` in the source repository for command resolution, failure classification and logging; `FakeProcessRunner` for tests.
- **Test scenarios:**
  - A fixture with three sessions parses into three sessions with their windows and panes in reply order.
  - A pane with records `idle` and `leaf/reader` `idle` keeps both records.
  - A record with state `error` reads as blocked; a record with state `paused` reads as idle and is logged once across two reads.
  - Exit code 4 returns null and logs nothing as a fault.
  - A timeout, a non-zero exit other than 4, and a reply that is not JSON each return null and log once across two identical failures.
  - No candidate path exists: the read returns null, one line names the paths tried, and no process starts.
  - Every run carries `--autostart=false`, and the script is one argument.
  - `SelectSession` with a failing exit throws with Rex's error text.
  - `SelectSession` answered with "not accepting actions" throws an error the backend can tell apart from other failures.
- **Verification:** the tests pass against fixtures captured from the live Rex, and no test starts a process.

### U3. Build the agent list and the snapshot

- **Goal:** The Rex state becomes the Spaces, Agents and Recent lists the tiles read.
- **Requirements:** R1, R2, R3, R4, R5, R6; KTD5, KTD6, KTD7, KTD8.
- **Dependencies:** U2.
- **Files:** `src/RexKeypad.Core/AgentSet.cs`, `src/RexKeypad.Core/SnapshotBuilder.cs`, `src/RexKeypad.Core/Snapshot.cs`, `tests/RexKeypad.Core.Tests/AgentSetTests.cs`, `tests/RexKeypad.Core.Tests/SnapshotBuilderTests.cs`
- **Approach:**
  1. `AgentSet` keeps the panes with at least one record and gives each the status of KTD5.
  2. The builder orders agents per KTD6 and ranks them for Recent with `RecencyTracker`, keyed per KTD7.
  3. A space is one window. `Snapshot.Space` and `Snapshot.Agent` carry the IDs of KTD8.
  4. Labels follow R6. The generated window label has the form `Window` plus eight hex digits, and the default pane label is `shell`. Claude Code sets the terminal title to the conversation's topic, which tells apart two agents in one session.
- **Patterns to follow:** the source `AgentSet.Rank` and `SnapshotBuilder.ToSpace`.
- **Test scenarios:**
  - Agents in three sessions come out as one list: blocked first, then done, working, idle.
  - Two working agents keep session order, then window order.
  - A pane with no records is not an agent, and its window still gets a Space entry with no status.
  - A pane with records `working` and `blocked` shows blocked.
  - A window with one idle and one working agent has status working.
  - Spaces list session A's two windows, then session B's one.
  - A window labelled `Window f8d3e745` in session `wispy-valley` is labelled `wispy-valley`; a window labelled `logs` keeps `logs`.
  - An agent whose terminal title is `Plan de HANDOFF.md` is labelled with that title, cut to the label length.
  - With an empty title, a pane labelled `shell` in session `rex-plugin` is labelled `rex-plugin`, and a pane labelled `notes.md` keeps its label.
  - Across two builds, an agent going from working to blocked moves to the front of Recent; one going from done to idle does not move.
  - Ten agents: the tenth is absent from the nine keys and present in the list.
- **Verification:** the tests pass, and the lists are built from `RexState` alone, with no call to Rex.

### U4. Wire presses and the backend

- **Goal:** A press reaches Rex through the queue, and the three situations of the design table behave as stated.
- **Requirements:** R7, R8, R9, R10, R13, R14; KTD4, KTD8.
- **Dependencies:** U3.
- **Files:** `src/RexKeypad.Core/RexBackend.cs`, the backend interface, `src/RexKeypad.Core/Tiles.cs`, `src/RexKeypad.Core/TileFaces.cs`, `src/RexKeypadPlugin/RexKeypadPlugin.cs`, `tests/RexKeypad.Core.Tests/RexBackendTests.cs`, `tests/RexKeypad.Core.Tests/TileTests.cs`, `tests/RexKeypad.Core.Tests/FakeBackend.cs`
- **Approach:**
  1. `RexBackend` composes `RexCli`, `SnapshotBuilder` and the window activator, with a `CreateDefault` used by the plugin's `Load`.
  2. The backend remembers the app client of the last poll. That field is read by presses and written by the poll, so it is guarded.
  3. Focus and select run in order inside the press queue, each with a three-second limit. `open -b` is never awaited.
  4. With no app client, a press that acts calls only the activator.
- **Patterns to follow:** `Tile.Enqueue` and `Tile.BringWindowForward` in the source; the concurrency rules in `CODING_STANDARDS.md`.
- **Test scenarios:**
  - An Agent press issues `session.focus_block` with the agent's session and block, then `session.select` with its session and window, in that order.
  - A Space press issues `session.focus_window`, then `session.select`.
  - `session.focus_block` fails with `not_found`: the press is logged, `session.select` is not issued, and a second press runs normally.
  - No app client in the last poll: the press calls the activator and issues no `rex` command.
  - Rex refuses `session.select` because Remote Control is off: the focus call has already run, the press ends, and the reason is logged once across two presses.
  - Offline tiles: a press on any slot, empty ones included, calls only the activator.
  - An empty slot online does nothing when pressed.
  - Two presses queued together run one after the other.
  - The activator throwing does not fail the press.
- **Verification:** the tests pass with a no-op activator and a fake runner. On the device, an Agent key for an agent in another session leaves Rex in front on that pane.

### U5. Package, icons and pipelines

- **Goal:** A Release build produces a package the Logi tool verifies, and CI runs the same steps.
- **Requirements:** R11; KTD9.
- **Dependencies:** U1.
- **Files:** `package/metadata/LoupedeckPackage.yaml`, `package/metadata/Icon256x256.png`, `package/actionicons/rex_*.svg`, `package/actionsymbols/rex_*.svg`, `.github/workflows/ci.yml`, `.github/workflows/release.yml`, `tools/Images/Icon.cs`
- **Approach:**
  1. The manifest takes the plugin name of KTD9, version 0.1.0, the macOS-only folder lines kept verbatim, and this repository's URLs.
  2. The space, agent and recent icon sets are copied and renamed for slots 1 to 9. The `new` sets are not copied.
  3. Both workflows use the new solution and package names.
- **Execution note:** This unit is packaging. Prove it with a Release build, `pack` and `verify`, not with unit tests.
- **Test scenarios:** Test expectation: none -- packaging and configuration only.
- **Verification:** `logiplugintool verify` accepts the package, and each of the 27 tile names has an icon in both folders.

### U6. Documentation

- **Goal:** A user can install and troubleshoot the plugin, and a contributor finds the commands, the architecture and the invariants.
- **Requirements:** R9, R10, R12, R14.
- **Dependencies:** U4, U5.
- **Files:** `README.md`, `CLAUDE.md`, `CODING_STANDARDS.md`, `CHANGELOG.md`, `RELEASE.md`
- **Approach:**
  1. `README.md` follows the source's sections: what the keys show, install with the Remote Control step, the offline and closed-app behaviour, accepted limits, troubleshooting, privacy, acknowledgements, license.
  2. `CLAUDE.md` carries the commands with the `CI=true` prefix, the two-project architecture, the runtime flow and the invariants, rewritten for Rex.
  3. `CODING_STANDARDS.md` is copied with "Herdr" replaced, since its rules are not Herdr-specific.
  4. `HANDOFF.md` is removed once `CLAUDE.md` covers what it said.
- **Test scenarios:** Test expectation: none -- documentation only.
- **Verification:** every command in `CLAUDE.md` runs as written, and the README names each accepted limit in Scope Boundaries that a user can meet.

---

## Verification Contract

| Check | Command or action | Applies to |
|---|---|---|
| Unit tests | `CI=true dotnet test RexKeypad.slnx` | U1–U4 |
| Release build | `CI=true dotnet build RexKeypad.slnx -c Release` | all |
| Package | `logiplugintool pack build/Release RexKeypad.lplug4` then `logiplugintool verify RexKeypad.lplug4` | U5 |
| Live load | `dotnet build src/RexKeypadPlugin`, then read `~/Library/Application Support/Logi/LogiPluginService/Logs/plugin_logs/RexKeypad.log` | U4, on device |
| Status on device | Start agents in two sessions, put another app in front, watch a key change within two seconds | R1, R3 |
| Press on device | With Remote Control on, press an Agent key for an agent in a session Rex is not showing | R7, R14 |
| Offline on device | Quit Rex and its server: keys show offline and the server is not restarted; a press opens Rex | R9 |
| Closed app on device | Close the Rex app with the server running: keys keep status; a press opens Rex | R10 |
| Coexistence on device | Load next to the Herdr App plugin | R11 |

Every `dotnet` command carries `CI=true`, except the live load, which is meant to link the build into the Plugin Service.

---

## Definition of Done

- Every requirement R1 to R14 is met, and each unit's Verification holds.
- The unit tests, the Release build and the package checks pass locally and in CI.
- The user has run the on-device checks in the Verification Contract, or the README lists the ones not yet run under "Not yet verified live".
- No test starts a real process, opens an application or touches the real Rex socket.
- No copied code that Rex has no use for remains, and no code from an abandoned approach is left in the diff.
- `LICENSE` and the README carry the credits of KTD11.
