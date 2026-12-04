# MiNotch for macOS: build prompt for an AI agent

> **Status: experimental, never run.** Written on 4 December 2026 without a Mac to test on. An agent
> (Claude Code, Codex, Grok CLI or similar) running on a Mac can follow it to build a native port.
> Start only when the person asks for it, and report honestly what works and what does not.

## Your task

Build **MiNotch for macOS**: a native Swift app that rebuilds the Windows MiNotch island (this repository)
for the Mac, with Mac APIs. Read the Windows source in `src/` for behaviour and sizes only; do not try
to run or translate the C# line by line. Put the Mac app in `ports/macos/MiNotch/`.

Before you start, check and tell the person:
- `sw_vers` shows macOS 14 or newer, and `xcodebuild -version` or `swift --version` works. If Xcode
  command-line tools are missing, ask them to install them (`xcode-select --install`); do not do it
  silently.
- Whether this Mac has a camera notch (`NSScreen.main?.safeAreaInsets.top > 0`). Both kinds must work.

## Stack

- Swift 5.9+, SwiftUI for the views, AppKit for the windows. Swift Package Manager executable target,
  bundled into `MiNotch.app` by a small `build.sh` (Info.plist with `LSUIElement = true` so there is no
  Dock icon, `NSAppleEventsUsageDescription` for media control).
- No third-party packages unless one is unavoidable; ask first.
- Ad-hoc sign the app (`codesign -s - --deep MiNotch.app`). Tell the person the first launch needs
  right-click > Open because the app is not notarised.

## What to build, in this order

Check each step works before the next. After each, take a screenshot (`screencapture -x`) and look at it.

1. **The island window.** A borderless, non-activating `NSPanel` (`.nonactivatingPanel`, level
   `.statusBar` or higher, `collectionBehavior` `.canJoinAllSpaces, .stationary, .fullScreenAuxiliary`),
   transparent background, centred at the top of the main screen.
   - Notched Mac: the resting island sits exactly over the camera notch (width from
     `auxiliaryTopLeftArea` / `auxiliaryTopRightArea`), black, so it looks like the notch itself.
   - Other Macs: a thin line at the top centre, 190 x 5 pt.
   - Opens when the mouse rests at the top centre for 150 ms (global `mouseMoved` monitor plus a tracking
     area), closes 380 ms after the mouse leaves, unless clicked to hold.
2. **Look.** Dark glass `#0E0D0C` at 55 % opacity over an `NSVisualEffectView` (`.hudWindow`, behind
   window), 1 pt hairline `rgba(212,175,55,0.28)`, gold accent `#D4AF37`, corner radius 24 open,
   card width 396 pt, tab bar of icons (SF Symbols) at the top. Spring animation on open and close.
3. **Activity pill.** While a timer runs or a Claude session is active, a 22 pt tall pill replaces the
   line: Claude light (red `#FF453A` pulse when a session needs you, gold pulse while working, a five
   second breath while idle) and the time left (digits, or an hourglass in a filling ring that turns over
   every 30 s). Hovering the light opens the AI agents tab; the timer opens the Clock tab.
4. **Clock tab.** Time and date, countdown timer (1, 5, 10, 25 min chips, start, pause, reset), alarm
   (HH:mm, rings with a sound and a held alert), calculator (x and % work, Enter copies the result).
   Timers survive a restart (save end time to settings).
5. **Music tab.** Now playing with art, title, artist, play/pause, next, previous, seek.
   macOS 15.4 and later block the private MediaRemote framework for third-party apps, so use AppleScript
   / ScriptingBridge for Music and Spotify (asks for Automation permission once), and say in the tab
   when another player is not supported.
6. **AI agents tab (Claude Code).** Read `~/.claude/sessions/*.json` every 3 s: fields `pid`,
   `sessionId`, `cwd`, `name`, `status` (`busy` means working) and `hostSessionId` (`local_...` when the
   session lives in the Claude desktop app). A session whose process is gone is dropped. "Needs you" =
   idle with a tool call still waiting in its transcript (see `src/Services/ClaudeSessions.cs`). Clicking
   a session opens `claude://code/continue?session=<hostSessionId>`; if that does nothing on the Mac,
   bring the Claude app forward instead. Never read key or credential files.
7. **Clipboard tab.** Poll `NSPasteboard.general.changeCount` twice a second, keep the last 12 copies for
   10 hours in memory, skip anything marked `org.nspasteboard.ConcealedType` or `TransientType`
   (password managers), let the person pin snippets (saved to settings).
8. **Shelf tab.** Drop files on the island to park them, drag them back out, double-click to open.
9. **Controls tab.** Output volume and mute (CoreAudio), battery and charging (IOKit
   `IOPSCopyPowerSourcesInfo`), Wi-Fi on/off and network name (CoreWLAN; the name needs Location
   permission, so ask), Do Not Disturb shortcut, screenshot (`screencapture -i` to a folder, then onto the
   shelf). Leave brightness and Bluetooth out unless a public API works; say so in the report.
10. **Pop-ups.** Volume, mute, charger in or out, track change, timer done: the island grows briefly to a
    300 x 38 pill, then returns.
11. **Settings window.** A normal SwiftUI window: start at login (`SMAppService.mainApp`), island on
    screen of choice, hover delay, timer style, which tabs show, weather city (Open-Meteo, rough position
    only), quiet mode, Quit. Settings live in
    `~/Library/Application Support/MiNotch/settings.json`.
12. **Menu bar item** with Open island, Settings, Quit.

## Leave out on the Mac

- The bottom dock and taskbar hiding: macOS has its own Dock.
- Other apps' notifications: macOS has no public way to read them. The Notifications tab shows what
  MiNotch itself said.
- Send to phone, the game strip and the local tools endpoint, until the rest works.

## Finish

- `ports/macos/README.md`: how to build (`./build.sh`), how to open the first time, what works, what was
  left out and why.
- A short report to the person: each numbered step above marked works, partly, or not built, with the
  screenshots you took. Do not claim anything you did not see working.
