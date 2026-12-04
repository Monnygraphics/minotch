# MiNotch one-line installer for Windows 10 and 11.
#   irm https://monnygraphics.github.io/minotch/install.ps1 | iex
# It downloads the latest release from GitHub, checks the file against the release, and runs the same
# install.ps1 that ships in the zip (current user only, no administrator rights).
$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') {
    throw 'MiNotch runs on Windows 10 and 11. Mac: see https://github.com/Monnygraphics/minotch/blob/master/ports/macos/PROMPT.md'
}
$release = Invoke-RestMethod 'https://api.github.com/repos/Monnygraphics/minotch/releases/latest' -Headers @{ 'User-Agent' = 'MiNotch-installer' }
$asset = $release.assets | Where-Object name -eq 'MiNotch-win-x64.zip' | Select-Object -First 1
if (-not $asset) { throw "The latest release ($($release.tag_name)) has no MiNotch-win-x64.zip yet. Try again in a few minutes." }
$dir = Join-Path $env:TEMP ('MiNotch-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory $dir | Out-Null
$zip = Join-Path $dir 'MiNotch-win-x64.zip'
Write-Host "Downloading MiNotch $($release.tag_name)..."
$ProgressPreference = 'SilentlyContinue'
Invoke-WebRequest $asset.browser_download_url -OutFile $zip -UseBasicParsing
if ("$($asset.digest)" -like 'sha256:*') {
    $want = $asset.digest.Substring(7).ToUpperInvariant()
    if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $want) { throw 'The download does not match the release. Nothing was installed.' }
    Write-Host 'Checked: the download matches the release.'
}
Expand-Archive $zip (Join-Path $dir 'app')
powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $dir 'app\install.ps1')
if ($LASTEXITCODE) { throw 'The installer stopped. See the message above.' }
Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue
