@echo off
rem Builds dist\ZodiarkManager-<version>.zip for a GitHub release (no game icon inside). See release.ps1.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0release.ps1"
