# Changelog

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
