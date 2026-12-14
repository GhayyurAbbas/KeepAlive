using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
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

        /// <summary>Where a second KeepAlive.exe (e.g. "KeepAlive --for 2h") passes its command line to the running one.</summary>
        static readonly string PipeName = $"KeepAlive_{Process.GetCurrentProcess().SessionId}";

        Mutex? _mutex;
        WF.NotifyIcon? _tray;
        WF.ToolStripMenuItem? _statusItem, _onItem, _offItem, _startupItem;
        MainWindow? _win;
        Engine? _engine;
        Hotkey? _hotkey;
        Settings _settings = new();

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            var command = CommandLine.Parse(e.Args, DateTimeOffset.Now);
            if (command.Help)
            {
                MessageBox.Show(command.Error is { } error ? $"{error}\n\n{CommandLine.Help}" : CommandLine.Help, "KeepAlive",
                    MessageBoxButton.OK, command.Error is null ? MessageBoxImage.Information : MessageBoxImage.Warning);
                Shutdown(command.Error is null ? 0 : 2);
                return;
            }

            _mutex = new Mutex(true, "KeepAlive_single_instance", out bool first);
            if (!first)
            {
                Forward(e.Args);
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

            new Thread(Listen) { IsBackground = true, Name = "CommandListener" }.Start();

            BuildTray();
            _engine.Changed += RefreshTray;
            _engine.CameBack += absence =>
            {
                if (_settings.WelcomeBack) _tray?.ShowBalloonTip(5000, "Welcome back", StatusText.Welcome(absence), WF.ToolTipIcon.None);
            };
            if (command.ChangesStatus) Run(command, announce: false);
            else if (!command.Tray) _win.ShowAndFocus();
        }

        /// <summary>Does what a command line asks, from this start or forwarded by a second KeepAlive.exe.</summary>
        void Run(Command command, bool announce)
        {
            if (_engine is null) return;
            if (command.Toggle) _engine.Toggle();
            else if (command.Set is { } status) _engine.Set(status);
            else
            {
                if (!command.Tray) _win?.ShowAndFocus();
                return;
            }
            if (announce) _tray?.ShowBalloonTip(1500, "KeepAlive", StatusText.Title(_engine) + ".", WF.ToolTipIcon.None);
        }

        /// <summary>Passes this command line to the KeepAlive that's already running.</summary>
        static void Forward(string[] args)
        {
            try
            {
                using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
                pipe.Connect(3000);
                using var writer = new StreamWriter(pipe);
                writer.Write(string.Join("\n", args));
            }
            catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException) { }
        }

        /// <summary>Receives command lines from <see cref="Forward"/>. Only processes of the same user can connect.</summary>
        void Listen()
        {
            while (true)
            {
                try
                {
                    using var pipe = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly);
                    pipe.WaitForConnection();
                    using var reader = new StreamReader(pipe);
                    var text = reader.ReadToEnd();
                    string[] args = text.Length == 0 ? [] : text.Split('\n');
                    Dispatcher.BeginInvoke(() =>
                    {
                        var command = CommandLine.Parse(args, DateTimeOffset.Now);
                        if (!command.Help) Run(command, announce: true);
                    });
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException ex)
                {
                    Log.Write($"Can't receive commands from other KeepAlive.exe starts: {ex.Message}");
                    return;
                }
            }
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
            var untilItem = new WF.ToolStripMenuItem("Keep me available until");
            untilItem.DropDown.Opening += (_, _) =>
            {
                // The next few whole hours, worked out when the menu opens.
                untilItem.DropDownItems.Clear();
                var next = DateTime.Today.AddHours(DateTime.Now.Hour + 1);
                for (int i = 0; i < 6; i++)
                {
                    var at = next.AddHours(i);
                    untilItem.DropDownItems.Add(at.ToString("t"), null,
                        (_, _) => _engine!.Set(Status.UntilTime(TimeOnly.FromDateTime(at), DateTimeOffset.Now)));
                }
            };
            untilItem.DropDownItems.Add("..."); // so the arrow shows before the first opening
            menu.Items.Add(untilItem);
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
                    PauseReason.NoChatApp => "No chat app is running (Teams, Slack, Zoom, Webex), so there's nobody to stay available for. " +
                                             "KeepAlive resumes when one starts.",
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

        /// <summary>What Teams shows, from its log, or null if Teams isn't running. Warns when it doesn't match what KeepAlive is doing.</summary>
        public static (string Text, bool Warning)? Teams(Engine engine)
        {
            if (engine.TeamsAvailability is not { } a) return null;
            if (engine.Covering && TeamsLog.IsAway(a))
                return ($"Teams shows you as {TeamsLog.Describe(a)}. If you didn't choose that in Teams, it should switch back within a minute or two.", true);
            return ($"Teams shows you as {TeamsLog.Describe(a)}.", false);
        }

        /// <summary>"Today: 3 breaks covered, 47 min in all.", or null if none.</summary>
        public static string? Today(Coverage today) =>
            today.Date == DateOnly.FromDateTime(DateTime.Now) && today.Breaks > 0
                ? $"Today: {today.Breaks} {(today.Breaks == 1 ? "break" : "breaks")} covered, {Policy.Format(today.Covered)} in all."
                : null;

        public static string Welcome(Absence a) =>
            a.Fully ? $"You were away for {Policy.Format(a.Duration)} and stayed available."
            : a.Covered < TimeSpan.FromMinutes(1) ? $"You were away for {Policy.Format(a.Duration)}. KeepAlive was paused, so apps showed you as away."
            : $"You were away for {Policy.Format(a.Duration)}. KeepAlive kept you available for the first {Policy.Format(a.Covered)}, " +
              "then apps showed you as away.";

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
