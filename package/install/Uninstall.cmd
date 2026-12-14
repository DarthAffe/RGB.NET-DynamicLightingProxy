@echo off
rem Removes the RGB.NET Dynamic Lighting Proxy and its certificate. install.ps1 asks before it changes anything.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" -Uninstall
echo.
pause
