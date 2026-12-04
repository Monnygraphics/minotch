# MiNotch: Microsoft Store listing and submission

Everything Partner Center asks for, ready to paste. Screenshots are in `store/screenshots/` (1920 x 1080).

## 1. Register and reserve the name (Monny)

1. Go to https://developer.microsoft.com/en-us/store/register, choose **Get started for free**, then **Individual developer**.
   Sign in with your personal Microsoft account and verify with your ID card and a selfie.
2. In Partner Center: **Apps and games > New product > MSIX or PWA app**, reserve the name **MiNotch**.
3. Open **MiNotch > Product management > Product identity** and copy three values:
   - Package/Identity/Name
   - Package/Identity/Publisher (starts with `CN=`)
   - Package/Properties/PublisherDisplayName
4. Send those three to Claude, or set them yourself as GitHub repository variables
   `STORE_IDENTITY_NAME`, `STORE_PUBLISHER`, `STORE_PUBLISHER_DISPLAY`
   (github.com/Monnygraphics/minotch > Settings > Secrets and variables > Actions > Variables).

## 2. Build the package

Actions > **store package** > Run workflow (it also runs for every `v*` tag). It builds the package, installs
it on a test machine, checks MiNotch starts, and leaves **MiNotch-store-msix** in the run's artifacts.
Download it and unzip: `MiNotch-store.msix` is the file to upload. Microsoft signs it; you do not.

## 3. The submission

**Pricing and availability**: Free. All markets. Public.

**Properties**
- Category: Productivity (subcategory: none) or Utilities & tools
- Privacy policy URL: https://github.com/Monnygraphics/minotch/blob/master/PRIVACY.md
- Website: https://github.com/Monnygraphics/minotch
- Support contact: https://github.com/Monnygraphics/minotch/issues
- System requirements: Windows 10 version 2004 or later, Windows 11 recommended. Keyboard and mouse.
- Product declarations: tick "This app depends on non-Microsoft drivers or NT services": **no**.

**Age ratings**: answer the questionnaire: no violence, no user-generated content shared with others, no
purchases, no data shared with third parties. Expected result: 3+ / Everyone.

**Packages**: upload `MiNotch-store.msix`.

**Store listing (English)**

Product name: MiNotch

Short description:
> A notch, dynamic island and dock for Windows. Music, notifications, timers and your Claude sessions, one hover away at the top of the screen.

Description:
> MiNotch puts a small island at the top of your screen. At rest it is a thin line. Hover it and it opens into music, notifications, a clock, quick controls and more. Move away and it tucks itself back.
>
> When something is going on, a tiny pill stays at the top: a running timer, or a light that shows what Claude is doing (red when a session needs you, gold while it works). Click the light to jump straight to that session.
>
> There is also an optional dock for the bottom of the screen. It shows your pinned and open apps with live window previews, and it takes the Windows taskbar's place while MiNotch runs. Quit MiNotch and the taskbar comes back as it was.
>
> MiNotch has no account, ads or tracking, and your notifications, clipboard and files never leave your PC.

What's new in this version:
> First Store release. Activity pill for timers and Claude, Clock tab with timer, alarm and calculator, and a new icon.

Product features (one per line):
- Music at the top: album art, sound waves, play, skip and seek
- Your apps' notifications in one place
- Clock tab: timer, alarm and calculator
- Focus timer with an hourglass or digits, kept across restarts
- See which Claude sessions are working, done or waiting for you
- Quick controls: Wi-Fi, Bluetooth, microphone, volume, brightness
- Shelf: park files and drag them out again
- Clipboard history kept in memory, with pinned snippets
- Optional dock with live window previews
- Quick search for apps, settings and files
- Reminders, to-do list and world clock
- Send files to your phone over your own Wi-Fi

Search terms (up to 7): notch, dynamic island, dock, taskbar, music widget, focus timer, productivity

Screenshots, in this order, with captions:
1. `00-notch.png`: A notch that stays out of the way
2. `01-clock.png`: Time, timer, alarm and a calculator
3. `02-notifications.png`: Every notification in one place
4. `03-music.png`: Music at the top
5. `04-claude.png`: See what Claude is doing
6. `05-controls.png`: Quick controls

Store logos: use `assets/minotch-512.png` (resize to 300 x 300 if asked for a 1:1 box art).

**Submission options > Notes for certification** (paste):
> MiNotch is a full-trust desktop app (runFullTrust) because it draws an always-on-top island and an optional dock over other windows, reads media sessions and audio levels, and registers global hotkeys, none of which the UWP sandbox allows.
>
> userNotificationListener is used to show the user's own notifications in the island's Notifications tab, only after Windows' own consent prompt; nothing leaves the device.
>
> The dock is off on first run. If the user switches it on, the Windows taskbar is hidden while MiNotch runs and is always restored when MiNotch quits (tray > Quit, or Settings > General > Quit), crashes (a small guard process restores it), or when the user presses Ctrl+Alt+Shift+Backspace.
>
> To test: launch MiNotch, rest the mouse at the top centre of the screen to open the island, press Ctrl+Alt+` to open and close it.

**Restricted capability justification** (asked for runFullTrust): use the first paragraph of the notes above.
