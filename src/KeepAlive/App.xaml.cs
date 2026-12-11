using System;
using System.Linq;
using System.Threading;
using System.Windows;
using WF = System.Windows.Forms;

namespace KeepAlive.Tray
{
    public partial class App : Application
    {
        /// <summary>Choices for "Keep me available for".</summary>
        internal static readonly (string Label, TimeSpan Duration)[] Durations =
        [
            ("30 minutes", TimeSpan.FromMinutes(30)),
            ("1 hour", TimeSpan.FromHours(1)),
            ("2 hours", TimeSpan.FromHours(2)),
            ("4 hours", TimeSpan.FromHours(4)),
            ("8 hours", TimeSpan.FromHours(8)),
        ];

        Mutex? _mutex;
        EventWaitHandle? _showEvent;
        WF.NotifyIcon? _tray;
        WF.ToolStripMenuItem? _statusItem, _onItem, _offItem, _startupItem;
        MainWindow? _win;
        Engine? _engine;
        Hotkey? _hotkey;
        Settings _settings = new();

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            _mutex = new Mutex(true, "KeepAlive_single_instance", out bool first);
            if (!first)
            {
                try { EventWaitHandle.OpenExisting("KeepAlive_show").Set(); } catch (WaitHandleCannotBeOpenedException) { }
                Shutdown();
                return;
            }

            DispatcherUnhandledException += (_, a) =>
            {
                Log.Write($"Unexpected error: {a.Exception}");
                a.Handled = true; // keep running; the error is in the log
            };

            _settings = Settings.Load();
            Autostart.Set(_settings.StartWithWindows);
            Log.Write($"KeepAlive started (v{typeof(App).Assembly.GetName().Version?.ToString(3)}); {(_settings.Status.IsOn ? "on" : "off")}.");

            _engine = new Engine(_settings);
            _hotkey = new Hotkey(Native.MOD_CONTROL | Native.MOD_ALT, 'K', "Ctrl+Alt+K");
            _hotkey.Pressed += () =>
            {
                _engine.Toggle();
                _tray?.ShowBalloonTip(1500, "KeepAlive", _engine.Status.IsOn ? "On: you'll stay available." : "Off.", WF.ToolTipIcon.None);
            };

            _win = new MainWindow(_settings, _engine, _hotkey);
            _win.SettingsChanged += RefreshTray;
            _win.HiddenToTray += () =>
            {
                if (_settings.TrayHintShown || _tray is null) return;
                _settings.TrayHintShown = true;
                _settings.Save();
                _tray.ShowBalloonTip(3000, "KeepAlive is still running", "Find it in the tray. Right-click the icon to turn it on or off, or to exit.", WF.ToolTipIcon.Info);
            };

            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "KeepAlive_show");
            new Thread(() =>
            {
                while (_showEvent.WaitOne()) Dispatcher.BeginInvoke(() => _win?.ShowAndFocus());
            }) { IsBackground = true, Name = "ShowListener" }.Start();

