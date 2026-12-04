# Removes MiNotch for the current user. The Windows taskbar comes back. Your settings in %APPDATA%\MiNotch are kept.
$target = Join-Path $env:LOCALAPPDATA 'Programs\MiNotch'
Get-Process MiNotch, MonnyNotch -ErrorAction SilentlyContinue | Stop-Process -ErrorAction SilentlyContinue
Start-Sleep 2   # the guard process gives the Windows taskbar back
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name MiNotch -ErrorAction SilentlyContinue
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name MonnyNotch -ErrorAction SilentlyContinue
Remove-Item -LiteralPath (Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\MiNotch.lnk') -ErrorAction SilentlyContinue
Remove-Item -LiteralPath (Join-Path $target 'MiNotch.exe') -ErrorAction SilentlyContinue
"MiNotch was removed. You can delete the folder $target."
