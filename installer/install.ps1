# Installs MonnyNotch for the current user only. No administrator rights needed.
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
