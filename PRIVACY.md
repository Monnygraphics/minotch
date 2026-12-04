# MiNotch privacy policy

Last updated: 4 December 2026

MiNotch is a notch, dynamic island and dock for Windows, made by Bethwel Monny. It has no account, no
analytics, no ads and no server of its own. Almost everything it does stays on your PC.

## What stays on your PC

- Notifications: MiNotch shows other apps' notifications in its Notifications tab. The Microsoft Store
  version reads them through Windows' own notification permission, which you can turn off at any time in
  Settings > Privacy & security > Notifications. The download version reads the notification list Windows
  keeps for your account, read-only. Either way they are kept in memory only, the last 24, and are gone
  when MiNotch closes.
- Clipboard history: The last copies you make are kept in memory only, for up to 10 hours. Copies that
  password managers mark as private are skipped. Only snippets you pin are saved, on your PC.
- Shelf, reminders, to-dos, notes and settings are saved in your user folders on this PC.
- Claude sessions: If you use Claude Code, MiNotch reads its session files on this PC to show which
  sessions are working or waiting. It never reads key or credential files.
- Screenshots you take through MiNotch are saved to the folder you choose.

## What leaves your PC

- Weather: MiNotch asks Open-Meteo (open-meteo.com) for the weather at the city you set. Only the
  city's rough position is sent, never your exact location.
- Send to phone (only when you start it): your phone talks to MiNotch directly over your own Wi-Fi,
  using a fresh secret link that stops after 10 quiet minutes. Nothing goes through the internet.
- Local tools endpoint (off unless you switch it on): lets scripts on this same PC post messages to
  the island. It only listens on 127.0.0.1 and needs your secret key.

MiNotch collects no personal data and sends nothing to its maker.

## Contact

Questions: open an issue at https://github.com/Monnygraphics/minotch/issues
