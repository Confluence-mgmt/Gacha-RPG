@echo off
title The game: Stop
if not exist "%~dp0program\Game.Playtest.exe" (
  echo Unpack the whole zip first: right click on it, "Extract all". Then double click Stop in the new folder.
  pause
  exit /b 1
)
"%~dp0program\Game.Playtest.exe" stop
set result=%errorlevel%
echo.
pause
exit /b %result%
