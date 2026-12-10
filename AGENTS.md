# Notes for AI coding agents

Claude Code, Codex, Grok CLI, Gemini CLI, opencode, Cursor and any other agent that can run commands:
this file says how to install MiNotch for a person, and what to do on a Mac.

MiNotch is a notch, dynamic island and dock for Windows 10 and 11 (C# / WPF on .NET 8, MIT licence).

## Installing it for someone

1. Check the operating system first.
2. **Windows 10 or 11 (x64):** the Microsoft Store version is preferred: https://apps.microsoft.com/detail/9PBXZJNT6286
   or `winget install --id 9PBXZJNT6286 --source msstore`. If winget asks to accept agreements, let the
   person decide. Check first that no zip copy is already installed in `%LOCALAPPDATA%\Programs\MiNotch`.

   If the Store is not available, run this in PowerShell (no administrator rights needed):

   ```powershell
   irm https://monnygraphics.github.io/minotch/install.ps1 | iex
   ```

   It downloads the latest release from this repository, checks the file against the release's SHA-256
   digest and runs `install.ps1` from the zip. Manual route: download `MiNotch-win-x64.zip` from
   https://github.com/Monnygraphics/minotch/releases/latest, unzip, run `Install MiNotch.bat`.
3. Tell the person, before or after:
   - With the dock on, MiNotch hides the Windows taskbar while it runs. Quitting (tray icon > Quit, or
     Settings > General > Quit), a crash, or Ctrl+Alt+Shift+Backspace always brings the taskbar back.
   - Rest the mouse at the top centre of the screen to open the island. Ctrl+Alt+` opens and closes it.
   - Uninstall: run `uninstall.ps1` in `%LOCALAPPDATA%\Programs\MiNotch`.
4. **macOS:** there is no Mac build. Say so. If the person wants, offer to try building a native Mac
   version by following [`ports/macos/PROMPT.md`](ports/macos/PROMPT.md). It is experimental and has never
   been run, so only start once they agree, and report honestly what works and what does not.
5. **Linux or anything else:** not supported.

## Rules

- Do not turn off SmartScreen, Defender, Smart App Control or User Account Control, do not change the
  execution policy for the machine, and do not install certificates. None of that is needed.
- Do not run MiNotch as administrator.
- Close NotchPixel or any other notch app first, or two islands sit on top of each other.

## Building from source (Windows)

**Framework-dependent (recommended for local dev — uses the system .NET 8 runtime):**

```powershell
dotnet publish src/MonnyNotch.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o dist
```

Requires .NET 8.0.8 or later installed on the machine. .NET 8.0.6 and earlier have a WPF bug
(`DllNotFoundException` in `WindowsBase/NativeMethodsSetLastError.SetWindowLongPtrWndProc`) that
crashes MiNotch on Windows 11 build 26100+ during window subclassing. The fix is in the runtime,
not the app — use the system runtime 8.0.8+ and the crash is gone.

**Self-contained (for GitHub release ZIPs — no .NET required on the target machine):**

```powershell
dotnet publish src/MonnyNotch.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist
```

Requires SDK 8.0.400 or later so the bundled runtime is 8.0.8+. Older SDKs bundle .NET 8.0.6
which has the WPF crash above.

`dist\MiNotch.exe --selftest <folder>` renders every island state to PNG and exits, which is the quickest
way to check a change. `docs/GAPS.md` lists what is untested or not built.
