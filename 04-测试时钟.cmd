@echo off
setlocal
if not exist "%~dp0OneMoreTurn.exe" (
 echo Extract the entire ZIP first. OneMoreTurn.exe was not found.
 pause
 exit /b 1
)
start "" "%~dp0OneMoreTurn.exe" --clock-test
