# Installs MonnyNotch for the current user only. No administrator rights needed.
#
# TIP FOR FRIENDS: Double-click "Install MonnyNotch.bat" instead of this script.
# If Windows SmartScreen warns "Windows protected your PC", click "More info" then
# "Run anyway" - MonnyNotch is not signed with a paid certificate yet, so Windows
# shows this for any new app from the internet.
#
# If you right-clicked this .ps1 and hit "Run with PowerShell" but nothing happened,
# your PowerShell execution policy is blocking scripts. Use the .bat file instead,
# or run: Set-ExecutionPolicy -Scope CurrentUser RemoteSigned
$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'MonnyNotch.exe'
if (-not (Test-Path -LiteralPath $source)) { throw "MonnyNotch.exe was not found next to this script." }
$target = Join-Path $env:LOCALAPPDATA 'Programs\MonnyNotch'
New-Item -ItemType Directory -Force $target | Out-Null
Get-Process MonnyNotch -ErrorAction SilentlyContinue | ForEach-Object { $_.CloseMainWindow() | Out-Null; Start-Sleep 1; if (-not $_.HasExited) { Stop-Process -Id $_.Id } }
Copy-Item -LiteralPath $source -Destination $target -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'uninstall.ps1') -Destination $target -Force
$link = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\MonnyNotch.lnk'))
$link.TargetPath = Join-Path $target 'MonnyNotch.exe'
$link.Save()
Start-Process (Join-Path $target 'MonnyNotch.exe')
"MonnyNotch is installed. Turn on 'Start with Windows' in its settings if you want it at sign-in."