            BuildTray();
            _engine.Changed += RefreshTray;
            if (!e.Args.Contains("--tray")) _win.ShowAndFocus();
        }

        void BuildTray()
        {
            var menu = new WF.ContextMenuStrip();
            _statusItem = new WF.ToolStripMenuItem { Enabled = false };
            menu.Items.Add(_statusItem);
            menu.Items.Add(new WF.ToolStripSeparator());
            _onItem = new WF.ToolStripMenuItem("Keep me available", null, (_, _) => _engine!.Set(Status.On(DateTimeOffset.Now)));
            menu.Items.Add(_onItem);
            var forItem = new WF.ToolStripMenuItem("Keep me available for");
            foreach (var (label, duration) in Durations)
                forItem.DropDownItems.Add(label, null, (_, _) => _engine!.Set(Status.For(duration, DateTimeOffset.Now)));
            menu.Items.Add(forItem);
            _offItem = new WF.ToolStripMenuItem("Turn off", null, (_, _) => _engine!.Set(Status.Off));
            menu.Items.Add(_offItem);
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add("Open KeepAlive", null, (_, _) => _win?.ShowAndFocus());
            _startupItem = new WF.ToolStripMenuItem("Start with Windows", null, (_, _) =>
            {
                _settings.StartWithWindows = !_settings.StartWithWindows;
                _settings.Save();
                Autostart.Set(_settings.StartWithWindows);
                _win?.Refresh();
                RefreshTray();
            });
            menu.Items.Add(_startupItem);
            menu.Items.Add("Exit", null, (_, _) => ExitApp());

            _tray = new WF.NotifyIcon { ContextMenuStrip = menu, Visible = true };
            _tray.MouseClick += (_, a) => { if (a.Button == WF.MouseButtons.Left) _win?.ShowAndFocus(); };
            RefreshTray();
        }

        void RefreshTray()
        {
            if (_tray is null || _engine is null) return;
            var s = _engine.Status;
            _tray.Icon = !s.IsOn ? Icons.Off
                : _engine.Problem is not null ? Icons.Problem
                : _engine.Decision.Act == Act.Pause ? Icons.Paused
                : Icons.On;
            var text = $"KeepAlive: {StatusText.Title(_engine)}";
            _tray.Text = text.Length > 127 ? text[..127] : text; // the tooltip limit
            if (_statusItem is not null) _statusItem.Text = StatusText.Title(_engine);
            if (_onItem is not null) _onItem.Checked = s.Mode == Mode.On;
            if (_offItem is not null) _offItem.Enabled = s.IsOn;
            if (_startupItem is not null) _startupItem.Checked = _settings.StartWithWindows;
        }

        void ExitApp()
        {
            Log.Write("KeepAlive exited.");
            if (_tray is not null) { _tray.Visible = false; _tray.Dispose(); _tray = null; }
            if (_win is not null) { _win.ReallyClosing = true; _win.Close(); }
            _hotkey?.Dispose();
            _engine?.Dispose();
            Shutdown();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _tray?.Dispose();
            _mutex?.Dispose();
            base.OnExit(e);
        }
    }

    /// <summary>How the status is described in the window and the tray.</summary>
    static class StatusText
    {
        public static string Title(Engine engine)
        {
            var s = engine.Status;
            var d = engine.Decision;
            if (!s.IsOn) return "Off";
            if (d.Act == Act.Pause) return "Paused";
            if (s.Mode == Mode.Until && s.Until is { } u) return $"Keeping you available until {u.ToLocalTime():t}";
            if (d.Next is { } end) return $"Keeping you available until {When(end)}"; // the end of today's work hours
            return "Keeping you available";
        }

        public static string Detail(Engine engine)
        {
            var s = engine.Status;
            var d = engine.Decision;
            if (!s.IsOn) return "Windows and your apps behave as usual: after a few minutes away, Teams shows you as away.";
            if (engine.Problem is { } problem) return problem;
            if (d.Act == Act.Pause)
            {
                var resumes = d.Next is { } next ? $" KeepAlive resumes {When(next, withDay: true)}." : "";
                return d.Pause switch
                {
                    PauseReason.Locked => "The PC is locked, so apps show you as away until you unlock it.",
                    PauseReason.LowBattery => $"{d.Reason}, so apps may show you as away. KeepAlive resumes when you plug in.",
                    PauseReason.Break => $"On a break: apps show you as away.{resumes}",
                    PauseReason.LongAbsence => $"You've been away for {Policy.Format(engine.AwayFor)}, longer than a short break, " +
                                               "so apps show you as away. KeepAlive resumes when you're back.",
                    _ => $"Outside your work hours, so apps show you as away as usual.{resumes}",
                };
            }
            var detail = "Teams and other apps keep showing you as available, even when you step away.";
            if (s.Remaining(DateTimeOffset.Now) is { } left) detail += $" {Policy.Format(left)} left.";
            else if (d.Next is not null) detail += " After that, your work hours are over.";
            return detail;
        }

        /// <summary>"14:00" today, otherwise "Monday 09:00" (or "at 14:00" / "on Monday at 09:00" with <paramref name="withDay"/>).</summary>
        static string When(DateTime t, bool withDay = false)
        {
            bool today = t.Date == DateTime.Today;
            if (!withDay) return today ? t.ToString("t") : $"{t:dddd} {t:t}";
            if (today) return $"at {t:t}";
            return t.Date == DateTime.Today.AddDays(1) ? $"tomorrow at {t:t}" : $"on {t:dddd} at {t:t}";
        }
    }
}
