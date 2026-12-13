# Rex Keypad for the Logitech MX Keypad

Live status of the coding agents and windows of every [Rex](https://www.superlogical.com/rex)
session on the MX Keypad. Press a key to bring Rex forward on that agent's pane.

The keypad is meant to be read while you work in another application: the keys
show the agents of all your Rex sessions as one list, whichever session Rex
happens to show.

This plugin is for **Rex**. It is the third of a family: the herdr **TUI** has
[herdr-logi-plugin](https://github.com/niklasberglund/herdr-logi-plugin) by
Niklas Berglund, and the Herdr desktop **app** has the Herdr App plugin. The
three have different names and key names, so you can install them side by
side. See [Acknowledgements](#acknowledgements) for what this one owes them.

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
| Green, filled | **done**: the agent finished and you have not opened it from the keypad yet |
| Green, outline | **idle**, or finished and already opened from the keypad |
| Dark grey, dotted | nothing in this slot |
| Dark red, dotted | **offline**: the Rex server cannot be reached |

### Finished agents you have opened

Rex keeps an agent `done` until its program reports something else; it does
not know whether you have read the result. So the plugin remembers each
finished agent you open with an Agent, Recent or Space key and shows it as
idle, until the agent reports a new status. When it finishes again, its key is
filled green again.

A press counts only when Rex went to the agent. With the Rex app closed or
Remote Control off, the key stays filled green. Opening an agent in Rex itself,
with the mouse or keyboard, does not count: the plugin cannot see it.

### Which panes get a key

An agent is any pane whose program reports a status to Rex, whichever program
it is. Claude Code does this on its own. A pane that reports nothing, such as
a plain shell, gets no Agent key; its window still gets a Space key.

- The order is blocked, done, working, idle. Agents with the same status keep
  their place in Rex: session order, then window order, then pane order.
- A finished agent you opened from the keypad sorts as idle, so pressing a
  green filled Agent key moves that agent down the list.
- A pane holding several status reports, such as an agent and a helper it
  started, shows the most urgent of them.
- A state this plugin does not know shows as idle.
- With more than nine agents, the tenth and later have no Agent key. The Recent
  keys still reach the ones that were active most recently.

The Recent keys move an agent up only when its status changes, never when you
focus it, so a key does not move under the press that focused it. Opening a
finished agent from the keypad shows it as idle; that does not count as a
change either.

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
- **Which finished agents you opened is kept in memory only.** Restarting the
  Plugin Service forgets it, and so does a poll that misses the agent, such as
  one where its session could not be read: its key is filled green again.

## Not yet verified live

These behaviours are built and covered by tests, but have not yet been checked
on a keypad against a running Rex:

- A status change reaching a key within two seconds, with another application
  in front.
- A press on an Agent key for an agent in a session Rex is not showing, with
  Remote Control on.
- The message Rex gives with Remote Control off. It was on while the plugin
  was written, so the refusal is recognised from the text Rex printed earlier.
- A second Rex app connected to the same server from another Mac: a press
  going to the Rex app on this Mac. Only one app was connected while the
  plugin was written.
- Rex installed after the plugin loaded: the keys coming back without
  restarting the Plugin Service.
- The Rex server stopped: every key reading `offline`, the server not being
  started again by the plugin, and a press opening Rex.
- The Rex app closed with the server running: keys keeping their status, and a
  press opening Rex.
- Loading next to the Herdr App plugin.
- A press on a finished agent turning its key to an outline on the next poll,
  and the key staying filled with Remote Control off.
- A Space press landing on its window's blocked or finished pane.

## Troubleshooting

| Symptom | Fix |
|---|---|
| Every key shows a dark red dotted ring | The Rex server is not running, or the `rex` command is not where the plugin looks for it. Open Rex. The log names the path it tried: `~/Library/Application Support/com.superlogical.rex/RexServer/Versions/Current/Rex Server.app/Contents/MacOS/rex`. |
| A press brings Rex forward but it stays on another session | Turn on **Remote Control** in Rex (Settings, General). |
| A press brings Rex forward and nothing else | The Rex app was closed when you pressed. Press again. |
| Keys are blank, or show a yellow warning mark, after an update | The Plugin Service is reloading the plugin, or still runs the earlier copy. Wait a few seconds. If they stay blank, restart the service: run `killall LogiPluginService`, then open `/Applications/Utilities/LogiPluginService.app` if it does not come back. |

Log: `~/Library/Application Support/Logi/LogiPluginService/Logs/plugin_logs/RexKeypad.log`

## Privacy

The plugin collects no data and has no network code. It runs the local `rex`
command to read and focus, and `open -b` to bring Rex to the front.

## Contributing

See [CLAUDE.md](CLAUDE.md) for building from source and how the plugin works.

## Acknowledgements

This plugin stands on two earlier ones.

- **[herdr-logi-plugin](https://github.com/niklasberglund/herdr-logi-plugin)
  by Niklas Berglund**, the plugin for the herdr TUI, is where the design
  comes from: a status ring per key, one key per slot, a board that polls and
  redraws only what changed, and the rule that Recent keys reorder on status
  changes and never on focus. The key rendering, the tile and board loop, the
  recent-agents rule, the icons and the build setup are carried over from it
  under its MIT license.
- **The Herdr App plugin** by Juan P. Dugo, built on Niklas Berglund's, is the
  code this repository started from. Its core was copied and cut down to what
  Rex needs.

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
