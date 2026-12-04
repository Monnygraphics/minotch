<#
Run this yourself to connect Claude Code to MonnyNotch's AI agents tab. It adds five hooks to
~/.claude/settings.json, keeps everything already there, and saves a backup first. Run with -Remove to undo.
#>
param([switch]$Remove)
$ErrorActionPreference = 'Stop'
$file = Join-Path $env:USERPROFILE '.claude\settings.json'
$hook = Join-Path $PSScriptRoot 'agent-hook.ps1'
$command = "pwsh -NoProfile -File `"$hook`""
$json = if (Test-Path -LiteralPath $file) { Get-Content -LiteralPath $file -Raw | ConvertFrom-Json -AsHashtable } else { @{} }
if (Test-Path -LiteralPath $file) { Copy-Item -LiteralPath $file -Destination "$file.before-notch-$(Get-Date -Format yyyyMMdd-HHmmss)" }
if (-not $json.ContainsKey('hooks')) { $json['hooks'] = @{} }
foreach ($event in 'UserPromptSubmit', 'PreToolUse', 'Notification', 'Stop', 'SessionEnd') {
    $list = @(@($json['hooks'][$event]) | Where-Object { $_ -and -not (@($_.hooks).command -like '*agent-hook.ps1*') })
    if (-not $Remove) {
        $entry = @{ hooks = @(@{ type = 'command'; command = $command }) }
        if ($event -eq 'PreToolUse') { $entry['matcher'] = '*' }
        $list += $entry
    }
    if ($list.Count) { $json['hooks'][$event] = $list } else { $json['hooks'].Remove($event) }
}
$json | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $file -Encoding utf8
if ($Remove) { "Removed the MonnyNotch hooks." } else { "Added. Switch on Settings > AI in MonnyNotch, then start a new Claude Code session." }
