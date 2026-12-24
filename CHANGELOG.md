# Changelog

## 1.2.1 (2026-12-24)

Fixes from a check of the whole program. The first one can cost players progress, in every version before this one.

### Starting and stopping

- **A server that can't be asked to close is no longer ended by force.** Up to 1.2.0 the manager ended every server that was still running 3 seconds after **Stop**. A server started from a command prompt or a `.bat` file has no window of its own, so it never got the request to close, and the Map Server did not save its players. Now such a server is asked with Ctrl+Break, which this project's servers treat like a click on their window's X. If that isn't possible either, for example because several servers share one window, the manager says so and leaves the server running. Ending it by force is a question of its own, and "No" is the default answer. This holds for Stop, Stop All, Restart and Restart All; the last two start nothing while a server they should have stopped is still running.
- The manager waits 10 seconds instead of 3 for a server to close. If it is still running then, the manager asks whether to wait longer and never ends it by itself. One limit stays: a server that the manager started is closed by its window, and Windows itself ends it about 5 seconds later, saved or not. A question brings the window back if it is in the tray.
- **Start All** ends as soon as the Map Server fails. Before, it waited for the whole `StartupTimeoutSeconds`, and it started the World Server against a Map Server that had crashed.
- Ports are matched to the process that uses them. Before, another program or another server copy with the same port number at a different address made a server look ready, and **Start All** started World too early.
- A server copy in another folder is no longer taken for this one while it is just starting or when it runs as administrator. A server folder written with forward slashes works.
- **Stop All** cancels an automatic restart that is about to happen. A restart that comes due during another start or stop waits for its end instead of being dropped.
- Only one start or stop runs at a time, also while a question is open. A second one is noted in the log view instead of being ignored without a word.
- A Map Server that had already crashed, or a server that had failed to start, before the manager was opened is shown that way.
- Closing the manager from the tray while a question is open no longer starts the Map Server.
- When a shutdown of Windows is cancelled, the manager goes on working. Before, it stopped watching the servers and its tray icon was gone.

### Logs

- Older packet dumps and pathfinding lines leave the memory first. Before, a busy day at log level Debug pushed errors and markers out of the view.
- When old entries leave the memory, the view, the selection and the text below it stay where they are, and a paused view doesn't change. A selection of more than 2,000 rows is dropped; **Copy** and Ctrl+C then copy the whole view.
- **Select all** no longer fails while lines arrive, and takes no time in a long log.
- Errors are counted while the Errors tab is paused.
- "Find entries like this one" works on event blocks, and "Copy since marker" gives a plain message when there is nothing to copy.
- A game crash is reported once, and not again when another game client is closed within two minutes.
- With the original Project Meteor, whose Lobby and World Servers write their logs under the name `map.log`, those logs are read too. Letters outside plain English are shown correctly.
- The log folder's name is right on a Windows set to a calendar other than the Gregorian one.

### Settings, scripts and log level

- A settings file that is damaged is kept as `ZodiarkManager.settings.xml.unreadable` and no longer replaced with default settings without a word. If another program is using the file, the manager says so and changes nothing.
- Paths with quotes around them, or with characters that can't be in a path, no longer make the manager fail every second.
- The window comes back in the right place on a monitor to the left of or above the main one, and maximized after it was in the tray.
- The automatic script sync leaves files alone that are newer in the Map Server's build folder, and names them. A failed copy is an error with a question instead of a line in the log.
- The log level is read and written past lines that are only comments, every other byte of the config stays as it is, and Trace counts as detailed logging as Debug does.
- Shortcuts made from the **More** menu work for folders with letters of any language, and the start after an update from 1.1.1 or older leaves an existing "(own copy)" shortcut to another copy alone. **More > Create desktop and Start menu shortcuts** replaces it, as before.

### Installer and tools

- Setup refuses a folder with another program's `README.md`, `CHANGELOG.md`, `LICENSE.txt` or banners, which it used to overwrite.
- Uninstalling asks you to close the manager first. Before, it left the program behind if it was open.
- `--selftest` and `--smoke` return an error when something failed. The build stops when the icon can't be drawn.
- New: `test.bat` compiles and runs the program's tests (95 checks), with stand-in programs in place of the servers.

Tested with stand-in programs in place of the servers, and with installers built under a test ID: updating over 1.2.0 while it was open (settings and notes kept), a new installation, a folder with other files, and uninstalling with the manager open and closed. Not tested: real servers, many players online, a server that runs as administrator, and Windows 11.

## 1.2.0 (2026-12-24)

