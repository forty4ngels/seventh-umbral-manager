<p align="center"><img src="docs/banner.png" alt="Zodiark Manager" width="100%"></p>

# Zodiark Manager

**One window to start, stop and watch the three servers of a FINAL FANTASY XIV 1.0 private server.**

Part of the FFXIV 1.0 restoration project: Zodiark Server (private for now) · [Zodiark Launcher](https://github.com/forty4ngels/zodiark-launcher) · **Zodiark Manager**

> [!NOTE]
> Until version 1.1.1 this program was called FFXIV 1.0 Server Panel. It was renamed to avoid a conflict with [SeventhUmbral](https://github.com/jpd002/SeventhUmbral), an earlier FFXIV 1.23b server emulator whose name the project's repositories used to share. [Updating](#updating-from-ffxiv-10-server-panel) keeps your settings.

**At a glance**

- **What it is:** A Windows control panel for a Project Meteor server: Start All / Stop All in the right order, live logs, crash alerts, and the routine fixes after a rebuild.
- **Who it's for:** Whoever runs the server on their PC. Players don't need it.
- **Start here:** [Install](#install), then [First run](#first-run).
- **Version:** 1.2.0 (not released yet; the newest release on the [Releases page](https://github.com/forty4ngels/zodiark-manager/releases) is 1.1.1, under the old name). See [Changes](#changes).
- **Requirements:** Windows 10 or 11, a built server checkout, MySQL ([details](#requirements)).
- **Licence:** [MIT](#licence)

## Contents

- [What it does](#what-it-does)
- [Requirements](#requirements)
- [Install](#install)
- [First run](#first-run)
- [The icon](#the-icon)
- [The look](#the-look)
- [Features](#features)
- [Troubleshooting](#troubleshooting)
- [Command line](#command-line)
- [Making a release](#making-a-release)
- [Changes](#changes)
- [Known issues](#known-issues)
- [Licence](#licence)

## What it does

Zodiark Manager (called "the panel" below) starts and stops the Lobby, World and Map servers, shows all three logs live in one window, and handles the routine steps after you rebuild the server.

The project aims to match the original game at patch 1.23b as closely as possible. What doesn't match it yet is listed in the server's own repository, which is private for now. The panel also works with your own checkout of [Project Meteor](https://bitbucket.org/Ioncannon/project-meteor-server), the server this project builds on; the few parts that need a newer server say so.

## Requirements

- Windows 10 or 11 with .NET Framework 4.7.2 or later (already installed on current Windows).
- A Project Meteor server checkout that you have built: a folder containing `Lobby Server`, `World Server`, `Map Server` and `Data`.
- MySQL with the server's database, for example through WAMP.
- Optional: the FFXIV 1.0 client installed. The panel uses its icon and watches it for crashes.

## Install

### Option 1: download a release

1. Download `ZodiarkManager-<version>.zip` from the [Releases page](https://github.com/forty4ngels/zodiark-manager/releases) and unzip it anywhere, for example `C:\Tools\ZodiarkManager`.
2. Run `ZodiarkManager.exe`. If Windows SmartScreen warns about an unknown publisher, choose **More info** and then **Run anyway**.

### Option 2: run the installer

Run `ZodiarkManagerSetup-<version>.exe` from the [Releases page](https://github.com/forty4ngels/zodiark-manager/releases). It adds a Start Menu shortcut and an uninstaller; see [The installer](#the-installer) below. If Windows SmartScreen warns about an unknown publisher, choose **More info** and then **Run anyway**.

### Option 3: build it yourself

No Visual Studio is needed:

```powershell
.\build.bat
```

This creates `bin\ZodiarkManager.exe`. You can also open `ZodiarkManager.csproj` in Visual Studio.

If [Inno Setup 6](https://jrsoftware.org/isinfo.php) is installed (free; `winget install JRSoftware.InnoSetup`), `build.bat` also builds the installer, `dist\ZodiarkManagerSetup-<version>.exe`, from `installer\ZodiarkManager.iss`. For it, the panel draws its own icon and the installer's pictures into `obj\`, and a second copy of the panel is built with that icon in `obj\installer\`. The game's icon never goes into the installer. Without Inno Setup the installer step is skipped and the panel is built as usual.

### The installer

`ZodiarkManagerSetup-<version>.exe` installs the panel for your Windows user only, into `%LOCALAPPDATA%\Programs\Zodiark Manager`, without an administrator prompt. It is per-user only because the panel keeps its settings and marker notes next to its exe, and a Program Files folder can't be written to. It adds a Start Menu shortcut called "Zodiark Manager", optionally a desktop shortcut, and an entry under **Settings > Apps** to uninstall it. Running a newer installer updates the installation in place. If the panel is open, setup offers to close it; the servers keep running.

The installer's shortcuts are named "Zodiark Manager" so they never replace the "Zodiark Manager (own copy)" shortcuts made from the panel's **More** menu, which may point at a copy you built yourself.

Uninstalling removes the panel and its shortcuts. Your settings (`ZodiarkManager.settings.xml`) and marker notes (`notes\`) stay in the install folder, so a reinstall remembers them; delete the folder by hand to remove them too.

On first start an installed panel usually finds no server checkout near it, so it asks you to choose the server folder.

### Updating from FFXIV 1.0 Server Panel

- **Installed version (1.1.0 or 1.1.1):** run the new installer. It updates the panel in the folder it is already in (the folder keeps its old name), removes `ServerPanel.exe` and the old shortcuts, and adds the new ones. A shortcut pinned to the taskbar has to be pinned again.
- **Zip:** unzip the new version into the folder of the old one, then delete `ServerPanel.exe` before you start `ZodiarkManager.exe`. In a new folder it starts without your settings; copy `ServerPanel.settings.xml` and `notes\` there first to keep them.
- **Your own build:** run `build.bat` again. `bin\ServerPanel.exe` stays there until you delete it.

On its first start the panel copies `ServerPanel.settings.xml` to `ZodiarkManager.settings.xml`; the old file stays as it was. If `ServerPanel.exe` is gone, "FFXIV Server Panel" shortcuts that pointed at it are replaced as well. The old and the new version can't run at the same time.

## First run

1. **Server folder:** the panel looks for the server checkout in its own folder, its parent folders and the folders beside them. If it finds one, it asks you to confirm it; with several, it suggests the one built most recently. Otherwise it asks you to choose the folder. To change it later, use **More > Change server folder...**.
2. **Settings:** open **Settings** and check:
   - `BuildConfiguration` (`Debug` or `Release`, whichever you build);
   - the MySQL host and port;
   - the phpMyAdmin address.
3. **Shortcuts (optional):** **More > Create desktop and Start menu shortcuts**.

Settings are saved next to the exe in `ZodiarkManager.settings.xml`. Marker notes go to a `notes` folder next to the exe unless `NotesFolder` is set.

## The icon

The panel uses the FFXIV 1.0 client's icon, but it never includes that icon itself, because the icon belongs to Square Enix. It reads the icon from your own installed `ffxivgame.exe`.

- **At run time,** the window and tray use the game's icon when the panel can find the client. It checks `GameClientPath` in Settings, then a running client, then installed programs, then the usual install folders. Once the client has been seen running, its path is remembered.
- **When you build with `build.bat`,** the icon is also built into the exe, so Explorer and the taskbar show it. `build.bat` finds the client the same way, or you can name it: `build.bat "C:\...\FINAL FANTASY XIV\ffxivgame.exe"`. This is done only when `assets\icon.ico` doesn't exist yet; delete that file to take the icon again. The extracted copy goes to `assets\icon.ico`, which is never committed.
- **Shortcuts made from the panel** use the game's icon even when the exe has no icon built in.
- **The installer and the copy it installs** use the panel's own icon instead: the red moon on a dark rounded square with a gold rim and three gold lights, drawn by the panel during the build, like Zodiark Launcher's. The installed panel's window still switches to the game's icon once it finds the client. From 1.1.0, any build that has neither icon (a release zip on a PC without the game) shows this drawn icon in its window instead of the blank Windows one.

## The look

The banner at the top of this README (`docs\banner.png`) is drawn by the panel too, from the same artwork: run `ZodiarkManager.exe --makebanner docs\banner.png` to draw it again after a change to the colours, the icon or the wordmark. It's the one picture kept in the repository; it uses the panel's own icon, never the game's.

From 1.1.0 the panel uses the same dark look as Zodiark Launcher (then called Calamity Launcher), the project's client launcher, so the two read as one set:

- dark navy windows with gold accents, and a dark title bar on Windows 10 (version 2004 or later) and Windows 11;
- a slim banner across the top: a night sky with the red moon and a falling star, the "Zodiark Manager" wordmark with a 1.0 badge, and a light for each server (green running, gold starting or stopping, amber not listening, red crashed, grey stopped);
- a gold **Start All** button, the one gold button in the window; every other button has the same rounded shape, soft highlight and inner rim in dark slate, lighter under the mouse and darker when pressed (the Save button in Settings has a gold edge);
- the server and Maintenance boxes as dark cards with serif gold titles;
- log views with a dark background, colours chosen to read on it, drawn tabs (an Errors tab with unread errors shows in red), and dark scroll bars on Windows 10 (version 1809 or later) and Windows 11.

All of it is drawn in code. Nothing comes from the game except the window icon, which is still read from your own `ffxivgame.exe` (see [The icon](#the-icon)).

## Features

### Servers

- **Status cards:** each server shows its state, PID, uptime, CPU, RAM, whether its port is listening, and errors logged since start.
- **Start All:** checks MySQL is reachable, starts Lobby and Map, waits for the Map Server's port, then starts World. The World Server connects to the Map Server when it starts.
- **Stop All:** stops World, then Map, then Lobby, with a warning if the game client is running.
- **Restart All:** stops all three servers, then does the same as Start All.
- **Each server** has its own Start, Stop and Restart buttons.
- **Servers started elsewhere** (from Visual Studio or Explorer) are found and attached to automatically.
- **Problems it flags:**
  - **Startup failure:** a server waiting at "Press any key to continue" after a startup error.
  - **Crash:** an exit you didn't request from the panel, shown with a tray notification. Optional auto-restart is limited to 3 restarts in 5 minutes.
  - **Restart needed:** shown when the server's exe was rebuilt after it started.
  - **Rebuild needed:** shown when a server's source code is newer than its exe.
  - **`public_address` at risk:** shown on the Lobby card when it is set only in the build folder, where a rebuild erases it. The original Project Meteor doesn't have this setting, so the warning never shows there.
- **Console windows** start minimized by default. Change this in Settings: Minimized, Normal or Hidden. Since 1.1.1 the console opens without taking the focus in every mode, so servers can start and stop in the background while a game or another program is in front. If your server has a `quiet_start` setting (the original Project Meteor doesn't), it also minimizes its own console as it starts, so Normal ends up minimized too; set `quiet_start=false` in the `[Console]` section of its config file to keep the console at normal size.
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

A rebuild puts back each server's own `NLog.config`, with the log level it has in the source code (Info in this project's server, Trace in the original Project Meteor), and can leave the Map Server's build folder with old scripts.

- **Log level:** each server shows its file log level, with a Set Debug / Set Info button. The button edits only the logger line and keeps the file's encoding and line endings. The change applies live when the config has `autoReload`.
- **Script sync:** compares `Data\scripts` with the Map Server's build copy. **Sync now** copies changed and missing files and never deletes anything.
- **Before the Map Server starts,** the panel offers both fixes (`CheckBeforeMapStart`).
- **When a new Map Server build appears,** the panel posts a notice. With `AutoFixAfterBuild` on, it applies both fixes by itself.

### Other

- **Player activity:** logins, plus lobby character create, delete and select.
- **Game client watch:** shows whether the client is running. When it closes, the panel checks the Windows Application log and reports a crash with its time and fault offset.
- **Status bar:** MySQL, game client and script sync.
- **Command bar buttons** (right side): phpMyAdmin, the server folder, today's notes, Settings, and **More** (change the server folder, create shortcuts, the panel's folder, About).
- **Window:** minimizes to the tray and remembers its size and position. Only one copy of the panel runs at a time.

## Troubleshooting

- **A card says the server is running as administrator.** It was started elevated (for example from Visual Studio run as administrator), so the panel can't watch or stop it. Close it and start it from the panel, or run the panel as administrator too.
- **A card says Crashed while the server's window is still open.** The Map Server logged an unhandled exception (the FATAL entry in its log) and its console is waiting for Enter. Use Restart.
- **Startup failed.** The server stopped at a startup error, usually the database: check that MySQL is running and check the server's `.ini` settings, then Stop and Start.
- **World Server logs "Failed to connect".** It started before the Map Server was listening. It tries again by itself when it has something to send there, for example when a player logs in. If that doesn't help, restart World once Map is running. **Start All** avoids this.
- **No logs appear.** Check the server folder (**More > Change server folder...**) and `BuildConfiguration` in Settings. The panel reads `<server>\bin\<BuildConfiguration>\logs\`.

## Command line

| Command | What it does |
|---|---|
| `ZodiarkManager.exe --selftest [report.txt]` | Parses today's logs without opening a window and reports entry counts, recent errors, log levels, script sync, ports, processes and the last client crash. Also simulates a midnight log rollover and an NLog level change on a temporary copy. |
| `ZodiarkManager.exe --smoke [report.txt]` | Opens the window for a few seconds, then writes a report and a screenshot. |
| `ZodiarkManager.exe --extract-icon out.ico [ffxivgame.exe]` | Writes the game client's icon to `out.ico`. `build.bat` uses this. |
| `ZodiarkManager.exe --makeart <folder>` | Writes the panel's own drawn icon and the installer's pictures. `build.bat` uses this. |
| `ZodiarkManager.exe --makebanner <file>` | Draws the README banner (`docs\banner.png`). Since 1.1.1. |

## Making a release

1. Change the version in `src\AssemblyInfo.cs`.
2. Run `release.bat`. It builds `dist\ZodiarkManager-<version>.zip` containing `ZodiarkManager.exe`, `README.md`, `CHANGELOG.md`, `LICENSE` and `docs\banner.png`. The release exe is built without the game icon.
3. Run `build.bat` with Inno Setup 6 installed to build `dist\ZodiarkManagerSetup-<version>.exe` (see [The installer](#the-installer)).
4. Tag the release commit `v<version>` (for example `v1.2.0`), the same scheme as Zodiark Launcher; every version from `v1.0.0` is tagged. Push the tag.
5. Make a GitHub release on that tag, attach the zip and the installer, and put their SHA-256 values in the notes. `dist\` isn't committed.

## Changes

Current version: 1.2.0 (not released yet). Every version's changes are in [`CHANGELOG.md`](CHANGELOG.md).

New in 1.2.0:
- The new name, Zodiark Manager, in the window, the tray, the installer, the shortcuts and the file names. Starting, stopping and watching the servers work as before.
- Updating over 1.1.0 or 1.1.1 keeps the settings and replaces the old program file and shortcuts (see [Updating](#updating-from-ffxiv-10-server-panel)).

1.1.1 (24 December 2026): server consoles open without taking the focus. 1.1.0 (17 December 2026): the new look (see [The look](#the-look)) and the installer (see [The installer](#the-installer)).

## Known issues

> [!NOTE]
> **In short:** Windows may warn about the unsigned installer, a few parts stay light-coloured, and a Visual Studio rebuild resets the log levels and leaves old scripts in place until the panel's fix is used.

- **The installer is not code-signed,** so Windows SmartScreen may warn about an unknown publisher when you run it. Choose **More info** and then **Run anyway**. Only a code-signing certificate removes this warning.
- **Some parts stay in the light Windows style:** message boxes, tooltips, the folder and file pickers, and the drop-down list of the Level box. On Windows 10 before version 2004 the title bar stays light too, and before version 1809 the scroll bars do.
- **Servers started as administrator can't be watched or stopped** by a panel that is not itself running as administrator (Windows does not allow it). The card says so; this is a limit, not a bug.
- **A Visual Studio rebuild resets each server's NLog level and leaves the build folder's scripts out of date.** The panel notices. For the Map Server it offers both fixes before the next start (`CheckBeforeMapStart`), or applies them by itself when `AutoFixAfterBuild` is on (off by default; the panel must be open during the rebuild). The log levels of the Lobby and World Servers have to be set back by hand in the Maintenance box.
- **The notice about a new Map Server build expects the log level Debug.** With Trace, the original Project Meteor's level, it suggests a fix that isn't needed, and `AutoFixAfterBuild` lowers the level to Debug.
- **Release builds have no game icon.** The icon is extracted from the player's own `ffxivgame.exe` at build time and is never distributed.
- **The panel checks only one thing in the server's config files.** It warns when `public_address` is set only in the Lobby Server's build folder (a rebuild erases it there; set it in `Data\lobby_config.ini`). Nothing else in the config files is checked.
- **The stale-build check uses file times only.** It compares each exe with the newest `.cs` file of that server and of `Common Class Lib`. A checkout, merge or branch switch that rewrites `.cs` files flags the build as stale even when the code didn't change. Changes to other files (`.csproj`, `.bat`, scripts) are not counted.

Apart from these, no open bugs are known in the panel itself as of 24 December 2026. 1.2.0 was tested that day with stand-in programs in place of the servers: updating over 1.1.0 and 1.1.1, Start All, Stop All, and picking up servers that were already running. It has not yet been tested with real servers, or with a game in front while they start. 1.1.1 was tested the same day beside a checkout of the original Project Meteor code: it found the checkout on first start, opened, and read its log levels and scripts; with no checkout nearby it asked for the folder. No servers were started in that test, so starting and stopping real servers was last tested with 1.1.0. A fuller check of 1.1.0 on 20 December, against this project's server build: it builds with no warnings and passes its self-test. With MySQL stopped, **Start All** warned that the database was not reachable before starting anything. With MySQL running, all three servers were listening within 7 seconds, and **Stop All** stopped them in 2 seconds. A panel opened while the servers were running picked them up. The two warnings added in 1.0.3 were checked after a real rebuild on 17 December, and both correctly stayed off: the exes were newer than every `.cs` file, and `public_address` was set in both copies of `lobby_config.ini`. Neither warning has yet been seen to switch on in real use.

## Licence

MIT. See `LICENSE`. FINAL FANTASY is a registered trademark of Square Enix Holdings Co., Ltd. This project isn't affiliated with Square Enix.
