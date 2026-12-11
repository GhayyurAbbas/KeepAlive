# Roadmap

## M0: Proof ✅

- A zero-pixel mouse movement through `SendInput` resets `GetLastInputInfo` (idle 15 s → 0.06 s), and the
  cursor doesn't move. Tested on Windows 11 (build 26300).

## M1: Tray app ✅ (v0.1.0)

- Tray icon: green dot when on, grey ring when off, amber when Windows refuses the input.
- Modes: off, on until turned off, on for 30 minutes to 8 hours.
- Ctrl+Alt+K turns it on or off from anywhere.
- Start with Windows (off by default). The on/off state survives restarts.
- Keeps the PC awake and the display on while on. Stops while the PC is locked.
- Checks that every input actually reset the idle time, and says so when it didn't.
- `Policy` (what to do at any moment) is plain code with unit tests.

## M2: Smarter than a mouse jiggler ✅

What existing jigglers don't do:

- **Work hours** (any days, including Sun–Thu weeks and night shifts past midnight). Outside them,
  "On" pauses and you show as away as usual, even if you forget to turn it off.
- **Breaks** (e.g. 13:00–14:00): apps show you as away during lunch.
- **Time limit**: "On" turns itself off after 2–12 hours. Not used with work hours, which already end each day.
- **Battery guard**: pauses on battery below a set level, resumes when plugged in.
- "Keep me available for…" ignores work hours and breaks: it's an explicit request.
- The window and tray say why KeepAlive is paused and when it resumes; the tray icon becomes a green ring.
- All rules are decided in `Policy` and covered by unit tests.

## M3: Release (v1.0.0)

- ✅ App icon (`assets/logo.svg`, generated into `KeepAlive.ico` by `assets/make-icon.ps1`).
- ✅ Release workflow: on a `v*` tag, tests, publishes single-file builds (win-x64, win-arm64, and a small
  build for the .NET 10 runtime), zips them with `SHA256SUMS.txt` and creates the GitHub release.
  Signs through SignPath automatically once it's configured.
- ✅ winget and Scoop manifests in `packaging/` (hashes filled in from the release).
- ✅ README with screenshot, install options and FAQ; changelog; issue templates.
- ✅ Published: [v1.0.0 release](https://github.com/GhayyurAbbas/KeepAlive/releases/tag/v1.0.0), winget PR [microsoft/winget-pkgs#503518](https://github.com/microsoft/winget-pkgs/pull/503518) (in review).
- ⏳ Code signing (apply to SignPath Foundation, as for Kenma).

## Later

- Remember the last "Keep me available for" choice.
- Several breaks in the window, not only in settings.json.
- Show the status in the tray tooltip with the time it resumes.
