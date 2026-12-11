# Changelog

## 1.1.0 (unreleased)

- **Short breaks only**: a new rule that covers short breaks but not long absences. After a limit you choose
  (15 minutes to 2 hours since your own last keyboard or mouse input), apps show you as away. KeepAlive's
  own input doesn't count, so it never extends the limit itself.

## 1.0.0

First release.

- Keeps you Available in Teams, Slack, Zoom and other apps while you're away from your Windows PC, by
  resetting Windows' idle time with a zero-pixel mouse movement after a minute without input.
  The cursor never moves and no key is pressed.
- On until you turn it off, or for 30 minutes to 8 hours. Ctrl+Alt+K turns it on or off anywhere.
- Rules: work hours (any days, night shifts too), a daily break, a time limit, and pausing on low battery.
- Never works around a locked PC. Tells you, with an amber icon, when Windows refuses its input.
- No account, no network, no admin rights.
