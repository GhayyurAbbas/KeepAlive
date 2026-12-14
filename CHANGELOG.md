# Changelog

## 1.2.0 (2026-12-14)

- **A new window** in the style of Windows 11 Settings: cards with toggle switches, details that open when a
  rule is on, and the status at the top.
- **Short breaks only**: a new rule that covers short breaks but not long absences. After a limit you choose
  (15 minutes to 2 hours since your own last keyboard or mouse input), apps show you as away. KeepAlive's
  own input doesn't count, so it never extends the limit itself.
- **Teams status**: the window shows the status new Teams shows you with, read from Teams' log on your PC,
  and warns if Teams shows you as away while KeepAlive is on. Nothing is sent anywhere.
- **Only while a chat app is running**: a new rule. Without Teams, Slack, Zoom or Webex open, KeepAlive pauses
  and your PC sleeps as usual.
- **Welcome back**: when you're back from a break of 5 minutes or more, a notification tells you how long you
  were away and whether you stayed available. The window shows today's total. You can turn it off.
- **Keep me available until** a time of day, from the window or the tray.
- **Command line**: `KeepAlive --on`, `--off`, `--toggle`, `--for 2h`, `--until 17:30`. A running KeepAlive
  is told; otherwise it starts in the tray. Handy for shortcuts, scripts and Task Scheduler.

## 1.0.0

First release.

- Keeps you Available in Teams, Slack, Zoom and other apps while you're away from your Windows PC, by
  resetting Windows' idle time with a zero-pixel mouse movement after a minute without input.
  The cursor never moves and no key is pressed.
- On until you turn it off, or for 30 minutes to 8 hours. Ctrl+Alt+K turns it on or off anywhere.
- Rules: work hours (any days, night shifts too), a daily break, a time limit, and pausing on low battery.
- Never works around a locked PC. Tells you, with an amber icon, when Windows refuses its input.
- No account, no network, no admin rights.
