---
title: Seen By Looking - Plan
type: feat
date: 2026-12-18
artifact_contract: ce-unified-plan/v1
product_contract_source: ce-brainstorm
execution: code
---

# Seen By Looking - Plan

## Goal Capsule

- **Objective:** A finished agent turns from filled green to a green outline when the user has looked at it in the Rex app, even without pressing its key.
- **Means:** The plugin reads the receipts the Rex app keeps in its preferences file and marks a matching finished agent seen (KTD1, KTD3).
- **Authority:** This Product Contract amends the 2026-12-13 "Seen finished agents" plan. Where they disagree on how an agent becomes seen, this one wins.
- **Execution profile:** One pull request, built unit by unit as atomic commits on a feature branch off `main`.
- **Stop conditions:**
  - Stop if a receipt for a `done` status cannot be matched to that status's `updated_at` within one millisecond on the live preferences file (KTD3).
  - Stop and ask if the read needs anything beyond a file read: a new process per poll, a macOS permission, or a package dependency (R10).
- **Who finishes:** The implementer delivers code, tests and docs. The user runs the device check after the build, because it needs the keypad and the live Logi Plugin Service.

---

## Product Contract

Product Contract preservation: restructured, no scope change. The Verification and Outstanding Questions subsections moved to the Verification Contract and the Planning Contract. R8 was reworded to name the second read trigger that KTD4 needs; its intent, a read only when it can change a key, is unchanged.

### Summary

The keypad learns that a finished agent was seen from two sources: an accepted key press, as today, and the record the Rex app keeps of what the user has had on screen. The second source covers agents opened with the mouse or keyboard inside Rex.

### Problem Frame

Today an agent is seen only when a keypad press opened it. An agent the user read after opening it by mouse stays filled green, so the green fill no longer tells which finished agents are still unread. The Rex server API has no read state, but the Rex app stores one locally in its preferences (`Workspace.programActivitySeen`, list `receipts`).

Measured on 2026-12-18 against Rex 1.0.1:

- A `done` agent nobody looked at had no receipt after 44 s.
- Opening its tab with the mouse created a receipt in under 1 s, and the file on disk followed within 1 s.
- With its pane active but Rex behind another app, no receipt appeared for 32 s. It appeared when Rex came to the front.
- A receipt matches a status by block id and by a date equal to the status record's `updated_at`, to the second.
- The Logi Plugin Service is not sandboxed, so the plugin can read the file with no macOS prompt.

### Requirements

- R1. A `done` agent is seen when Rex holds a receipt for that agent's current `done` status.
- R2. A `done` agent is also seen after a keypad press Rex accepted, exactly as today. A press with Remote Control off, with the Rex app closed, or refused by Rex marks nothing.
- R3. A seen agent is shown and ordered as `idle` on Agent, Recent and Space keys, whichever source marked it.
- R4. A seen mark ends when the agent reports any status other than `done` or leaves the poll. A later `done` is filled green until it is seen again.
- R5. A `blocked` agent is never shown as seen, even when Rex holds a receipt for it.
- R6. Becoming seen through a receipt does not reorder the Recent keys.
- R7. When the receipts cannot be read (file missing, key missing, unknown shape), only R2 marks agents. Agents opened by mouse stay filled green, which is how the user notices Rex broke compatibility. The cause is logged once per streak.
- R8. The receipts are read only when at least one `done` agent is not yet seen, and either the preferences file changed since the last read or one of those agents was not looked up in that read. Otherwise a poll costs at most one file-status check.
- R9. Only the `receipts` list is used. Nothing else from the Rex preferences is kept, logged or shown; the neighbouring `announcements` list holds prompt text.
- R10. The read needs no macOS permission prompt, starts no extra process per poll, and never starts the Rex server.
- R11. README, `CLAUDE.md` and code comments describe both sources, state R7 as a known limit, and replace "the plugin runs only `rex` and `open`" and "Seen is the plugin's, not Rex's" with the new rule.

### Key Decisions

- **Either source marks seen.** (session-settled: user-directed — chosen over receipts replacing the press mark: a press that Rex accepted must always count.) Governs R1, R2.
- **Remote Control off still marks nothing.** (session-settled: user-directed — chosen over marking on every press: Rex did not switch session, so the agent was not shown.) Governs R2.
- **No special fallback when receipts break.** (session-settled: user-directed — chosen over hiding the failure: agents staying green is the signal that Rex changed.) Governs R7.
- **Read Rex's private preferences.** (session-settled: user-approved — chosen over inferring from the active window and focused pane in the API: those cannot tell which session the app shows or whether Rex is in front.) Governs R1, R9, R10.
- **Seen marks stay in memory.** Carried from the earlier plan; receipts are re-read from Rex after a restart, press marks are lost.

