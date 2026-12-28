@echo off
title The game: Start
if not exist "%~dp0program\Game.Playtest.exe" (
  echo Unpack the whole zip first: right click on it, "Extract all". Then double click Start in the new folder.
  pause
  exit /b 1
)
"%~dp0program\Game.Playtest.exe" start
set result=%errorlevel%
echo.
pause
exit /b %result%
