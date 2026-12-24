<p align="center"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/banner-dark.png"><img src="docs/banner-light.png" alt="Zodiark Manager" width="720"></picture></p>

# Zodiark Manager

**One window to start, stop and watch the three servers of a FINAL FANTASY XIV 1.0 private server.**

Part of the FFXIV 1.0 restoration project: Zodiark Server (private for now) · [Zodiark Launcher](https://github.com/forty4ngels/zodiark-launcher) · **Zodiark Manager**

> [!NOTE]
> Until version 1.1.1 this program was called FFXIV 1.0 Server Panel. It was renamed to avoid a conflict with [SeventhUmbral](https://github.com/jpd002/SeventhUmbral), an earlier FFXIV 1.23b server emulator whose name the project's repositories used to share. [Updating](#updating-from-ffxiv-10-server-panel) keeps your settings.

**At a glance**

- **What it is:** A Windows control panel for a Project Meteor server: Start All / Stop All in the right order, live logs, crash alerts, and the routine fixes after a rebuild.
- **Who it's for:** Whoever runs the server on their PC. Players don't need it.
- **Start here:** [Install](#install), then [First run](#first-run).
- **Version:** 1.2.1 (24 December 2026), on the [Releases page](https://github.com/forty4ngels/zodiark-manager/releases). See [Changes](#changes).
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

Zodiark Manager (called "the manager" below) starts and stops the Lobby, World and Map servers, shows all three logs live in one window, and handles the routine steps after you rebuild the server.

The project aims to match the original game at patch 1.23b as closely as possible. What doesn't match it yet is listed in the server's own repository, which is private for now. The manager also works with your own checkout of [Project Meteor](https://bitbucket.org/Ioncannon/project-meteor-server), the server this project builds on; the few parts that need a newer server say so. The Lobby and World Servers of the original both name their log file `map.log`; the manager reads that file when there is no `lobby.log` or `world.log`.

## Requirements

- Windows 10 or 11 with .NET Framework 4.7.2 or later (already installed on current Windows).
- A Project Meteor server checkout that you have built: a folder containing `Lobby Server`, `World Server`, `Map Server` and `Data`.
- MySQL with the server's database, for example through WAMP.
- Optional: the FFXIV 1.0 client. The manager notices when it runs and reports its crashes.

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

This creates `bin\ZodiarkManager.exe`. The compiler runs twice: the first pass makes a copy that draws the icon and the installer's pictures into `obj\`, and the second builds the program with that icon. You can also open `ZodiarkManager.csproj` in Visual Studio; it uses the icon once `build.bat` has drawn it.

If [Inno Setup 6](https://jrsoftware.org/isinfo.php) is installed (free; `winget install JRSoftware.InnoSetup`), `build.bat` also builds the installer, `dist\ZodiarkManagerSetup-<version>.exe`, from `installer\ZodiarkManager.iss`. Without it that step is skipped.

### The installer

`ZodiarkManagerSetup-<version>.exe` installs the manager for your Windows user only, into `%LOCALAPPDATA%\Programs\Zodiark Manager`, without an administrator prompt. It is per-user only because the manager keeps its settings and marker notes next to its exe, and a Program Files folder can't be written to. It adds a Start Menu shortcut called "Zodiark Manager", optionally a desktop shortcut, and an entry under **Settings > Apps** to uninstall it. Running a newer installer updates the installation in place. If the manager is open, setup offers to close it; the servers keep running.

The installer's shortcuts are named "Zodiark Manager" so they never replace the "Zodiark Manager (own copy)" shortcuts made from the manager's **More** menu, which may point at a copy you built yourself.

Uninstalling removes the manager and the installer's shortcuts; close the manager first. Shortcuts called "Zodiark Manager (own copy)" stay, so delete them by hand. Your settings (`ZodiarkManager.settings.xml`) and marker notes (`notes\`) stay in the install folder, so a reinstall into the same folder remembers them; delete the folder by hand to remove them too. If you updated from 1.1.0 or 1.1.1, that folder still has the old name, `FFXIV 1.0 Server Panel`: type or paste its path in setup when you reinstall (**Browse** adds a `Zodiark Manager` folder to the path; delete that part). Setup refuses a folder with another program's `README.md` or `LICENSE.txt`.

On first start an installed manager usually finds no server checkout near it, so it asks you to choose the server folder.

### Updating from FFXIV 1.0 Server Panel

- **Installed version (1.1.0 or 1.1.1):** run the new installer. It updates the manager in the folder it is already in (the folder keeps its old name), removes `ServerPanel.exe` and the old shortcuts, and adds the new ones. A shortcut pinned to the taskbar has to be pinned again.
- **Zip:** unzip the new version into the folder of the old one, then delete `ServerPanel.exe` before you start `ZodiarkManager.exe`. In a new folder it starts without your settings; copy `ServerPanel.settings.xml` and `notes\` there first to keep them.
- **Your own build:** run `build.bat` again. `bin\ServerPanel.exe` stays there until you delete it.

On its first start the manager copies `ServerPanel.settings.xml` to `ZodiarkManager.settings.xml`; the old file stays as it was. If `ServerPanel.exe` is gone, "FFXIV Server Panel" shortcuts that pointed at it are replaced as well. The old and the new version can't run at the same time.

## First run

1. **Server folder:** the manager looks for the server checkout in its own folder, its parent folders and the folders beside them. If it finds one, it asks you to confirm it; with several, it suggests the one built most recently. Otherwise it asks you to choose the folder. To change it later, use **More > Change server folder...**.
2. **Settings:** open **Settings** and check:
   - `BuildConfiguration` (`Debug` or `Release`, whichever you build);
   - the MySQL host and port;
   - the phpMyAdmin address.
3. **Shortcuts (optional):** **More > Create desktop and Start menu shortcuts**.

Settings are saved next to the exe in `ZodiarkManager.settings.xml`. Marker notes go to a `notes` folder next to the exe unless `NotesFolder` is set.

## The icon

The icon is the Zodiark emblem in dark violet on a silver tile; Zodiark Launcher has the light emblem on violet, so the two are easy to tell apart. The window, the tray, the exe, the shortcuts and the installer all use it. It is the project's own drawing, made by the program itself, and nothing in it comes from the game.

Until 1.1.1 the window and the tray showed the game client's icon when the client was installed. That is gone, and with it the setting `GameClientPath`.

## The look

The manager uses the same dark violet and silver as Zodiark Launcher, the project's client launcher, so the two read as one set:

- dark violet windows with silver accents, and a dark title bar on Windows 10 (version 2004 or later) and Windows 11;
- a slim banner across the top: the name, the emblem in front of a dark moon, and a light for each server (green running, violet starting or stopping, amber not listening, red crashed, grey stopped);
- a silver **Start All** button, the one bright button in the window; every other button has the same rounded shape, soft highlight and inner rim in dark violet, lighter under the mouse and darker when pressed (the Save button in Settings has a silver edge);
- the server and Maintenance boxes as dark cards with serif silver titles;
- log views with a dark background, colours chosen to read on it, drawn tabs (an Errors tab with unread errors shows in red), and dark scroll bars on Windows 10 (version 1809 or later) and Windows 11.

All of it is drawn in code. The emblem, the icon, the installer's pictures and the README's banners are in `src\ZodiarkArt.cs`, which is the same file in Zodiark Launcher. The two banners, `docs\banner-light.png` and `docs\banner-dark.png`, are the only pictures kept in the repository: run `bin\ZodiarkManager.exe --makebanner docs` from the repository's folder to draw them again after a change to the art.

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
  - **Crash:** an exit you didn't request from the manager, shown with a tray notification. Optional auto-restart is limited to 3 restarts in 5 minutes.
  - **Restart needed:** shown when the server's exe was rebuilt after it started.
  - **Rebuild needed:** shown when a server's source code is newer than its exe.
  - **`public_address` at risk:** shown on the Lobby card when it is set only in the build folder, where a rebuild erases it. The original Project Meteor doesn't have this setting, so the warning never shows there.
- **Console windows** start minimized by default. Change this in Settings: Minimized, Normal or Hidden. Since 1.1.1 the console opens without taking the focus in every mode, so servers can start and stop in the background while a game or another program is in front.
- **Stopping a server** closes its console window, the same as clicking its X. This project's Map Server then saves its players first; the original Project Meteor's doesn't do that. A server that the manager didn't start since it was opened is asked with Ctrl+Break instead, which this project's servers treat the same way.
  - Closed by its window: Windows itself ends the server about 5 seconds later, even if it is still saving, and the manager then says "stopped".
  - Asked with Ctrl+Break: there is no such limit. If the server is still running after 10 seconds, the manager asks whether to wait longer.
  - Can't be asked, for example because several servers share one window: the manager says so and leaves the server running. It ends a server by force only if you choose that.
  - Started from a `.bat` file or a command prompt: that window can stay open after the server has closed, for example with the question "Terminate batch job (Y/N)?". You can close it.

### Logs

- **Views:** one merged view of all servers, a tab for each server, and an Errors tab with an unread count.
- **Grouping:** packet hex dumps, stack traces and `===Event START===` blocks each show as one entry. Select an entry to see its full text.
- **Filters:**
  - minimum level;
  - text search (Ctrl+F; Esc clears);
  - toggles for packet dumps, the pathfinding counter, and "Could not find script for actor" lines.
- **Auto-scroll and Pause.**
- **Memory:** up to `MaxLogEntries` entries are kept (150,000 unless you change it). When it is full, older packet dumps and pathfinding lines go first. The log files are never touched.
- **Copy and save:** copy selected rows, copy everything since the last marker, or save the view to a file.
- **Markers:** type what you're about to test in the Marker box and press Enter (Ctrl+M focuses the box). The marker shows in every view and is added to the day's notes file. "Copy since marker" then copies the log of just that test.
- **Day rollover:** the manager follows the servers' daily log folders across midnight.

### After a rebuild

A rebuild puts back each server's own `NLog.config`, with the log level it has in the source code (Info in this project's server, Trace in the original Project Meteor), and can leave the Map Server's build folder with old scripts.

- **Log level:** each server shows its file log level, with a Set Debug / Set Info button. The button edits only the logger line and keeps the file's encoding and line endings. The change applies live when the config has `autoReload`.
- **Script sync:** compares `Data\scripts` with the Map Server's build copy. **Sync now** copies changed and missing files and never deletes anything.
- **Before the Map Server starts,** the manager offers both fixes (`CheckBeforeMapStart`).
- **When a new Map Server build appears,** the manager posts a notice. With `AutoFixAfterBuild` on, it applies both fixes by itself.

### Other

- **Player activity:** logins, plus lobby character create, delete and select.
- **Game client watch:** shows whether the client is running. When it closes, the manager checks the Windows Application log and reports a crash with its time and fault offset.
- **Status bar:** MySQL, game client and script sync.
- **Command bar buttons** (right side; in a narrow window the first three move into **More**): phpMyAdmin, the server folder, today's notes, Settings, and **More** (change the server folder, create shortcuts, the manager's folder, About).
- **Window:** minimizes to the tray and remembers its size and position. Only one copy of the manager runs at a time.

## Troubleshooting

- **A card says the server is running as administrator.** It was started elevated (for example from Visual Studio run as administrator), so the manager can't watch or stop it. Close it and start it from the manager, or run the manager as administrator too.
- **A card says Crashed while the server's window is still open.** The Map Server logged an unhandled exception (the FATAL entry in its log) and its console is waiting for Enter. Use Restart.
- **Startup failed.** The server stopped at a startup error, usually the database: check that MySQL is running and check the server's `.ini` settings, then Stop and Start.
- **World Server logs "Failed to connect".** It started before the Map Server was listening. It tries again by itself when it has something to send there, for example when a player logs in. If that doesn't help, restart World once Map is running. **Start All** avoids this.
- **No logs appear.** Check the server folder (**More > Change server folder...**) and `BuildConfiguration` in Settings. The manager reads `<server>\bin\<BuildConfiguration>\logs\`.

## Command line

| Command | What it does |
|---|---|
| `ZodiarkManager.exe --selftest [report.txt]` | Parses today's logs without opening a window and reports entry counts, recent errors, log levels, script sync, ports, processes and the last client crash. Also simulates a midnight log rollover and an NLog level change on a temporary copy. |
| `ZodiarkManager.exe --smoke [report.txt]` | Opens the window for a few seconds, then writes a report and a screenshot. |
| `ZodiarkManager.exe --makeart <folder>` | Writes the icon and the installer's pictures. `build.bat` and `release.bat` use this. |
| `ZodiarkManager.exe --makebanner <folder>` | Draws the README's two banners into the folder (`docs`). |

## Making a release

1. Change the version in `src\AssemblyInfo.cs`, and run `test.bat` (about a minute; it needs no server and shows no windows).
2. Run `release.bat`. It builds `dist\ZodiarkManager-<version>.zip` containing `ZodiarkManager.exe`, `README.md`, `CHANGELOG.md`, `LICENSE` and the two banners.
3. Run `build.bat` with Inno Setup 6 installed to build `dist\ZodiarkManagerSetup-<version>.exe` (see [The installer](#the-installer)).
4. Tag the release commit `v<version>` (for example `v1.2.1`), the same scheme as Zodiark Launcher; every version from `v1.0.0` is tagged. Push the tag.
5. Make a GitHub release on that tag, attach the zip and the installer, and put their SHA-256 values in the notes. `dist\` isn't committed.

## Changes

Current version: 1.2.1 (24 December 2026). Every version's changes are in [`CHANGELOG.md`](CHANGELOG.md).

New in 1.2.1, all fixes:
- **The manager no longer ends a server that it couldn't ask to close.** A server started from a command prompt or a `.bat` file is now asked, so that it saves its players, and is left running if it can't be asked. Before, it was ended after 3 seconds without saving.
- Start All no longer starts World when the Map Server has failed, and another server copy with the same port number no longer confuses it. Stop All also cancels an automatic restart that is due.
- The log views keep errors and markers longer when the memory is full, because older packet dumps and pathfinding lines go first, and they stay on the line you are reading.
- A damaged settings file is kept and reported instead of being replaced with defaults.
- The manager goes on working after a cancelled shutdown of Windows.
- Setup doesn't overwrite another program's files, and uninstalling asks you to close the manager first.

New in 1.2.0:
- The new name, Zodiark Manager, in the window, the tray, the installer, the shortcuts and the file names. Starting, stopping and watching the servers work as before.
- New art, drawn for the project: the Zodiark emblem as the icon and at the top of the window, and violet and silver instead of navy and gold (see [The look](#the-look)).
- The program always shows its own icon, never the game's.
- In a narrow window the command bar's buttons no longer cover each other, and the server cards' buttons and notices wrap, with a scroll bar when they need more room.
- Updating over 1.1.0 or 1.1.1 keeps the settings and replaces the old program file and shortcuts (see [Updating](#updating-from-ffxiv-10-server-panel)).

1.1.1 (24 December 2026): server consoles open without taking the focus. 1.1.0 (17 December 2026): the new look (see [The look](#the-look)) and the installer (see [The installer](#the-installer)).

## Known issues

> [!NOTE]
> **In short:** Windows may warn about the unsigned installer, a few parts stay light-coloured, and a Visual Studio rebuild resets the log levels and leaves old scripts in place until the manager's fix is used.

- **A server in the same window as other programs can't be closed from the manager,** for example three servers started with `start /b` in one `.bat` file, or a server started in PowerShell. The manager says so and leaves it running. Close it in its own window, or press Ctrl+C there.
- **Windows 11 with Windows Terminal isn't tested.** Closing was tested in the same kind of console on Windows 10 with a stand-in for the server, which did its saving.
- **A Map Server that closes has only a few seconds to save its players.** Windows itself ends a program about 5 seconds after its window is closed. This hasn't been tried with many players online.
- **Automatic restart doesn't cover a Map Server that waits for Enter after a crash.** Its window is still open, so for the manager it is still running. Use Restart.
- **The installer is not code-signed,** so Windows SmartScreen may warn about an unknown publisher when you run it. Choose **More info** and then **Run anyway**. Only a code-signing certificate removes this warning.
- **Some parts stay in the light Windows style:** message boxes, tooltips, the folder and file pickers, and the drop-down list of the Level box. On Windows 10 before version 2004 the title bar stays light too, and before version 1809 the scroll bars do.
- **The window looks blurry at a screen scaling above 100%,** because Windows enlarges it as a picture.
- **Servers started as administrator can't be watched or stopped** by a manager that is not itself running as administrator (Windows does not allow it). The card says so; this is a limit, not a bug.
- **A Visual Studio rebuild resets each server's NLog level and leaves the build folder's scripts out of date.** The manager notices. For the Map Server it offers both fixes before the next start (`CheckBeforeMapStart`), or applies them by itself when `AutoFixAfterBuild` is on (off by default; the manager must be open during the rebuild). The log levels of the Lobby and World Servers have to be set back by hand in the Maintenance box.
- **The manager checks only one thing in the server's config files.** It warns when `public_address` is set only in the Lobby Server's build folder (a rebuild erases it there; set it in `Data\lobby_config.ini`). Nothing else in the config files is checked.
- **The stale-build check uses file times only.** It compares each exe with the newest `.cs` file of that server and of `Common Class Lib`. A checkout, merge or branch switch that rewrites `.cs` files flags the build as stale even when the code didn't change. Changes to other files (`.csproj`, `.bat`, scripts) are not counted.

Apart from these, no open bugs are known in the manager itself as of 24 December 2026.

1.2.1 was tested that day with stand-in programs in place of the servers. The 95 checks of `test.bat` cover stopping servers that were started in different ways, Start All, Stop All and Restart All, crashes, automatic restart, the log views, settings, scripts and shortcuts. Installers built under a test ID were tried too: updating over 1.2.0 while it was open, a new installation, a folder with other files, and uninstalling. 1.2.1 has not been tested with real servers, with many players online, with a server that runs as administrator, or on Windows 11.

1.2.0 was tested the same day with stand-in programs in place of the servers: updating over 1.1.0 and 1.1.1, Start All, Stop All, window widths from 1000 to 1400 pixels, and picking up servers that were already running. It has not yet been tested with real servers, or with a game in front while they start. 1.1.1 was tested the same day beside a checkout of the original Project Meteor code: it found the checkout on first start, opened, and read its log levels and scripts; with no checkout nearby it asked for the folder. No servers were started in that test, so starting and stopping real servers was last tested with 1.1.0. A fuller check of 1.1.0 on 20 December, against this project's server build: it builds with no warnings and passes its self-test. With MySQL stopped, **Start All** warned that the database was not reachable before starting anything. With MySQL running, all three servers were listening within 7 seconds, and **Stop All** stopped them in 2 seconds. A manager opened while the servers were running picked them up. The two warnings added in 1.0.3 were checked after a real rebuild on 17 December, and both correctly stayed off: the exes were newer than every `.cs` file, and `public_address` was set in both copies of `lobby_config.ini`. Neither warning has yet been seen to switch on in real use.

## Licence

MIT. See `LICENSE`. FINAL FANTASY is a registered trademark of Square Enix Holdings Co., Ltd. This project isn't affiliated with Square Enix.
