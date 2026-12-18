# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and versions follow
[Semantic Versioning](https://semver.org/).

## [0.2.0] - 2026-12-18

### Added

- A finished agent you look at in the Rex app, with the mouse, the keyboard or
  because it finished in front of you, now turns to a green outline like one
  opened from the keypad. The plugin reads the Rex app's own record of seen
  statuses from its preferences file. If Rex changes that record, only key
  presses mark agents and the log says so once.

## [0.1.0] - 2026-12-13

### Added

- First version: 27 keys for Rex in three groups, Spaces, Agents and Recent
  Agents, slots 1 to 9 each.
- Agent keys list the agents of every local Rex session as one list, blocked
  first, then done, working and idle. Any pane whose program reports a status
  to Rex is an agent.
- Recent Agent keys order the same agents by their latest status change.
- Space keys show every window of every session with its most urgent agent
  status. A press goes to the window's blocked agent, or else to a finished
  agent not yet opened, and shows the window when none needs you.
- A finished agent opened from the keypad shows and sorts as idle until it
  reports a new status, since Rex keeps it `done` until then. Only presses Rex
  accepted count, and the plugin keeps this in memory only.
- A press brings Rex forward, shows the target's session and window, and for
  an agent focuses its pane. Switching sessions needs Rex's Remote Control
  setting; without it a press still focuses inside the target's session.
- While the Rex server is stopped every key shows `offline`, and a press opens
  Rex. Polling never starts the server.
- Its own plugin name (`RexKeypad`) and key names (`rex_*`), so it loads next
  to the Herdr plugins. Key rendering, recency tracking and the poll loop are
  carried from the herdr TUI plugin (MIT).

### Security

- The release workflow builds and tests with a read-only token; only a
  separate publish job, which runs no project code, can create the release.
- Checkouts in CI and release no longer keep the token in `.git/config`.
- GitHub Actions are pinned by commit SHA, and Dependabot proposes updates
  for actions and NuGet packages.
- Every project commits a NuGet `packages.lock.json`, and CI and release
  restore in locked mode, so a dependency that resolves to a different
  version or content hash fails the build.
- Releases run one at a time, and Dependabot waits 7 days before proposing a
  new version and groups NuGet updates into one PR.
- `global.json` pins the .NET SDK that CI and release install, and CI
  installs LogiPluginTool only after checking the package's SHA-512.
- Once the repository is public, every release carries a signed build
  provenance attestation; check a download with
  `gh attestation verify RexKeypad_X.Y.Z.lplug4 -R jpdugo/rex-logi-plugin`.
