# Removes MonnyNotch for the current user. Your settings in %APPDATA%\MonnyNotch are kept.
$target = Join-Path $env:LOCALAPPDATA 'Programs\MonnyNotch'
Get-Process MonnyNotch -ErrorAction SilentlyContinue | Stop-Process
Start-Sleep 2   # the guard process gives the Windows taskbar back
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name MonnyNotch -ErrorAction SilentlyContinue
Remove-Item -LiteralPath (Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\MonnyNotch.lnk') -ErrorAction SilentlyContinue
Remove-Item -LiteralPath (Join-Path $target 'MonnyNotch.exe') -ErrorAction SilentlyContinue
"MonnyNotch was removed. You can delete the folder $target."
