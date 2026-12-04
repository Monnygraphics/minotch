<#
Claude Code hook: tells MonnyNotch what each session is doing. Claude Code passes the event as JSON on
standard input. Only your prompt's first line, the folder name and the tool name leave the hook, and only
to 127.0.0.1. It always exits quietly so it can never block Claude.
#>
try {
    $event = [Console]::In.ReadToEnd() | ConvertFrom-Json
    $settings = Get-Content (Join-Path $env:APPDATA 'MonnyNotch\settings.json') -Raw | ConvertFrom-Json
    if (-not $settings.LocalApiEnabled) { exit 0 }
    $title = ''; $detail = ''
    switch ($event.hook_event_name) {
        'UserPromptSubmit' { $state = 'working'; $title = ($event.prompt -split "`n")[0] }
        'PreToolUse' {
            $state = 'working'; $detail = $event.tool_name
            if ($event.tool_input.file_path) { $detail = "$($event.tool_name) $(Split-Path $event.tool_input.file_path -Leaf)" }
        }
        'Notification' { $state = 'needs'; $detail = $event.message }
        'Stop' { $state = 'done' }
        'SessionEnd' { $state = 'gone' }
        default { exit 0 }
    }
    $body = @{ id = "$($event.session_id)"; agent = 'Claude Code'; project = "$(Split-Path $event.cwd -Leaf)"; title = $title; detail = $detail; state = $state }
    Invoke-RestMethod -Method Post -Uri 'http://127.0.0.1:4790/agent' -Headers @{ 'X-MonnyNotch-Key' = $settings.LocalApiKey } -ContentType 'application/json; charset=utf-8' -Body ($body | ConvertTo-Json -Compress) -TimeoutSec 2 | Out-Null
}
catch { }
exit 0
