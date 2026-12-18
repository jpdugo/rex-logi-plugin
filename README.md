# Rex Keypad for the Logitech MX Keypad

Live status of the coding agents and windows of every [Rex](https://www.superlogical.com/rex)
session on the MX Keypad. Press a key to bring Rex forward on that agent's pane.

The keypad is meant to be read while you work in another application: the keys
show the agents of all your Rex sessions as one list, whichever session Rex
happens to show.

This plugin is for **Rex**. The herdr **TUI** has its own,
[herdr-logi-plugin](https://github.com/niklasberglund/herdr-logi-plugin) by
Niklas Berglund. The two have different names and key names, so you can
install them side by side. See [Acknowledgements](#acknowledgements) for what
this one owes it.

## Requirements

- macOS
- Rex with its server running locally. Tested with Rex 1.0.1 (API revision 31);
  Rex does not promise a stable API.
- Logi Options+ with Logi Plugin Service 6.4 or newer
- Logitech MX Keypad (or Loupedeck)

## Install

1. Download `RexKeypad_<version>.lplug4` from the
   [latest release](https://github.com/jpdugo/rex-logi-plugin/releases/latest).
2. Double-click it. Logi Options+ installs the plugin.
3. In Rex, open **Settings, General** and turn on **Remote Control**. Rex only
   lets another program switch the session it shows while this is on. See
   [With Remote Control off](#with-remote-control-off) for what happens without it.
4. In Options+, select the MX Keypad, open **All actions**, and drag
   **Rex Keypad** actions onto keys. You do this once.

The plugin needs no macOS permission prompt.

Until the first release is published, build the package from source: see
[CLAUDE.md](CLAUDE.md) for the commands.

## Keys

There are 27 keys in three groups, slots 1 to 9 in each.

| Group | Shows | Press |
|---|---|---|
| Spaces (1–9) | The Nth window, counting every session in Rex's session order and then window order, with the most urgent status among its agents | Brings Rex forward on the window's agent that needs you: its first blocked agent, or else its first finished agent you have not opened yet. With neither, shows the window. |
| Agents (1–9) | The Nth agent of all sessions, most urgent first | Brings Rex forward, shows the agent's session and window, and focuses its pane. |
| Recent Agents (1–9) | The same agents, the one whose status changed last first | The same as an Agent key. |

A slot with nothing in it shows its name, such as `Agent 7`, and does nothing
when pressed.

| Ring | Status |
|---|---|
| Red, filled | **blocked**: the agent is waiting for you, or ended in an error |
| Amber, filled | **working** |
| Green, filled | **done**: the agent finished and you have not looked at it yet |
| Green, outline | **idle**, or finished and already looked at |
| Dark grey, dotted | nothing in this slot |
| Dark red, dotted | **offline**: the Rex server cannot be reached |

### Finished agents you have looked at

Rex keeps an agent `done` until its program reports something else. So the
plugin works out which finished agents you have already looked at and shows
them as idle, until the agent reports a new status. When it finishes again,
its key is filled green again. An agent counts as looked at in two ways:

- **You opened it with an Agent, Recent or Space key.** The press counts only
  when Rex went to the agent. With the Rex app closed or Remote Control off,
  the key stays filled green.
- **You had it on screen in the Rex app**, however you got there: the mouse,
  the keyboard, or because it finished while you were watching it. Rex has to
  be the front app; a pane that is showing behind another app does not count
  until you come back to Rex. The key can take a few seconds to follow: Rex
  hands its record to macOS, which writes it to the preferences file a little
  later, and the plugin only sees it once it is in the file.

The second way reads the Rex app's own record of what you have seen, in its
preferences file. Rex makes no promise about that record. If a Rex update
moves or changes it, agents you open in Rex itself stay filled green until you
press their key, and the log says once what was missing.

### Which panes get a key

An agent is any pane whose program reports a status to Rex, whichever program
it is. Claude Code does this on its own. A pane that reports nothing, such as
a plain shell, gets no Agent key; its window still gets a Space key.

- The order is blocked, done, working, idle. Agents with the same status keep
  their place in Rex: session order, then window order, then pane order.
- A finished agent you have looked at sorts as idle, so pressing a green
  filled Agent key, or opening that agent in Rex, moves it down the list.
- A pane holding several status reports, such as an agent and a helper it
  started, shows the most urgent of them.
- A state this plugin does not know shows as idle.
- With more than nine agents, the tenth and later have no Agent key. The Recent
  keys still reach the ones that were active most recently.

The Recent keys move an agent up only when its status changes, never when you
focus it, so a key does not move under the press that focused it. Looking at
a finished agent shows it as idle; that does not count as a change either.

### Labels

An Agent key is labelled with its terminal's title (Claude Code sets it to the
conversation's topic), with the pane's label when the title is empty, and with
the session's name when the pane only has the default `shell` label. A Space
key is labelled with its window's label, or with its session's name when the
window only has the label Rex generated for it.

### When Rex is not running

- **The Rex server is stopped.** Every key shows `offline`. A press on any key,
  empty ones included, opens Rex. The plugin never starts the server on its own.
- **The server runs but the Rex app is closed.** The keys keep showing status.
  A press opens Rex without navigating; press again once Rex is open.

### With Remote Control off

A press still brings Rex forward and focuses its target inside the target's own
session, but Rex keeps showing the session it was showing. So the keys reach
only agents in that session, and a finished agent you press stays filled green.
The log says once why Rex did not switch.

## Accepted limits

- **Local sessions only.** Sessions on remote hosts are not shown.
- **Any program that reports a status takes an Agent key**, agent or not. Such
  programs are idle most of the time and sort last.
- **A press that opens a closed Rex app does not navigate.** The next press does.
- **Several Rex apps connected to one server**, such as a paired device: a
  press goes to the Rex app on this Mac.
- **A key acts on what the last poll saw**, up to a second ago. If the pane or
  window closed in the meantime, the press does nothing and is logged.
- **Which finished agents you opened from the keypad is kept in memory only.**
  Restarting the Plugin Service forgets it, and so does a poll that misses the
  agent, such as one where its session could not be read: its key is filled
  green again, unless Rex's own record says you had it on screen.
- **Seeing an agent in Rex depends on Rex's preferences file**, which Rex may
  change in any update. See [Finished agents you have looked at](#finished-agents-you-have-looked-at).

## Not yet verified live

This behaviour is built and covered by tests, but has not yet been checked on
a keypad against a running Rex:

- A second Rex app connected to the same server from another Mac: a press
  going to the Rex app on this Mac. Only one app was connected while the
  plugin was written.
- A key turning to a green outline after you look at its agent in Rex without
  pressing it. Rex's record was measured live and the plugin reads it
  correctly, but the key itself has not been watched doing it.

## Troubleshooting

| Symptom | Fix |
|---|---|
| Every key shows a dark red dotted ring | The Rex server is not running, or the `rex` command is not where the plugin looks for it. Open Rex. The log names the path it tried: `~/Library/Application Support/com.superlogical.rex/RexServer/Versions/Current/Rex Server.app/Contents/MacOS/rex`. |
| A press brings Rex forward but it stays on another session | Turn on **Remote Control** in Rex (Settings, General). |
| A press brings Rex forward and nothing else | The Rex app was closed when you pressed. Press again. |
| A finished agent you opened in Rex with the mouse stays filled green | Rex must be the front app while the pane is showing. If it still stays green, a Rex update may have changed its record of seen statuses: the log says so once. Pressing the key still works. |
| Keys are blank, or show a yellow warning mark, after an update | The Plugin Service is reloading the plugin, or still runs the earlier copy. Wait a few seconds. If they stay blank, restart the service: run `killall LogiPluginService`, then open `/Applications/Utilities/LogiPluginService.app` if it does not come back. |

Log: `~/Library/Application Support/Logi/LogiPluginService/Logs/plugin_logs/RexKeypad.log`

## Privacy

The plugin collects no data and has no network code. It runs the local `rex`
command to read and focus, and `open -b` to bring Rex to the front. It reads
one file, the Rex app's preferences
(`~/Library/Preferences/com.superlogical.rex.plist`), and from it only the
list of statuses you have seen: a pane id, a record id and a time each. It
keeps none of it and writes nothing there.

## Contributing

See [CLAUDE.md](CLAUDE.md) for building from source and how the plugin works.

## Acknowledgements

This plugin stands on
**[herdr-logi-plugin](https://github.com/niklasberglund/herdr-logi-plugin) by
Niklas Berglund**, the plugin for the herdr TUI. The design comes from it: a
status ring per key, one key per slot, a board that polls and redraws only
what changed, and the rule that Recent keys reorder on status changes and
never on focus. The key rendering, the tile and board loop, the recent-agents
rule, the icons and the build setup are carried over from it under its MIT
license.

What is new here is everything that talks to Rex: the single read per poll,
the agent list across sessions, and the two-step press.

[Rex](https://www.superlogical.com/rex) is made by Superlogical. The plugin
uses only Rex's own `rex` command and ships no Rex code.

The plugin is built with Logitech's Logi Actions SDK (`LogiPluginApi`).

## License

[MIT](LICENSE). `LICENSE` keeps the copyright line of Niklas Berglund for the
parts carried from the herdr TUI plugin, next to the line for the work added
since. Logitech, Logi and MX Keypad are trademarks of Logitech International
S.A. Rex is a product of Superlogical. This is an independent project, not
affiliated with or endorsed by Logitech, Superlogical or the Herdr project.
