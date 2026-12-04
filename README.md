# MonnyNotch

A notch / dynamic island for Windows, built from scratch as Monny's own version of the
notch apps (NotchPixel and others). A small dark glass pill at the top centre of the screen
that opens when you hover it. One look: Olympus Glass (dark glass, gold hairline, gold accents).

No code, art or fonts were taken from NotchPixel. Its licence forbids decompiling it, so
this was rebuilt from scratch using only its public feature list and how it behaves on screen.

Version 0.8. Made by Bethwel Monny. Free, MIT licence.

## Install (Windows 10 or 11)

1. Open the [latest release](../../releases/latest) and download `MonnyNotch-win-x64.zip`.
2. Unzip it anywhere, for example your Downloads folder.
3. Double-click `Install MonnyNotch.bat` (or right-click `install.ps1` > **Run with PowerShell**). No administrator rights, and nothing
   else to install. It copies the app to `%LOCALAPPDATA%\Programs\MonnyNotch`, adds it to the Start
   menu and starts it. The settings window opens on the first run.

Windows may warn about an unknown publisher, because the app is not code-signed. Click
**More info**, then **Run anyway**. If PowerShell refuses to run the script, open PowerShell in the
unzipped folder and run:

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

To remove it, run `uninstall.ps1` from `%LOCALAPPDATA%\Programs\MonnyNotch`.

Tips for the first run:

- The dock sits over the Windows taskbar until you switch on **Settings > Dock > Hide the Windows
  taskbar**. The taskbar always comes back when MonnyNotch quits or crashes, and
  Ctrl+Alt+Shift+Backspace brings it back at any time.
- Weather starts on Nairobi. Change the city in Settings.
- Using another notch app (NotchPixel and others)? Quit it first, or the two sit on top of each other.

## What it does

