---
title: Seen Finished Agents - Plan
type: feat
date: 2026-12-13
artifact_contract: ce-unified-plan/v1
product_contract_source: ce-plan-bootstrap
execution: code
---

# Seen Finished Agents - Plan

## Goal Capsule

- **Objective:** On the keypad, a filled green key means an agent finished and the user has not opened it yet; an agent the user opened from the keypad shows as idle until it reports something new.
- **Means:** The plugin keeps an in-memory set of agents the user opened from the keypad while they were `done`, and shows those agents as `idle` (KTD1, KTD2).
- **Authority:** This plan's Product Contract wins over the README and code comments that say Rex itself turns `done` into `idle` when an agent is looked at (R9).
- **Execution profile:** One pull request, built unit by unit as atomic commits on a feature branch off `main`.
- **Stop conditions:**
  - Before U1, ask the user to run the first device check in the Verification Contract and wait for the result. If Rex already reports `idle` for a `done` agent after a keypad press with Remote Control on, stop: only the README needs changing.
  - Stop and ask if implementing R3 needs a change to `IRexBackend` that the tiles would have to know about.
- **Who finishes:** The implementer delivers code, tests and docs. The user runs the on-device checks, because they need the keypad and the live Logi Plugin Service.

---

## Product Contract

### Summary

Pressing a keypad key that opens a `done` agent marks that agent as seen, and a seen agent is drawn and ordered as `idle` until its reported status changes. A Space key now goes to the pane in its window that needs attention instead of only showing the window.

### Problem Frame

Rex shows the status each program reports through OSC 7501, and Claude Code reports `done` when its turn ends and keeps it until the next prompt. Rex has no notion of "seen", so a finished agent stays a filled green key for hours after the user has read its answer. On the device on 2026-12-13, a pane in `rex-plugin` was still `done` two hours after it finished. With every finished agent filled green, the keypad cannot tell the user which finished agents still need reading, which is the reason the green fill exists. The README and `RecencyTracker` assume Rex clears `done` when an agent is looked at; that assumption was never verified live and the observation above contradicts it.

### Requirements

**Seen marks**

- R1. An Agent or Recent key press on an agent whose status is `done` marks that agent seen, but only when Rex accepted the press (R3).
- R2. A seen agent is shown and ordered as `idle` on Agent, Recent and Space keys. It sorts among idle agents by Rex order.
- R3. Rex accepted a press when the app client existed, the focus call succeeded, and the app switched to the session. With the Rex app closed, with Remote Control off, or with a refused or failed call, nothing is marked seen.
- R4. A seen mark ends when the agent reports any status other than `done`, or no longer appears in a poll. A later `done` shows filled green again.
- R5. A `blocked` agent is never marked seen.
- R6. Seen marks live only in the plugin's memory and are lost when the Plugin Service restarts.

**Space keys**

- R7. A Space key press focuses the pane in its window that needs attention: the first `blocked` agent in Rex order, or else the first `done` agent that is not seen. That press marks a `done` agent seen under R1 and R3.
- R8. When no agent in the window needs attention, a Space key press shows the window as it does today.

**Documentation**

- R9. The README, `CLAUDE.md` and code comments describe filled green as "finished and not yet opened from the keypad", state R6 as a known limit, and stop claiming that Rex turns `done` into `idle` on its own.

### Key Decisions

- **Mark seen on a keypad press.** (session-settled: user-directed — chosen over only correcting the README, and over detecting what the user looks at in the Rex app: the plugin cannot know which session the app shows.) Governs R1, R7.
- **Memory only.** (session-settled: user-approved — chosen over persisting marks to disk: a restart of the Plugin Service is rare and a re-press is cheap.) Governs R6.
- **A seen agent orders as idle.** (session-settled: user-directed — chosen over keeping its position with only a new face: a seen agent would otherwise sit above agents that are working.) Governs R2.
- **A Space press goes to the pane that needs attention.** (session-settled: user-directed — chosen over a Space press that only shows the window: the user wants the key to land on the agent waiting for them.) Governs R7, R8.
- **Mark only what Rex accepted.** (session-settled: user-directed — chosen over marking on every press: the plugin already sees each refusal, so the check is cheap.) Governs R3.

