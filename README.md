# FFXIV 1.0 Server Panel

A Windows control panel for a Project Meteor (FINAL FANTASY XIV 1.0) private server. It starts and stops the Lobby, World and Map servers, shows all three logs live in one window, and handles the routine steps after you rebuild the server.

## Requirements

- Windows 10 or 11 with .NET Framework 4.7.2 or later (already installed on current Windows).
- A Project Meteor server checkout that you have built: a folder containing `Lobby Server`, `World Server`, `Map Server` and `Data`.
- MySQL with the server's database, for example through WAMP.
- Optional: the FFXIV 1.0 client installed. The panel uses its icon and watches it for crashes.

## Install

### Option 1: download a release

1. Download `ServerPanel-<version>.zip` from the Releases page and unzip it anywhere, for example `C:\Tools\ServerPanel`.
2. Run `ServerPanel.exe`. If Windows SmartScreen warns about an unknown publisher, choose **More info** and then **Run anyway**.

### Option 2: build it yourself

No Visual Studio is needed:

```
build.bat
```

This creates `bin\ServerPanel.exe`. You can also open `ServerPanel.csproj` in Visual Studio.

## First run

1. **Server folder:** the panel looks for the server checkout in its own folder, its parent folders and the folders beside them. If it finds one, it asks you to confirm it; with several, it suggests the one built most recently. Otherwise it asks you to choose the folder. To change it later, use **More > Change server folder...**.
2. **Settings:** open **Settings** and check:
   - `BuildConfiguration` (`Debug` or `Release`, whichever you build);
   - the MySQL host and port;
   - the phpMyAdmin address.
3. **Shortcuts (optional):** **More > Create desktop and Start menu shortcuts**.

Settings are saved next to the exe in `ServerPanel.settings.xml`. Marker notes go to a `notes` folder next to the exe unless `NotesFolder` is set.

## The icon

The panel uses the FFXIV 1.0 client's icon, but it never includes that icon itself, because the icon belongs to Square Enix. It reads the icon from your own installed `ffxivgame.exe`.

- **At run time,** the window and tray use the game's icon when the panel can find the client. It checks `GameClientPath` in Settings, then a running client, then installed programs, then the usual install folders. Once the client has been seen running, its path is remembered.
- **When you build with `build.bat`,** the icon is also built into the exe, so Explorer and the taskbar show it. `build.bat` finds the client the same way, or you can name it: `build.bat "C:\...\FINAL FANTASY XIV\ffxivgame.exe"`. The extracted copy goes to `assets\icon.ico`, which is never committed.
- **Shortcuts made from the panel** use the game's icon even when the exe has no icon built in.

## Features

### Servers

- **Status cards:** each server shows its state, PID, uptime, CPU, RAM, whether its port is listening, and errors logged since start.
- **Start All:** checks MySQL is reachable, starts Lobby and Map, waits for the Map Server's port, then starts World. The World Server needs the Map Server already listening when it starts.
- **Stop All:** stops World, then Map, then Lobby, with a warning if the game client is running.
- **Each server** has its own Start, Stop and Restart buttons.
- **Servers started elsewhere** (from Visual Studio or Explorer) are found and attached to automatically.
- **Problems it flags:**
  - **Startup failure:** a server waiting at "Press any key to continue" after a startup error.
  - **Crash:** an exit you didn't request from the panel, shown with a tray notification. Optional auto-restart is limited to 3 restarts in 5 minutes.
  - **Restart needed:** shown when the server's exe was rebuilt after it started.
- **Console windows** start minimized by default. Change this in Settings: Minimized, Normal or Hidden.
- **Stopping a server** closes its console window, the same as clicking its X. A server still running after 3 seconds is killed.

### Logs

- **Views:** one merged view of all servers, a tab for each server, and an Errors tab with an unread count.
- **Grouping:** packet hex dumps, stack traces and `===Event START===` blocks each show as one entry. Select an entry to see its full text.
- **Filters:**
  - minimum level;
  - text search (Ctrl+F; Esc clears);
  - toggles for packet dumps, the pathfinding counter, and "Could not find script for actor" lines.
