# Installs MiNotch for the current user only. No administrator rights needed.
#
# Easiest: double-click "Install MiNotch.bat".
# If Windows SmartScreen says "Windows protected your PC", click "More info", then "Run anyway".
# MiNotch is not signed with a paid certificate yet, so Windows says this for any new app from the internet.
$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'MiNotch.exe'
if (-not (Test-Path -LiteralPath $source)) { throw "MiNotch.exe was not found next to this script." }
$target = Join-Path $env:LOCALAPPDATA 'Programs\MiNotch'
$menu = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'

# Close a running copy (MiNotch, or MonnyNotch as it was called before 0.9). Its guard gives the taskbar back.
$wasStartup = $null -ne (Get-ItemProperty $run -ErrorAction SilentlyContinue).MonnyNotch -or $null -ne (Get-ItemProperty $run -ErrorAction SilentlyContinue).MiNotch
foreach ($p in Get-Process MiNotch, MonnyNotch -ErrorAction SilentlyContinue) {
    try { Stop-Process -Id $p.Id -ErrorAction Stop }
    catch { throw "MiNotch is running as administrator, so it cannot be closed from here. Right-click its tray icon, choose Quit, then run this again." }
}
Start-Sleep 2

New-Item -ItemType Directory -Force $target | Out-Null
Copy-Item -LiteralPath $source -Destination $target -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'uninstall.ps1') -Destination $target -Force

# Tidy away the old name: shortcut, sign-in entry and program file. Settings move across by themselves.
Remove-Item -LiteralPath (Join-Path $menu 'MonnyNotch.lnk') -ErrorAction SilentlyContinue
Remove-ItemProperty $run -Name MonnyNotch -ErrorAction SilentlyContinue
$old = Join-Path $env:LOCALAPPDATA 'Programs\MonnyNotch'
if (Test-Path -LiteralPath $old) { Remove-Item -LiteralPath $old -Recurse -Force -ErrorAction SilentlyContinue }

$exe = Join-Path $target 'MiNotch.exe'
$link = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path $menu 'MiNotch.lnk'))
$link.TargetPath = $exe
$link.IconLocation = "$exe,0"
$link.Save()
if ($wasStartup) { Set-ItemProperty $run -Name MiNotch -Value "`"$exe`"" }
Start-Process $exe
"MiNotch is installed. Turn on 'Start with Windows' in its settings if you want it at sign-in."