### Acceptance Examples

- AE1. Covers R1, R3. Given agent A is `done` and unseen, when the user opens its tab with the mouse, then within about 2 s its key shows a green outline.
- AE2. Covers R1. Given A finishes while its pane is active but Rex is behind another app, then its key stays filled green until Rex comes to the front.
- AE3. Covers R2. Given Remote Control is off, when the user presses A's key, then the key stays filled green.
- AE4. Covers R4. Given A is seen by receipt, when A reports `working` and then `done`, then A is filled green again.
- AE5. Covers R7. Given the receipts key is missing, when the user opens A by mouse, then A stays filled green, a press still marks it, and the log names the cause once.
- AE6. Covers R8. Given no agent is `done` and unseen, when the preferences file changes, then the plugin does not parse it.

### Scope Boundaries

- Persisting press marks to disk.
- Following Rex's event stream instead of polling.
- Using the active window, focused pane or frontmost app as a seen signal.
- A README tutorial for Remote Control: the install steps already cover it (step 3).
- Guarding against a format change in a future Rex beyond R7.
- Not built: a cache of every receipt in memory. Each read keeps only the matches for agents that are `done` and unseen (KTD4). Evidence that would change this: a preferences file that takes more than a few milliseconds to read.
- Not built: reading through the macOS preferences API instead of the file. It would see a receipt up to one second earlier, at the cost of native interop that the unit tests cannot reach.
- Not built: running `plutil` to extract the receipts instead of parsing the file. It would remove the reader in U1, but the file changes on every status alert, so a process would start every few seconds while any finished agent is unseen (R10).
- Not built: an XML property list reader. Rex writes the binary format; any other format is "cannot be read" under R7.

---

## Planning Contract

### Key Technical Decisions

- KTD1. **Read the preferences file directly, with a small binary property list reader in `RexKeypad.Core`.** The file is `~/Library/Preferences/com.superlogical.rex.plist`, about 46 KB, written atomically by macOS. A hand-written reader keeps the plugin free of dependencies and of a process per poll (R10), and it is unit-tested with a fixture. It instantiates the labeled Key Decision "Read Rex's private preferences" (R1, R9, R10).
- KTD2. **The reader resolves only what it is asked for.** It walks from the root dictionary to `Workspace.programActivitySeen`, then `receipts`, then each entry's `block`, `record` and `date`. It never decodes `alerted` or `announcements` (R9). It supports the object kinds those three fields and their containers use, and reports any other shape as unreadable.
- KTD3. **A receipt matches a status when block id and record id are equal and the receipt date is within one millisecond of the record's `updated_at`.** Rex stores the receipt date truncated to milliseconds; `updated_at` carries microseconds. Checked on three live `done` panes on 2026-12-18. The root record's id is the empty string in a receipt and absent in the status reply.
- KTD4. **Read on demand, keep nothing.** A read happens only when at least one agent is `done` and unseen, and either the file's modification time or size changed since the last read, or one of those agents was not looked up in the last read. The second condition covers a receipt written between the snapshot and the previous read. A match becomes an ordinary seen mark, so the receipts themselves are dropped after each read (R8).
- KTD5. **One seen set, two writers.** A receipt match marks the agent in the existing `SeenAgents` set, by block id, exactly as an accepted press does. Pruning, the `idle` override, ordering and Recent therefore need no change (R3, R4, R6). Only agents whose status is `done` are looked up, which covers R5.
- KTD6. **The agent that is looked up is the pane's most recently updated `done` record.** A pane can hold several records; the keypad shows one status per pane.
- KTD7. **A failed read is logged once per streak and changes nothing.** Missing file, missing key, wrong container type, malformed bytes and a file over 4 MB all end the same way: no marks from receipts on that poll, one warning naming the cause, and a retry on the next poll that needs a read (R7). This follows `RexCli.Problem`.
- KTD8. **File access is injected.** The receipts source takes the path and two functions, one for the file's status and one for its bytes, defaulting to the real file system. Tests pass fixture bytes and never touch the user's preferences.

### High-Level Technical Design

```mermaid
flowchart TB
  P[Poll: Rex state read] --> C[Collect agents with done record id and time]
  C --> U{Any done agent not yet seen?}
  U -->|no| A[Apply seen marks, order, rank]
  U -->|yes| G{File changed, or a new agent to look up?}
  G -->|no| A
  G -->|yes| R[Read file, extract receipts]
  R -->|unreadable| L[Log cause once per streak]
  L --> A
  R -->|ok| M[Mark each agent whose receipt matches]
  M --> A
```

