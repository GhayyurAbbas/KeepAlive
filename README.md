<p align="center"><img src="assets/logo-256.png" width="96" alt=""></p>

<h1 align="center">KeepAlive</h1>

<p align="center"><b>Stay "Available" in Microsoft Teams, Slack and Zoom when you step away from your Windows PC.</b></p>

<p align="center">
  <a href="https://github.com/GhayyurAbbas/KeepAlive/releases/latest"><img src="https://img.shields.io/github/v/release/GhayyurAbbas/KeepAlive" alt="Latest release"></a>
  <a href="https://github.com/GhayyurAbbas/KeepAlive/actions/workflows/ci.yml"><img src="https://github.com/GhayyurAbbas/KeepAlive/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue" alt="MIT license"></a>
</p>

KeepAlive is a small tray app for Windows 10 and 11. Turn it on, and your status stays green while you
grab a coffee, read a printout, or wait for a long build. Turn it off, and everything behaves as usual.

- **Nothing moves.** It never moves your cursor, never presses a key, never touches your windows.
- **Only when you're away.** It does nothing while you're using the PC, and acts only after a minute without input.
- **Works with any app.** Teams (new and classic), Slack, Zoom, Outlook, Webex: anything that goes by Windows' idle time.
- **On for a while, until a time, or until you stop it.** Keep available for 30 minutes to 8 hours, until 17:30,
  or until you turn it off.
- **Shows what Teams shows.** The window reads your status from new Teams' log on your PC and warns you if
  Teams shows you as away while KeepAlive is on.
- **"Welcome back."** After a break of 5 minutes or more, it tells you how long you were away and whether you
  stayed available, and keeps a total for the day.