### Acceptance Examples

- AE1. Covers R1, R2. Given agents A (`done`) and B (`working`) with A on Agent 1, when the user presses Agent 1 and Rex accepts, then on the next poll A draws a green outline and B moves to Agent 1.
- AE2. Covers R3. Given Remote Control is off, when the user presses a `done` agent's key, then the key stays filled green.
- AE3. Covers R4. Given A is seen, when A reports `working` and later `done`, then A is filled green again.
- AE4. Covers R7. Given a window with a `blocked` agent and an unseen `done` agent, when the user presses its Space key, then the `blocked` pane is focused and nothing is marked seen.
- AE5. Covers R7, R8. Given a window whose only agent is `working`, when the user presses its Space key, then the window is shown and no pane is focused.

### Scope Boundaries

- Detecting that the user looked at an agent with the mouse or keyboard in the Rex app. Rex does not tell the plugin which session the app shows.
- Persisting seen marks across restarts (R6).
- Not built: a grace period that keeps a mark when an agent is missing from one poll. A session whose read fails for one poll drops its agents and their marks, so a seen agent can turn green again. Evidence that would change this: the flicker seen on the device.
- Not built: catching a `done` → `working` → `done` cycle shorter than the one-second poll. The new `done` would inherit the old mark. Evidence that would change this: an agent that finishes again within a second of being opened and stays outlined.
- Cycling through every pane of a window with repeated Space presses stays deferred, as `CLAUDE.md` already records. R7 only picks among agents that need attention, so repeated presses on a window with several unseen `done` agents visit each of them, and then the key falls back to showing the window.

---

## Planning Contract

### Key Technical Decisions

- KTD1. **The backend owns the seen set; the tiles do not change.** `RexBackend` holds one seen-agents object shared by its `SnapshotBuilder` and its press methods. `FocusAgentAsync` and `ShowSpaceAsync` mark seen themselves after an accepted press (R3), so `IRexBackend`, `Tile` and `FakeBackend` keep their current shape. `NavigateAsync` reports whether Rex accepted instead of returning nothing.
- KTD2. **The override runs in `SnapshotBuilder.Build`, before `AgentSet` ordering and `RecencyTracker`.** A seen agent enters both as `idle`, so Agents, Recent and Space status all follow R2 from one place. `RecencyTracker` already treats `done` and `idle` as one status, so marking seen never reorders Recent keys, keeping the invariant in `CLAUDE.md`. Pruning for R4 reads the status Rex reported, before the override.
- KTD3. **Mark by block id and remember the status that was marked.** The press marks the block id of the agent it acted on, from the last poll (the "slot is a position" invariant). On each build, a mark is dropped when its block is absent or reports anything but `done` (R4). The set is guarded by a lock, as `RecencyTracker` does, because the poll and the press queue touch it from different threads.
- KTD4. **A Space carries its attention agent.** `SnapshotBuilder.ToSpace` records the agent R7 picks, using `AgentSet` order within the window, which is already Rex order. `ShowSpaceAsync` focuses that agent's pane through the same path as `FocusAgentAsync`, or shows the window when there is none (R8).
- KTD5. **Remote Control off is a refusal for R3.** `NavigateAsync` still logs the Remote Control warning once and still does not throw. It now reports "not accepted" in that case, so the press ends normally and nothing is marked.

### High-Level Technical Design

The seen mark for one agent:

```mermaid
stateDiagram-v2
  [*] --> Unseen: agent reports done
  Unseen --> Seen: keypad press accepted by Rex
  Unseen --> [*]: reports another status or disappears
  Seen --> [*]: reports another status or disappears
  note right of Seen: drawn and ordered as idle
```