### Assumptions

- A pane's most recently updated `done` record is the one whose receipt means the user saw the pane (KTD6). Only root records were observed with receipts for `done`.
- Rex keeps writing receipts for a status that arrives while its pane is on screen. Seen for `blocked` and twice for `done` on 2026-12-18, without a controlled check that Rex was in front.

### Implementation Constraints

- The status vocabulary stays with the reader, and the override still produces `idle`.
- Failures degrade and never throw out of the poll loop.
- Tests never start a process and never read the real preferences file.
- No `GeneratedRegex` or other source generator in new code: see `docs/solutions/build-errors/generatedregex-cs8795-targeting-pack-from-nuget.md`.

---

## Implementation Units

### U1. Binary property list reader

- **Goal:** Read dictionaries, arrays, strings and dates out of a binary property list by path, without decoding anything else.
- **Requirements:** R9, R10
- **Dependencies:** none
- **Files:**
  - `src/RexKeypad.Core/BinaryPlist.cs` (new)
  - `tests/RexKeypad.Core.Tests/BinaryPlistTests.cs` (new)
  - `tests/RexKeypad.Core.Tests/Fixtures/rex-preferences.plist` (new, binary, ids and text replaced)
- **Approach:**
  1. Parse the 32-byte trailer and the offset table, with every offset and length bounds-checked.
  2. Resolve objects lazily by reference: dictionary lookup by key, array enumeration, ASCII and UTF-16 strings, dates, and the integer form used for long lengths (KTD2).
  3. Throw one custom exception type for every malformed or unsupported shape.
- **Patterns to follow:** `RingPng` for byte-level work without libraries.
- **Test scenarios:**
  - The fixture's `Workspace.programActivitySeen` → `receipts` yields the expected block ids, record ids and dates to the millisecond.
  - A dictionary with more than 14 entries and a string longer than 14 bytes are read, since both use the extended length form.
  - A UTF-16 string value is read.
  - A missing key returns "not found" and does not throw.
  - Bytes that do not start with the binary header throw the format exception.
  - A truncated file, an offset past the end and a reference past the object count each throw the format exception and never an index error.
- **Verification:** `BinaryPlistTests` pass.

### U2. Receipts source

- **Goal:** Answer "which of these `done` statuses has a receipt" from the Rex preferences file, reading it only when needed.
- **Requirements:** R1, R7, R8, R9, R10
- **Dependencies:** U1
- **Files:**
  - `src/RexKeypad.Core/SeenReceipts.cs` (new: the interface and the file-backed source)
  - `tests/RexKeypad.Core.Tests/SeenReceiptsTests.cs` (new)
- **Approach:**
  1. An interface takes the `done` and unseen agents and returns the ones a receipt matches (KTD3, KTD6).
  2. The file-backed source applies the read condition in KTD4, remembering the last modification time, size and looked-up statuses.
  3. Failures follow KTD7; a good read clears the remembered problem.
  4. File access is injected per KTD8, with the default path under the user's home directory.
- **Patterns to follow:** `RexCli` for injected file checks, the home directory default and `Problem`.
- **Test scenarios:**
  - Covers AE1. An agent whose `done` time is within one millisecond of a receipt for its block and record is returned.
  - A receipt for the same block with a different time, or a different record id, does not match.
  - Covers AE6. With no agent passed in, neither the status nor the bytes function is called.
  - A second call with the same agents and an unchanged file does not read the bytes again.
  - A second call with a new agent and an unchanged file reads again.
  - A changed modification time or size reads again.
  - Covers AE5. A missing file, a missing `receipts` key and malformed bytes each return no match and log one warning; a second failing call logs nothing; a good read followed by a failure logs again.
  - A file larger than the size limit is not read and is logged as a failure.
- **Verification:** `SeenReceiptsTests` pass, with warnings captured by `LogCapture`.

### U3. Status times through the reader

- **Goal:** Each agent knows the record id and time of the `done` status it shows.
- **Requirements:** R1
- **Dependencies:** none
- **Files:**
  - `src/RexKeypad.Core/SnapshotScript.cs`
  - `src/RexKeypad.Core/RexState.cs`
  - `src/RexKeypad.Core/RexCli.cs`
  - `src/RexKeypad.Core/Snapshot.cs`
  - `src/RexKeypad.Core/AgentSet.cs`
  - `tests/RexKeypad.Core.Tests/Fixtures/snapshot-three-sessions.json`
  - `tests/RexKeypad.Core.Tests/RexCliTests.cs`
  - `tests/RexKeypad.Core.Tests/AgentSetTests.cs`
