# Changelog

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