| Area | Details |
| --- | --- |
| Pill | Idle: 200 x 34. Playing: album art, live audio bars and a gold glow. Focus timer running: countdown. |
| Rests as a line | The default: only a thin strip at the top edge. A gold thread moves with sound, or shows focus time left. Rest the mouse there to open it over any window. |
| Pop-ups open Notifications | Rest on a pop-up and the island opens on the Notifications tab. |
| Bottom dock | One per monitor, fused to the bottom edge: Start, pins (first copied from NotchPixel), open apps, Wi-Fi, volume, battery, clock, notifications. The monitor you are working on hides its dock when a window needs the room; the bottom edge brings it back. Right-click to pin, unpin or close. Under the mouse the small icons swell gently, the bar edge rises, a name tag appears and open apps show live window previews. |
| Slim when covered | A maximised or full-screen window in front shrinks the island to a thin strip. Rest the mouse at the top centre to open it. |
| Hide until hover | Optional (tray menu). The island is invisible until the mouse rests at the top centre. Pop-ups still appear, then hide again. |
| Music | Now playing from any app that uses Windows media controls. Art, title, artist, wave progress (click to seek), previous / play-pause / next, volume. |
| Notifications | Your apps' notifications as they arrive (WhatsApp, mail, Phone Link, Chrome sites and the rest), plus what the island says. The last 24, newest first, in memory only. Read from the list Windows already keeps for you, so nothing to set up. |
| Shelf | Drop files on the island to park them. Drag them back out into any app, double-click to open. Survives restarts. |
| Clipboard history | Last 12 copies, kept 10 hours, in memory only unless pinned. Skips password managers that mark their copies private. |
| Controls | Wi-Fi and Bluetooth switches, mic mute, Quiet (silences MonnyNotch pop-ups), volume, brightness (hidden if the screen has no support), battery, output device, screenshot. |
| Screenshot | Opens the Windows snipping tool. A picture copied within 60 seconds is saved to the capture folder and added to the shelf. |
| Today | Date, weather (Open-Meteo, Nairobi by default), focus timer 25/5, CPU, memory, battery. |
| Pop-ups | Volume (scroll on the pill to change it), mic mute, Caps Lock, charger in/out, track change. |
| Hotkeys | Ctrl+Alt+` (backtick) open/close, Ctrl+Alt+Space play/pause, Ctrl+Alt+F focus timer. |
| Settings | A settings window (gear in the island or the tray): start with Windows, island and dock on or off, glass, accent colour, sizes, notch shape, behaviour, tabs, pop-ups, accessibility, weather city, screenshot folder. |
| Quick search | Ctrl+Space (Alt+Shift+Space if taken): apps, Windows settings pages, sums, and files through Everything when it is running. Ctrl+Enter shows the folder. |
| Calls | One big mute (Ctrl+Alt+M), how long the microphone has been in use and by which app, camera use, devices, level meter, camera check. |
| To-do and world clock | On the Today tab. The to-do list and the clock can be pinned to the desktop. |
| Launcher | Capture the whole screen, record with the Snipping Tool, six app slots, on the Tools tab. |
| Game strip | Processor, graphics, memory, network and clock, in full-screen apps or always (Ctrl+Alt+G). |
| To phone | Scan a code on the same Wi-Fi to fetch shelf files, send files back, and use media, volume, slide and lock buttons. Plain HTTP, a fresh secret each time, closes after 10 quiet minutes. |
| Music waves | Wave, zigzag, bars, dots or little flowers, moving with the sound. |
| Click to keep open | A click on the dock or the open island holds it until you click elsewhere. The dock can hide when covered, always, or never. |
| Claude sessions | Running Claude Code sessions with no setup (replaces the separate Claude Session Widget): needs you, working, idle. Click to jump to one. When Claude is minimised they step forward on the notch and the dock. |
| Several screens | A dock on each, and a notch on each: the others carry a stand-in that brings the island over. |
| Transparency | Settings > Look: very clear to dense. |
| AI agents | Claude Code sessions (or any script) as needs you, working or done. The pill and line say when one is waiting. |
| Reminders | 10 minutes to tomorrow, or a set time; once, daily, weekdays or weekly. Stays in the island with Snooze and Done. Saved on this PC. |
| Clipboard | Cards with filters (text, links, images, files). Pin the ones you reuse; pinned text is saved on this PC. |
| Shelf selection | Tick several files and drag them out together. |
| Themes | Glass (frosted as it opens), Black, Graphite, Midnight. The dock shows a running focus timer. |
| Tools | Snip to shelf, colour picker, screenshot folder, keep awake, quick note saved to Documents\MonnyNotch\notes.md. |
| Windows taskbar | Optional hiding, off by default. It returns on quit, after a crash (a small guard process), at the next start, from the tray, or with Ctrl+Alt+Shift+Backspace. |
| AI and scripts | Optional local endpoint for pop-ups and progress. See docs/AI-HOOKS.md. |
| Install | The build on the repository's Actions tab needs nothing installed: unzip, double-click Install MonnyNotch.bat. |
| Tray | Settings, open island, quick search, bring back the taskbar, quit. |

## Settings

Use the settings window. It saves to `%APPDATA%\MonnyNotch\settings.json`; quit MonnyNotch before
editing that file by hand, because it saves its own copy again on exit. Screenshots go to
Pictures\MonnyNotch unless you choose another folder.

## Build it yourself

Needs the .NET 8 SDK.

```powershell
dotnet publish src/MonnyNotch.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

```powershell
.\dist\MonnyNotch.exe
```

This build needs the .NET 8 Desktop Runtime. The release zip does not: it carries everything.
A new release is built by pushing a tag such as `v0.8.0`.

`MonnyNotch.exe --selftest <folder>` renders every island state to PNG and exits. The pictures
use made-up content, except the Controls tab and Today tab, which show this PC's real readings.

## Known limits

- With taskbar hiding off (the default), the dock sits on top of the Windows taskbar.
- The dock has no unread badges or hidden tray icons.
- The glass is a translucent dark fill with no blur behind it. Windows' acrylic effect covers a
  window's whole rectangle, and the island lives in a larger see-through window, so it was left out.
- Bluetooth shows on or off, not the name of the connected device.
- The Wi-Fi name is the Windows network profile name.

## Speed (measured with --bench on the author's PC, 4 December 2026)

Over repeated runs on a busy PC: ready 0.6 to 0.9 s after launch, tabs usually draw in under 50 ms
(single outliers of about 140 ms), file search 45 to 95 ms, 75 to 112 MB of memory in use, 0.5 to 1.0%
of one processor core when idle.

`MonnyNotch.exe --bench <file>` repeats these measurements and exits without saving settings.

## Gaps

What is still untested or not built, and the plan for each: [docs/GAPS.md](docs/GAPS.md).