- **Rules, so it's never on when it shouldn't be:**
  - **Short breaks only**: covers coffee breaks and reading, not long absences. After the limit you choose
    (15 minutes to 2 hours since your own last input), apps show you as away as usual.
  - **Only while a chat app is running**: without Teams, Slack, Zoom or Webex open, your PC sleeps as usual.
  - **Work hours**, e.g. Sun–Thu 9:00–18:00. Outside them you show as away as usual, even if you forget KeepAlive is on.
  - **A daily break**, e.g. 13:00–14:00 for lunch.
  - **A time limit**, so it turns itself off after a few hours (when you don't use work hours).
  - **Battery guard**: pauses on battery below a level you choose.
- **Ctrl+Alt+K** turns it on or off from anywhere, and a [command line](#command-line) lets shortcuts, scripts
  and Task Scheduler do the same.
- **No account, no network, no admin rights.** No sign-in to Microsoft 365, nothing sent anywhere.

<p align="center"><img src="assets/screenshot.png" width="480" alt="The KeepAlive window in the style of Windows 11 Settings: keeping you available, Teams shows you as Available, and rules as cards with toggle switches"></p>

## How it works

Teams doesn't learn that you're away from a server. It asks Windows how long it has been since the last
keyboard or mouse input, and after 5 minutes it shows you as away. Setting your status to "Available" in
Teams doesn't change this.

While KeepAlive is on, it checks that idle time every 10 seconds. Once it passes a minute, KeepAlive sends
Windows a mouse movement of **zero pixels**. Windows counts it as input and resets the idle time, so Teams
keeps you available, but the cursor stays exactly where it is. KeepAlive also asks Windows not to sleep
or turn the display off while it's on.

When KeepAlive is off, it sends nothing and lets Windows apply its power settings again.

## Good to know

- **Your PC stays unlocked while KeepAlive is on**, because the lock screen goes by the same idle time.
  If you leave your PC where others can reach it, lock it (Win+L). KeepAlive never unlocks a locked PC.
  While it's locked, apps show you as away.
- **Check your workplace's rules.** Some employers don't allow tools that change presence.
- **Apps running as administrator.** If one is in front, Windows ignores KeepAlive's input. KeepAlive
  notices this, turns its icon amber and tells you, so you aren't shown as away without knowing.
- **"Keep me available for…" ignores work hours and breaks.** It's an explicit request, so it does what you
  asked. Low battery and a locked PC still pause it.
- **More than one break?** The window shows one; add more to `Rules.Breaks` in `%LOCALAPPDATA%\KeepAlive\settings.json`.

## Privacy

- **Nothing is sent anywhere.** KeepAlive makes no network connections, has no account and no telemetry.
- **Teams status** is read from new Teams' log file on your PC. Only the lines with your status are read, and
  only the latest status is kept, in memory.
- **What it stores**, all in `%LOCALAPPDATA%\KeepAlive\`:
  - `settings.json`: your rules, and today's total of breaks and covered time.
  - `keepalive.log`: when it turned on, off, paused or resumed, how long your breaks were, and errors.
- **Start with Windows** adds an entry under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.

## Install

**winget**, built into Windows 10 and 11:

```powershell
winget install GhayyurAbbas.KeepAlive
```

`winget upgrade GhayyurAbbas.KeepAlive` gets new versions.

**Scoop:**

```powershell
scoop install https://raw.githubusercontent.com/GhayyurAbbas/KeepAlive/main/packaging/scoop/keepalive.json
```

**Or download** the zip for your PC from the [latest release](https://github.com/GhayyurAbbas/KeepAlive/releases/latest),
unzip it anywhere and run `KeepAlive.exe`:

| Download | For |
|---|---|
| `KeepAlive-<version>-win-x64.zip` | Most PCs |
| `KeepAlive-<version>-win-arm64.zip` | ARM PCs (Snapdragon) |
| `KeepAlive-<version>-win-x64-net10-runtime.zip` | Small download, if you have the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) |

`SHA256SUMS.txt` in each release lets you check the download.

Settings and a short log live in `%LOCALAPPDATA%\KeepAlive`. To uninstall, turn off "Start with Windows",
exit KeepAlive from the tray, and delete the exe and that folder.

**Build from source** with the [.NET 10 SDK](https://dotnet.microsoft.com/download):

```powershell
git clone https://github.com/GhayyurAbbas/KeepAlive
cd KeepAlive
dotnet run --project src/KeepAlive -c Release
```

## Command line

```powershell
KeepAlive --on              # keep me available until I turn it off
KeepAlive --off
KeepAlive --toggle
KeepAlive --for 2h          # also 30m, 1h30m, 90
KeepAlive --until 17:30     # also 5:30pm
```

If KeepAlive is running, it's told what to do; otherwise it starts in the tray. Add `--tray` to start it
without opening the window. For example, a Task Scheduler task at 8:55 on weekdays running
`KeepAlive --until 17:30` keeps you available for the working day.

## FAQ

**Teams still shows me as Away.**
Check the KeepAlive window. It says why it isn't acting: off, outside your work hours, on a break, the PC is
locked, or the battery is low. If the icon is amber, an app running as administrator is in front and Windows
ignores KeepAlive's input; switch to another window. Teams also shows you as away when the PC is locked or asleep.

**Will it keep me "Available" during a meeting or when I set "Do not disturb"?**
KeepAlive doesn't change the status you set. It only stops Teams from switching you to Away because you're idle.

**How does KeepAlive know my Teams status?**
New Teams writes your status to a log file on your PC (under `%LOCALAPPDATA%\Packages\MSTeams_8wekyb3d8bbwe`).
KeepAlive reads only the lines with your status, keeps nothing but the latest one, and sends nothing
anywhere. Classic Teams doesn't write this, so the window shows nothing for it.

**Why does Windows show a SmartScreen warning?**
Releases aren't code-signed yet, so Windows doesn't know the publisher. Click **More info → Run anyway**,
or build it from source. Code signing is planned.

**Is it allowed at my job?**
That depends on your employer. KeepAlive doesn't hide itself; check your workplace's rules before using it.

**Why not just use a mouse jiggler?**
Jigglers move the cursor (which you notice, and which can disturb what's on screen) and run until you stop them.
KeepAlive moves nothing, does nothing while you're using the PC, and knows your work hours and breaks,
so you never stay "Available" at night because you forgot to turn it off.

## How it's built

`src/KeepAlive.Core` holds `Policy`, which decides what to do at any moment from what you asked for, your
rules and the PC's state. It's plain code with unit tests. `src/KeepAlive` is the WPF tray app that feeds it
the idle time, lock state and battery, and does what it decides.

## Roadmap

See [docs/ROADMAP.md](docs/ROADMAP.md) and the [changelog](CHANGELOG.md).

## License

[MIT](LICENSE)
