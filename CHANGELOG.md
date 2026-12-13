# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and versions follow
[Semantic Versioning](https://semver.org/).

## [0.1.0] - Unreleased

### Added

- First version: 27 keys for Rex in three groups, Spaces, Agents and Recent
  Agents, slots 1 to 9 each.
- Agent keys list the agents of every local Rex session as one list, blocked
  first, then done, working and idle. Any pane whose program reports a status
  to Rex is an agent.
- Recent Agent keys order the same agents by their latest status change.
- Space keys show every window of every session with its most urgent agent
  status.
- A press brings Rex forward, shows the target's session and window, and for
  an agent focuses its pane. Switching sessions needs Rex's Remote Control
  setting; without it a press still focuses inside the target's session.
- While the Rex server is stopped every key shows `offline`, and a press opens
  Rex. Polling never starts the server.
- Its own plugin name (`RexKeypad`) and key names (`rex_*`), so it loads next
  to the Herdr plugins. Key rendering, recency tracking and the poll loop are
  carried from the herdr TUI plugin (MIT).