- **New name: Zodiark Manager**, before "FFXIV 1.0 Server Panel". The project is renamed to avoid a conflict with an earlier FFXIV 1.23b server emulator that is already called SeventhUmbral (jpd002/SeventhUmbral). The new name is in the window title, banner, tray, message boxes, installer, shortcuts and the list of installed apps. The repository is now `zodiark-manager` (the old address forwards), and Calamity Launcher is now Zodiark Launcher.
- File names: `ZodiarkManager.exe`, `ZodiarkManager.settings.xml`, `ZodiarkManager-<version>.zip` and `ZodiarkManagerSetup-<version>.exe`. The first start in the folder of an older version copies the settings from `ServerPanel.settings.xml` and leaves that file alone.
- The installer replaces 1.1.0 and 1.1.1 in the folder they are in, and removes `ServerPanel.exe` and the old shortcuts. New installations go into `%LOCALAPPDATA%\Programs\Zodiark Manager`.
- The shortcuts from the **More** menu are now called "Zodiark Manager (own copy)". Old "FFXIV Server Panel" shortcuts are replaced when the program starts if they pointed at the `ServerPanel.exe` that the update removed.
- **New art,** all drawn in code (`src\ZodiarkArt.cs`, shared with Zodiark Launcher): the Zodiark emblem as the program's icon, new pictures in the installer, and README banners for light and dark pages. The window's banner shows the emblem in front of a dark moon instead of the red moon and the falling star, and says 1.23b in its caption instead of the "1.0" badge. Violet and silver replace navy and gold in the windows; the colours for running, warnings and errors stay. A server that is starting or stopping is now violet instead of gold.
- The program always uses its own icon. It no longer reads the game client's icon, at build time or at run time; the setting `GameClientPath` and the option `--extract-icon` are gone. `--makebanner` now takes a folder.
- In a window narrower than about 1360 pixels, the buttons at the right of the command bar covered **Add marker** and **Copy since marker**. Now the marker box gets shorter, and then phpMyAdmin, Server folder and Notes move into the **More** menu one by one. In the server cards, the notice text and the buttons wrap instead of being cut off at the right, and a card gets a scroll bar when it has more to show than fits.
- The program calls itself "the manager" instead of "the panel" in its messages, and its own lines in the log view have the source "Manager".
- An older version and this one still can't run at the same time.
- Tested, with installers built under a test ID and stand-in programs in place of the servers: updating over 1.1.0 (while it was open; setup closed it) and over 1.1.1. The settings and notes were kept, the old program file and shortcuts were gone, and the new ones worked. An older version, or a second copy, says that it is already open. Start All and Stop All worked, and starting the servers did not change the window in front. Servers kept running when the program closed, and the next start picked them up. Uninstalling left only the settings and notes. Window widths from 1000 to 1400 pixels were checked in pictures, and an entry that had moved into the **More** menu worked. Not tested: real servers with 1.2.0, and a game in front while they start.

## 1.1.1 (2026-12-24)

- Server consoles open without taking the focus. Minimized starts them minimized and Normal at normal size, both without activating the window (`CreateProcess` with `SW_SHOWMINNOACTIVE` or `SW_SHOWNOACTIVATE`); Hidden is unchanged. Before, Minimized and Normal made the new console the active window, which pulled a game in front out of focus. If `CreateProcess` fails (for example for an exe that must run as administrator), the panel starts the server through the shell as before. The help text of `ConsoleWindow` in Settings says this too, and explains the servers' own `quiet_start` setting.
- README banner (`docs\banner.png`): the panel's icon, the "Server Panel" wordmark, a light for each server and the caption "for Project Meteor · FINAL FANTASY XIV 1.23b private servers", drawn by the panel's own artwork code. `ServerPanel.exe --makebanner <file>` draws it again.
- The release zip and the installer also contain `CHANGELOG.md` and `docs\banner.png`, which the README links to.
- README: no links to the project's private server repository, a link to Project Meteor, and notes on the parts that need a newer server than the original Project Meteor.
- Tested: builds with no warnings; the self-test passes. First start with a checkout of the original Project Meteor code beside the panel (found and opened, log levels and scripts read) and with none (asks for the folder). An installer built the same way, but under a test name and ID, put in the panel, README, changelog, licence and banner, and removed them all again. Not tested: starting and stopping servers with the finished 1.1.1, a game in front while a server starts, and upgrading an installed 1.1.0.

## 1.1.0 (2026-12-17)

### Installer