A Space key press:

```mermaid
flowchart TB
  P[Space press] --> A{Blocked agent in window?}
  A -->|yes| F[Focus that pane]
  A -->|no| D{Unseen done agent in window?}
  D -->|yes| G[Focus that pane]
  D -->|no| W[Show the window as today]
  G --> K{Rex accepted?}
  K -->|yes| M[Mark it seen]
  K -->|no| E[End the press]
```

### Implementation Constraints

- The status vocabulary stays with the reader: the override produces `idle`, never a new status, so `TileFaces` and the tile names do not change.
- Failures degrade and never throw out of the poll loop or the press queue. A press that fails ends as it does today.
- Tests never start a real process. They use `FakeProcessRunner` with the fixture in `tests/RexKeypad.Core.Tests/Fixtures/` and `LogCapture`.

---

## Implementation Units

### U1. Seen-agents memory and the status override

- **Goal:** A seen agent comes out of a snapshot as `idle` and in idle order, and marks end per R4.
- **Requirements:** R2, R4, R5, R6
- **Dependencies:** none
- **Files:**
  - `src/RexKeypad.Core/SeenAgents.cs` (new)
  - `src/RexKeypad.Core/SnapshotBuilder.cs`
  - `src/RexKeypad.Core/AgentSet.cs` if the override needs a hook there
  - `tests/RexKeypad.Core.Tests/SeenAgentsTests.cs` (new)
  - `tests/RexKeypad.Core.Tests/SnapshotBuilderTests.cs`
- **Approach:**
  1. A small class keyed by block id with mark, prune-against-a-build and is-seen operations under one lock (KTD3).
  2. `SnapshotBuilder` takes the seen set, prunes it against the agents of the current read, and overrides seen `done` agents to `idle` before ordering and before `RecencyTracker` (KTD2).
  3. Marking refuses an agent whose status is not `done`, which covers R5.
- **Patterns to follow:** `RecencyTracker` for keyed state with a lock and removal of absent keys.
- **Test scenarios:**
  - A seen `done` agent is listed as `idle` and sorts after a `working` agent. Covers AE1.
  - Two seen agents and an idle one keep Rex order among themselves.
  - A seen agent that reports `working` loses its mark; when it reports `done` again it is `done` and filled. Covers AE3.
  - A seen agent missing from one read loses its mark.
  - Marking a `blocked` or `working` agent changes nothing.
  - A window whose only `done` agent is seen has `idle` status.
  - Recent order does not change when an agent becomes seen, and does change when it later reports `working`.
  - Concurrent marks from another thread while a build runs neither throw nor lose a mark. This seam catches unguarded access; it will not prove the absence of every race.
- **Verification:** The new and existing `SnapshotBuilderTests` and `RecencyTrackerTests` pass.

### U2. An accepted agent press marks it seen

- **Goal:** Agent and Recent presses mark their `done` agent seen only when Rex accepted them.
- **Requirements:** R1, R3, R5
- **Dependencies:** U1
- **Files:**
  - `src/RexKeypad.Core/RexBackend.cs`
  - `tests/RexKeypad.Core.Tests/RexBackendTests.cs`
- **Approach:**
  1. `NavigateAsync` reports whether Rex accepted: false with no app client or with Remote Control off, true when both calls succeeded. A thrown command still propagates to the tile as today (KTD5).
  2. `FocusAgentAsync` marks the agent's block id after an accepted press when the agent it was given is `done` (KTD1, KTD3).
- **Patterns to follow:** the existing `RexBackendTests` setup with `FakeProcessRunner` replies for `session.focus_block` and `session.select`.
- **Test scenarios:**
  - A `done` agent press with both calls succeeding marks it seen: the next poll shows it `idle`.
  - With Remote Control off, the press focuses, logs the warning once, and the agent stays `done`. Covers AE2.
  - With no app client, no call runs and the agent stays `done`.
  - A refused `focus_block` (`not_found`) ends the press, nothing is marked, and the next press runs normally.
  - A `blocked` agent press that Rex accepts marks nothing.
