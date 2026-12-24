@echo off
rem Builds dist\ZodiarkManager-<version>.zip for a GitHub release. See release.ps1.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0release.ps1"