- `build.bat` builds `dist\ServerPanelSetup-<version>.exe` with Inno Setup 6 when it is installed (`installer\ServerPanel.iss`), the same way as Calamity Launcher's installer. It installs for the current user only, adds a Start Menu shortcut "FFXIV 1.0 Server Panel" (never the "FFXIV Server Panel" shortcuts the panel makes itself), an optional desktop shortcut and an uninstaller. Settings and notes are kept on uninstall.
- The panel now has an icon of its own, drawn in code: the red moon on a dark rounded square with a gold rim, and three gold lights for the three servers. The installer and the copy of the panel it installs use it, so no game file is distributed. The wizard's side and corner pictures are drawn in the banner's style. `ServerPanel.exe --makeart <folder>` writes the icon and pictures; `build.bat` uses it.
- A panel with no built-in icon that can't find the game client now shows the drawn icon in its window and tray instead of the blank Windows one.
- Tested with Inno Setup 6: the welcome page checked in a screenshot. A silent install into a test folder put in the panel, README and licence, the Start Menu shortcut and the Apps entry. It left the existing "FFXIV Server Panel" shortcut alone, and the installed copy's self-test passed with no game icon built in. A silent uninstall removed everything except the settings file and notes. A full install clicked through the wizard into the default folder with the desktop-shortcut option ticked put in both shortcuts and started the panel from the last page. The installed copy, opened from the desktop shortcut, started and stopped the Lobby Server. Not yet tested: upgrading over an older installation.

### New look

A new look, matching Calamity Launcher. Nothing about starting, stopping or watching the servers changed.

- Dark theme throughout: the main window, the Settings window and the script details window, menus, the tray menu, the status bar, and a dark title bar on Windows 10 (version 2004 or later) and Windows 11.
- A banner across the top: night sky, red moon and falling star, the "Server Panel" wordmark with a 1.0 badge, the caption "FINAL FANTASY XIV 1.0 · Seventh Umbral Servers · version", and a light for each server that follows its state. All drawn in code; no game artwork.
- The tool bar is now a command bar: a drawn gold **Start All** button with a play triangle, dark Stop All and Restart All buttons, the marker box, and the other commands at the right (**More** opens the rest).
- Every other button is drawn the same way as **Start All** (rounded, with a soft highlight along the top and a light inner rim) in the theme's dark slate. It lightens under the mouse, darkens and shifts when pressed, dims when disabled, and shows a dotted gold outline when reached with the Tab key. Save in the Settings window has a gold edge and gold lettering.
- Server and Maintenance boxes are drawn as dark cards with serif gold titles; each server's port moved to the right of its title. In Maintenance, each server's log level and its button now wrap together.
- Log views: dark background with colours chosen to read on it, a drawn column header, drawn tabs (the Errors tab turns red while it has unread errors), and dark scroll bars on Windows 10 (version 1809 or later) and Windows 11. The last column fills the width of the view.
- Tested: builds with no warnings; the self-test passes; the main window checked in screenshots with all servers stopped. A running server checked in a screenshot from the installed copy (green card with PID, uptime, CPU, RAM and port, green light in the banner), then stopped. The owner tried the new look on 17 December 2026. Not yet checked by eye: the buttons' hover and pressed looks, a crashed server, the Settings and script details windows, menus, and a marker in the log.

## 1.0.3 (2026-12-14)

- A server card now says when its source code is newer than its build ("rebuild in Visual Studio"). The check before the Map Server starts warns about this too, before it offers to copy scripts: newer scripts can call code that an old build does not have.
- The Lobby card warns when `public_address` is set only in the Lobby Server's build folder. A rebuild erases it there (error 30002 for players outside the network); it belongs in `Data\lobby_config.ini`.

## 1.0.2 (2026-12-04)

- With `ConsoleWindow` set to Hidden, Stop now closes the server's console window as Windows would, instead of always killing the server after 3 seconds. This lets the server write its last log lines. (Enceladeum)
- If the settings file can't be saved (for example when the panel is in a protected folder such as Program Files), the panel now says so instead of losing the change silently. Changing the server folder keeps the panel open on the old folder when the new one can't be saved. (Enceladeum)

## 1.0.1 (2026-12-04)

Fixes from a code review:

- The panel no longer fails when opened while all three servers are already running (the tray tooltip could exceed Windows' 63-character limit and throw on every update).
- A server started as administrator (for example from Visual Studio run as administrator) is shown as such. It is no longer reported as crashing every 2 seconds, and the panel won't start a second copy of it.
- Exit codes are now shown for servers the panel attached to.
- A Map Server that crashed and is waiting for Enter in its console is now shown as Crashed, with a notification.
- No log lines are lost at midnight when the servers move to a new day's log file. Changing the server folder in Settings now loads only the tail of the new logs.
- Select all (Ctrl+A) in a large log view no longer freezes the window.
- Lowering `MaxLogEntries` no longer freezes the window, and trimming old entries keeps your selection and the detail pane.
- Event blocks no longer go missing from the All servers view when another server logs in between.
- An auto-restart no longer happens if you press Stop All, or turn auto-restart off, during its 3-second delay.
- NLog.config and the panel's settings are written to a temporary file and swapped in, so a failure can't leave a half-written file.
- A malformed install path in the registry no longer stops the panel from starting.
- Saving a log view or opening the notes folder shows an error message instead of crashing when the file or folder can't be used.
- The self-test now also simulates a midnight log rollover and an NLog level change on a temporary copy.

## 1.0.0 (2026-12-04)

First release.
