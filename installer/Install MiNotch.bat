@echo off
title MiNotch Installer
echo Installing MiNotch...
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
