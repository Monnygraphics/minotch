# Letting scripts and AI tools talk to the notch

Switch on **Settings > AI > Let tools on this PC post to the island**. The endpoint listens on
`127.0.0.1:4790` only, and every request needs the secret key from your settings file.

## From any script

```powershell
.\tools\notch.ps1 -Title "Export finished" -Text "reel-07.mp4 is ready"
```

```powershell
.\tools\notch.ps1 -Label "Rendering" -Percent 40
```

A progress of 100 shows "Finished". A job that stops reporting is dropped after ten minutes.

## AI agents tab (Claude Code)

The tab shows each session as needs you, working or done, and a click brings its window forward.
Add this to `~/.claude/settings.json` yourself, then start a new session:

```json
{
  "hooks": {
    "UserPromptSubmit": [ { "hooks": [ { "type": "command", "command": "pwsh -NoProfile -File \"C:\\path\\to\\monny-notch\\tools\\agent-hook.ps1\"" } ] } ],
    "PreToolUse": [ { "matcher": "*", "hooks": [ { "type": "command", "command": "pwsh -NoProfile -File \"C:\\path\\to\\monny-notch\\tools\\agent-hook.ps1\"" } ] } ],
    "Notification": [ { "hooks": [ { "type": "command", "command": "pwsh -NoProfile -File \"C:\\path\\to\\monny-notch\\tools\\agent-hook.ps1\"" } ] } ],
    "Stop": [ { "hooks": [ { "type": "command", "command": "pwsh -NoProfile -File \"C:\\path\\to\\monny-notch\\tools\\agent-hook.ps1\"" } ] } ],
    "SessionEnd": [ { "hooks": [ { "type": "command", "command": "pwsh -NoProfile -File \"C:\\path\\to\\monny-notch\\tools\\agent-hook.ps1\"" } ] } ]
  }
}
```

`tools/agent-hook.ps1` sends only your prompt's first line, the folder name and the tool name, to 127.0.0.1.
Other agents can post the same shape to `/agent`:
`{"id": "...", "project": "...", "title": "...", "detail": "...", "state": "working | needs | done | gone"}`

## Claude Code: pop-ups only (simpler)

To be told when Claude Code finishes or needs you, add this to `~/.claude/settings.json` yourself.
MiNotch never edits that file.

```json
{
  "hooks": {
    "Stop": [
      { "hooks": [ { "type": "command", "command": "pwsh -NoProfile -File \"C:\\path\\to\\monny-notch\\tools\\notch.ps1\" -Title \"Claude finished\"" } ] }
    ],
    "Notification": [
      { "hooks": [ { "type": "command", "command": "pwsh -NoProfile -File \"C:\\path\\to\\monny-notch\\tools\\notch.ps1\" -Title \"Claude needs you\"" } ] }
    ]
  }
}
```

## Raw requests

| Request | Body | Result |
| --- | --- | --- |
| `POST /notify` | `{"title": "...", "text": "..."}` | A pop-up, kept in Notifications |
| `POST /progress` | `{"label": "...", "percent": 0-100}` | Percent in the pill and the line |
| `GET /ping` | | 200 if listening |

Header on every request: `X-MiNotch-Key` (the old `X-MiNotch-Key` also works): <key>`. Requests from web browsers are refused.
