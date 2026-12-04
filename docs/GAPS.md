# Gaps, and the plan for each

How a gap is closed: reproduce or measure it, fix it, prove it (selftest, `--bench`, or a script),
commit, push. Anything not proven stays listed here.

## Closed in 0.4 (4 December 2026)

| Gap | Fix | Proof |
| --- | --- | --- |
| Memory 190 MB | Software drawing, trim after start | `--bench`: about 80 MB |
| Idle processor 2.3% | Windows reports volume and window changes; timers stop at rest | `--bench`: about 0.5% |
| Slow first file search | Everything is asked once at start | `--bench`: about 50 to 100 ms |
| No way for AI tools to speak | Local endpoint on 127.0.0.1 with a secret key | 200 with key, 401 without, 403 from a web page |
| Fixed shortcuts | Chosen in Settings > Keys | selftest render |
| No search without Everything | Own index of the person's folders | build only |
| No tools for making things | Tools tab: snip, colour picker, captures, keep awake, quick note | selftest render |
| Needs .NET installed, no installer | GitHub Actions self-contained build with install and uninstall scripts | see the Actions tab |

## Closed in 0.5

| Gap | Fix | Proof |
| --- | --- | --- |
| No AI agent view | Agents tab fed by a Claude Code hook | endpoint 200/401/403/400; hook sends the expected request |
| No reminders | Reminders tab with snooze, done, repeat | selftest render |
| Plain clipboard list | Cards, filters, pinned snippets | selftest render |
| One shelf file at a time | Tick and drag together | selftest render; the drag needs a hands-on test |
| One look | Four themes and frosted glass on open | build only for frosted glass |

## Closed in 0.6

| Gap | Fix | Proof |
| --- | --- | --- |
| Taskbar guard never exercised | Run with the taskbar visible | hidden, app killed, taskbar returned, no state file left |
| No call tab | Calls tab and mic shortcut | selftest render with this PC's real devices |
| No to-do, world clock, pinned widgets | Today tab and desktop widgets | selftest render; pinning needs a hands-on test |
| No launcher or recording | Tools tab: screen, record, six slots | selftest render; recording needs a hands-on test |
| No game strip | CPU, GPU, memory, network, clock | selftest render with live readings |
| No send to phone or remote | Local page with QR code | page, download, upload, key and wrong-secret checks pass on this PC; QR decodes to the exact address |
| Not installed | Installed for this user, starts with Windows | verified before restart |

## Closed in 0.9

| Gap | Fix | Proof |
| --- | --- | --- |
| Mirror other apps' notifications | Sparse package identity via `installer/pkg/AppxManifest.xml` + `enable-notifications.ps1` (self-signed cert, `Add-AppxPackage -ExternalLocation`), then `UserNotificationListener` in `src/Notifications/NotificationBridge.cs`; `TryStartNotificationBridgeAsync()` wires live notifications into the Notes history | build only; hands-on test requires the sparse package to be registered first |
| Installer blocked by PowerShell execution policy on friends' machines | `installer/Install MonnyNotch.bat` runs `powershell -ExecutionPolicy Bypass`; `install.ps1` now has SmartScreen guidance at the top | build only |

## Open: needs a hands-on test

| Item | How to test |
| --- | --- |
| Panic key Ctrl+Alt+Shift+Backspace | Switch taskbar hiding on, press it |
| Start with Windows | Switch on, restart |
| Colour picker on two screens, quick note typing, dock play button | Use them |
| Hover, clicks, drag and drop | Use them |

## Open: not built

| Item | Plan | Blocker |
| --- | --- | --- |
| No "unknown publisher" warning for others | Code-signing certificate | Costs money |
| Dock unread badges and hidden tray icons | Host the notification area | Large; badges depend on notification mirroring |
| Switching the default speaker or microphone from the island | Needs an undocumented Windows interface | Change opens Windows sound settings |
| Phone trackpad and keyboard | Needs an encrypted connection first | Over plain HTTP anyone on the network could capture the secret and type on the PC |
| Frame rate and temperatures on the game strip | Later | FPS needs a permission group; temperatures need a driver |
| Live liquid glass that bends what is behind | GPU capture and shader | Large; today it is one blurred picture per opening |
| Countdown, currency, photo widgets | More cards | Not started |
| OBS control and our own recorder | OBS WebSocket, Windows capture APIs | Not started; recording uses the Snipping Tool |
| Alt-Tab ring, live wallpaper, game FPS strip | Later | Not started |
| Cover exclusive full-screen games | Not possible for an ordinary window | Windows |