- **Verification:** `RexBackendTests` pass, including the updated Remote Control test.

### U3. A Space press goes to the pane that needs attention

- **Goal:** A Space key focuses its window's blocked or unseen-done pane, and otherwise shows the window.
- **Requirements:** R7, R8
- **Dependencies:** U1, U2
- **Files:**
  - `src/RexKeypad.Core/Snapshot.cs`
  - `src/RexKeypad.Core/SnapshotBuilder.cs`
  - `src/RexKeypad.Core/RexBackend.cs`
  - `tests/RexKeypad.Core.Tests/SnapshotBuilderTests.cs`
  - `tests/RexKeypad.Core.Tests/RexBackendTests.cs`
- **Approach:**
  1. `Space` gains its attention agent, picked in `ToSpace` from the window's agents in `AgentSet` order (KTD4).
  2. `ShowSpaceAsync` sends the attention agent through the agent path from U2, which marks a `done` one seen, or keeps today's `focus_window` path when there is none.
- **Patterns to follow:** `SnapshotBuilder.ToSpace` and `AgentSet.MostUrgent`.
- **Test scenarios:**
  - A window with a `blocked` and an unseen `done` agent picks the `blocked` one. Covers AE4.
  - A window with two unseen `done` agents picks the first in Rex order.
  - A window whose `done` agent is seen and whose other agent is `working` has no attention agent.
  - A Space press with an attention agent calls `session.focus_block` for that pane, then `session.select`, and marks a `done` one seen.
  - A Space press with no attention agent calls `session.focus_window` as today. Covers AE5.
- **Verification:** `SnapshotBuilderTests` and `RexBackendTests` pass; the existing Space press test is updated for the window-only case.

### U4. Documentation

- **Goal:** The docs describe the seen behaviour and stop claiming Rex clears `done` on its own.
- **Requirements:** R6, R9
- **Dependencies:** U1, U2, U3
- **Files:**
  - `README.md`
  - `CHANGELOG.md`
  - `CLAUDE.md`
  - `src/RexKeypad.Core/RecencyTracker.cs` (comment only)
  - `tests/RexKeypad.Core.Tests/RecencyTrackerTests.cs` (comment only)
- **Approach:**
  1. README: the filled-green row, the Space key press column, the ordering note that a seen agent sorts as idle and that pressing a `done` Agent key moves it down, the Recent paragraph, and a known limit for R6 and the one-poll flicker.
  2. `CLAUDE.md`: runtime flow step for the seen set, the Space press, and the invariant line about `done` → `idle`.
  3. `CHANGELOG.md`: an Added entry under 0.1.0 Unreleased.
  4. Comments that say Rex turns `done` into `idle` now say the plugin does it for keypad presses.
- **Test expectation:** none -- documentation and comments only.
- **Verification:** No text in the repo still says Rex turns `done` into `idle` on its own.

---

## Verification Contract

| Check | Command or action | Proves |
|---|---|---|
| Unit tests | `CI=true dotnet test RexKeypad.slnx` | U1–U3 behaviour |
| Release build | `CI=true dotnet build RexKeypad.slnx -c Release` | The plugin project, which tests do not compile, still builds with warnings as errors |
| Device check before U1 | With the installed 0.1.0 plugin and Remote Control on, press a filled green Agent key and read the pane's `program_status` on the next poll | The stop condition: whether Rex already clears `done` on focus |
| Device check after U4 | Install the new build, then press a `done` Agent key, a `done` key with Remote Control off, and a Space key whose window has a `done` agent | AE1, AE2 and R7 on the real keypad |

---

## Definition of Done

- R1–R9 hold, and AE1–AE5 are covered by tests or the device check.
- Unit tests and the Release build pass with no warnings.
- The device check after U4 passes on the keypad.
- No code from abandoned approaches is left in the diff.
