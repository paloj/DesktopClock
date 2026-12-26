@echo off
if not exist "%~dp0DesktopClock.exe" (
    echo DesktopClock.exe was not found next to reset.cmd.
    pause
    exit /b 1
)
echo This deletes all clock settings and Windows startup entries.
echo Exit every Desktop Clock instance before continuing.
choice /c YN /m "Continue"
if errorlevel 2 exit /b 1
start "" /wait "%~dp0DesktopClock.exe" -reset
exit /b %errorlevel%
