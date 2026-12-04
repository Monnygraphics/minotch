@echo off
title MonnyNotch Installer
echo Installing MonnyNotch...
powershell -ExecutionPolicy Bypass -NoProfile -File "%~dp0install.ps1"
if errorlevel 1 (
  echo.
  echo Installation failed. See message above.
  pause
) else (
  echo.
  echo Done.
  timeout /t 3 >nul
)
