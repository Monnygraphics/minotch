<#
Posts to MonnyNotch from a script or AI tool. Switch "Let tools on this PC post to the island" on first (Settings > AI).
  .\notch.ps1 -Title "Build finished" -Text "All tests pass"
  .\notch.ps1 -Label "Reel 07" -Percent 40
Failing quietly is deliberate: a script should never break because the notch is closed.
#>
param(
    [string]$Title, [string]$Text = "",
    [string]$Label = "", [int]$Percent = -1
)
try {
    $settings = Get-Content (Join-Path $env:APPDATA 'MonnyNotch\settings.json') -Raw | ConvertFrom-Json
    if (-not $settings.LocalApiEnabled) { return }
    $headers = @{ 'X-MonnyNotch-Key' = $settings.LocalApiKey }
    if ($Percent -ge 0) { $path = 'progress'; $body = @{ label = $Label; percent = $Percent } }
    elseif ($Title) { $path = 'notify'; $body = @{ title = $Title; text = $Text } }
    else { return }
    Invoke-RestMethod -Method Post -Uri "http://127.0.0.1:4790/$path" -Headers $headers -ContentType 'application/json; charset=utf-8' -Body ($body | ConvertTo-Json -Compress) -TimeoutSec 2 | Out-Null
}
catch { }