- **Approach:**
  1. The script returns `updated_at` for every record.
  2. The reader parses it as a time with offset; a missing or unparsable value becomes "no time" and never fails the read.
  3. `AgentSet.Collect` gives a `done` agent the id and time of its most recently updated `done` record (KTD6).
- **Patterns to follow:** `RexCli.Text` and `ToPane` for tolerant field reads.
- **Test scenarios:**
  - A reply with `updated_at` in a non-UTC offset parses to the right instant.
  - A record without `updated_at`, or with text that is not a time, still yields the pane with its state.
  - A pane with a root `done` record and a newer nested `done` record reports the nested one.
  - A `working` agent carries no `done` time.
- **Verification:** `RexCliTests` and `AgentSetTests` pass with the updated fixture.

### U4. Receipts mark agents seen

- **Goal:** A `done` agent with a receipt comes out of a snapshot as `idle`, alongside press marks.
- **Requirements:** R1, R2, R3, R4, R5, R6, R7
- **Dependencies:** U2, U3
- **Files:**
  - `src/RexKeypad.Core/SnapshotBuilder.cs`
  - `src/RexKeypad.Core/SeenAgents.cs`
  - `src/RexKeypad.Core/RexBackend.cs`
  - `tests/RexKeypad.Core.Tests/SnapshotBuilderTests.cs`
  - `tests/RexKeypad.Core.Tests/SeenAgentsTests.cs`
  - `tests/RexKeypad.Core.Tests/TestSupport.cs`
- **Approach:**
  1. `SnapshotBuilder` takes a receipts source, with a source that matches nothing as the default for existing tests.
  2. Before applying marks, `Build` asks `SeenAgents` which `done` agents are unmarked, passes them to the source, and marks the ones returned (KTD5).
  3. `RexBackend.CreateDefault` wires the file-backed source. Press marking is untouched (R2).
- **Patterns to follow:** the existing `seen.Apply` step in `SnapshotBuilder.Build`.
- **Test scenarios:**
  - Covers AE1. A `done` agent the source returns is listed as `idle` and sorts after a `working` agent.
  - Covers AE4. An agent seen by receipt that reports `working` and then `done` is `done` again, and the source is asked about it again.
  - An agent already marked by a press is not passed to the source.
  - A `blocked` agent is never passed to the source.
  - Covers AE5. With a source that matches nothing, a press mark still turns its agent `idle`.
  - Recent order does not change when an agent becomes seen by receipt.
  - A source that throws leaves the snapshot built and the error logged.
- **Verification:** `SnapshotBuilderTests`, `SeenAgentsTests` and `RexBackendTests` pass.

### U5. Documentation

- **Goal:** The docs describe both ways an agent becomes seen and the new file read.
- **Requirements:** R11
- **Dependencies:** U4
- **Files:**
  - `README.md`
  - `CLAUDE.md`
  - `CHANGELOG.md`
- **Approach:**
  1. README: the filled-green meaning, the sentence that says opening an agent in Rex itself does not count, the accepted limits (R7 and the two-second delay), and the Privacy section, which now names the one preferences file the plugin reads.
  2. `CLAUDE.md`: runtime flow step 3, the invariants "Seen is the plugin's, not Rex's" and "runs only the local `rex` command and `open`", the Rex facts list (receipt shape and matching), and the test rule about the preferences file.
  3. `CHANGELOG.md`: an Added entry under Unreleased.
- **Test expectation:** none -- documentation only.
- **Verification:** No text in the repo still says the plugin cannot see an agent opened in Rex itself.

---

## Verification Contract

| Check | Command or action | Proves |
|---|---|---|
| Unit tests | `CI=true dotnet test RexKeypad.slnx` | U1–U4 behaviour |
| Release build | `CI=true dotnet build RexKeypad.slnx -c Release` | The plugin project, which tests do not compile, builds with warnings as errors |
| Live file read | Run the reader against the real `~/Library/Preferences/com.superlogical.rex.plist` once, outside the test suite, and compare its receipt count with `plutil` | U1 on the real file, and the first stop condition |
| Device check | Install the build. Let an agent finish in a background tab and open it with the mouse; let one finish with Rex behind another app; press a `done` key with Remote Control off | AE1, AE2 and AE3 on the keypad |

The pre-code check the Product Contract asked for was observed on 2026-12-18: a pane that reported `done` while shown got receipts at 15:20:42Z and 15:23:59Z. The device check repeats it with Rex known to be in front.

---

## Definition of Done

- R1–R11 hold, and AE1–AE6 are covered by tests or the device check.
- Unit tests and the Release build pass with no warnings.
- The live file read matches `plutil`.
- The device check passes on the keypad, or is recorded as pending for the user.
- No code from abandoned approaches is left in the diff.