- **Auto-scroll and Pause.**
- **Copy and save:** copy selected rows, copy everything since the last marker, or save the view to a file.
- **Markers:** type what you're about to test in the Marker box and press Enter (Ctrl+M focuses the box). The marker shows in every view and is added to the day's notes file. "Copy since marker" then copies the log of just that test.
- **Day rollover:** the panel follows the servers' daily log folders across midnight.

### After a rebuild

A rebuild resets each server's `NLog.config` to Info and can leave the Map Server's build folder with old scripts.

- **Log level:** each server shows its file log level, with a Set Debug / Set Info button. The button edits only the logger line and keeps the file's encoding and line endings. The change applies live when the config has `autoReload`.
- **Script sync:** compares `Data\scripts` with the Map Server's build copy. **Sync now** copies changed and missing files and never deletes anything.
- **Before the Map Server starts,** the panel offers both fixes (`CheckBeforeMapStart`).
- **When a new Map Server build appears,** the panel posts a notice. With `AutoFixAfterBuild` on, it applies both fixes by itself.

### Other

- **Player activity:** logins, plus lobby character create, delete and select.
- **Game client watch:** shows whether the client is running. When it closes, the panel checks the Windows Application log and reports a crash with its time and fault offset.
- **Status bar:** MySQL, game client and script sync.
- **Toolbar buttons:** phpMyAdmin, the server folder, today's notes, and Settings.
- **Window:** minimizes to the tray and remembers its size and position. Only one copy of the panel runs at a time.

## Troubleshooting

- **A card says the server is running as administrator.** It was started elevated (for example from Visual Studio run as administrator), so the panel can't watch or stop it. Close it and start it from the panel, or run the panel as administrator too.
- **A card says Crashed while the server's window is still open.** The Map Server logged an unhandled exception (the FATAL entry in its log) and its console is waiting for Enter. Use Restart.
- **Startup failed.** The server stopped at a startup error, usually the database: check that MySQL is running and check the server's `.ini` settings, then Stop and Start.
- **World Server logs "Failed to connect".** It started before the Map Server was listening. Use Start All, or restart World once Map is running.
- **No logs appear.** Check the server folder (**More > Change server folder...**) and `BuildConfiguration` in Settings. The panel reads `<server>\bin\<BuildConfiguration>\logs\`.

## Changes

Current version: 1.0.3 (14 December 2026). Every version's changes are in `CHANGELOG.md`.

## Known issues

- **Servers started as administrator can't be watched or stopped** by a panel that is not itself running as administrator (Windows does not allow it). The card says so; this is a limit, not a bug.
- **A Visual Studio rebuild resets each server's NLog level to Info and leaves the build folder's scripts out of date.** The panel notices and offers the fix (Maintenance box, **Sync now**), but it has to be clicked after every rebuild.
- **Release builds have no game icon.** The icon is extracted from the player's own `ffxivgame.exe` at build time and is never distributed.
- **The panel checks only one thing in the server's config files.** It warns when `public_address` is set only in the Lobby Server's build folder (a rebuild erases it there; set it in `Data\lobby_config.ini`, see the server's setup guide). Nothing else in the config files is checked.

No open bugs are known in the panel itself as of 14 December 2026. The two warnings added in 1.0.3 compile and pass the self-test but have not been watched through a real rebuild yet.

## Command line

| Command | What it does |
|---|---|
| `ServerPanel.exe --selftest [report.txt]` | Parses today's logs without opening a window and reports entry counts, recent errors, log levels, script sync, ports, processes and the last client crash. Also simulates a midnight log rollover and an NLog level change on a temporary copy. |
| `ServerPanel.exe --smoke [report.txt]` | Opens the window for a few seconds, then writes a report and a screenshot. |
| `ServerPanel.exe --extract-icon out.ico [ffxivgame.exe]` | Writes the game client's icon to `out.ico`. `build.bat` uses this. |

## Making a release

1. Change the version in `src\AssemblyInfo.cs`.
2. Run `release.bat`. It builds `dist\ServerPanel-<version>.zip` containing `ServerPanel.exe`, `README.md` and `LICENSE`. The release exe is built without the game icon.
3. Attach the zip to a GitHub release. `dist\` isn't committed.

## Licence

MIT. See `LICENSE`. FINAL FANTASY is a registered trademark of Square Enix Holdings Co., Ltd. This project isn't affiliated with Square Enix.
