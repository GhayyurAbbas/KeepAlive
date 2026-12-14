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

## The plan: match every competitor, then go further

Competitors checked in December 2026: Move Mouse, Mouse Jiggler, Caffeine (Zhorn), PowerToys Awake (free);
Stay Green, Neverawayteams (paid); Teams Stay Active and similar browser extensions.

### What they have that KeepAlive still needs (parity)

| Feature | Who has it | Plan |
|---|---|---|
| ✅ Command line: `--on`, `--off`, `--for 2h`, `--until 17:30`, `--toggle` (talks to the running copy) | Mouse Jiggler, Caffeine | v1.2 |
| ✅ Keep available **until a time** (e.g. until 17:30), not only for a duration | PowerToys Awake, Caffeine | v1.2 |
| Different hours per day (e.g. a short Thursday), several breaks in the window | Move Mouse (schedules, blackouts) | v1.3 |
| Adjustable timing (how soon after you stop it acts) | Mouse Jiggler, Move Mouse | v1.3 |
| Keyboard fallback (invisible F15 key) for setups that ignore mouse input | Caffeine | v1.3 |
| Run a program or script when it turns on or off | Move Mouse | v1.4 |
| Microsoft Store, Chocolatey and a Scoop bucket, besides winget | Move Mouse, Mouse Jiggler | v1.2–v1.3 |
| Code-signed releases (no SmartScreen warning) | — | when SignPath approves |

Deliberately **not** copied: working while the PC is locked (Move Mouse) and an "undetectable mode"
(Neverawayteams). KeepAlive stays visible and never works around the lock screen.

### What none of them do (KeepAlive's own)

1. ✅ **Short breaks only** (v1.2). Covers coffee breaks and reading, not long absences: after a limit you
   choose (15 min – 2 h since your own last input), apps show you as away. KeepAlive tells its own input
   apart from yours, so its nudges never extend the limit.
2. ✅ **Teams status check** (v1.2). Reads the new Teams client's local log to show your real Teams status in
   the window, and warns when Teams shows you as Away even though KeepAlive is on. Local only.
3. ✅ **Only while a chat app is running** (v1.2). Act only when Teams, Slack or Zoom is open; otherwise let the
   PC sleep as usual.
4. ✅ **"Welcome back" summary** (v1.2). When you return: "You were away 18 min and stayed Available." Plus how
   long KeepAlive covered you today. Nothing is hidden from you.
5. **Days off** (v1.3). Skip public holidays and leave days, from a list or a calendar (.ics) file.
6. **Honest by design.** Open source, visible in the tray, no network, never works around the lock screen,
   and a log of everything it did. Positioning, not code, but no paid competitor can say the same.

## Later

- Remember the last "Keep me available for" choice.
- Show the status in the tray tooltip with the time it resumes.
- macOS version (Stay Green and Wavy cover Mac); only if there's demand.
