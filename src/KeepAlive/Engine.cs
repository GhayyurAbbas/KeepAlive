using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;

namespace KeepAlive.Tray
{
    /// <summary>
    /// Checks the PC's state every few seconds and does what <see cref="Policy"/> decides.
    /// Runs on the UI thread, which keeps the "stay awake" request alive for as long as the app runs.
    /// </summary>
    sealed class Engine : IDisposable
    {
        static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(10);

        readonly Settings _settings;
        readonly DispatcherTimer _timer;
        bool _locked;
        // Input times (see Native.LastInputTick): the user's last own input, and KeepAlive's last nudge.
        uint _userInputTick = Native.LastInputTick();
        uint? _nudgeTick;
        readonly Tracker _tracker = new();
        readonly TeamsWatcher _teams = new();

        public Status Status => _settings.Status;
        public bool Locked => _locked;
        public DateTimeOffset? LastNudge { get; private set; }
        /// <summary>Time since the user's own last keyboard or mouse input, not counting KeepAlive's.</summary>
        public TimeSpan AwayFor => Native.Since(_userInputTick);
        /// <summary>What the last check decided.</summary>
        public Decision Decision { get; private set; }
        /// <summary>Why KeepAlive couldn't do its job at the last attempt, or null when it could.</summary>
        public string? Problem { get; private set; }

        /// <summary>Whether a chat app (<see cref="Rules.ChatApps"/>) was running at the last check.</summary>
        public bool ChatAppRunning { get; private set; }
        /// <summary>The status new Teams shows, read from its local log; null when Teams isn't running or unknown.</summary>
        public string? TeamsAvailability => _teams.Availability;
        /// <summary>KeepAlive is keeping the user available right now (on, not paused, and its input works).</summary>
        public bool Covering => Decision.Act is Act.Hold or Act.Nudge && Problem is null;

        /// <summary>Raised after every check and every change of status.</summary>
        public event Action? Changed;
        /// <summary>Raised when the user is back from an absence KeepAlive covered at least in part.</summary>
        public event Action<Absence>? CameBack;

        public Engine(Settings settings)
        {
            _settings = settings;
            _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = CheckEvery };
            _timer.Tick += (_, _) => Check();
            SystemEvents.SessionSwitch += OnSessionSwitch;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            _timer.Start();
            Check();
        }

        public void Set(Status status)
        {
            _settings.Status = status;
            _settings.Save();
            Problem = null;
            Log.Write(status.Mode switch
            {
                Mode.On => "Turned on.",
                Mode.Until => $"Turned on until {status.Until?.ToLocalTime():t}.",
                _ => "Turned off.",
            });
            Check();
        }

        public void Toggle() => Set(Status.IsOn ? KeepAlive.Status.Off : KeepAlive.Status.On(DateTimeOffset.Now));

        /// <summary>Applies changed rules right away instead of at the next check.</summary>
        public void RulesChanged()
        {
            _settings.Save();
            Check();
        }

        public void Check()
        {
            var now = DateTimeOffset.Now;
            uint last = Native.LastInputTick();
            if (last != _nudgeTick) _userInputTick = last; // newer than KeepAlive's own input, so it's the user's
            ChatAppRunning = AnyRunning(_settings.Rules.ChatApps, out bool teams);
            if (teams) _teams.Read(); else _teams.Clear();
            var conditions = new Conditions(now, Native.Since(last), _locked, BatteryPercent(), AwayFor, ChatAppRunning);
            var decision = Policy.Decide(Status, conditions, _settings.Rules);
            bool wasPaused = Decision.Act == Act.Pause;
            if (decision.Act == Act.Pause && (!wasPaused || decision.Reason != Decision.Reason)) Log.Write($"Paused: {decision.Reason}.");
            else if (wasPaused && decision.Act is Act.Hold or Act.Nudge) Log.Write("Resumed.");
            Decision = decision;
            switch (decision.Act)
            {
                case Act.Expire:
                    Log.Write($"{decision.Reason}.");
                    Set(KeepAlive.Status.Off);
                    return;
                case Act.Release:
                case Act.Pause:
                    Native.StayAwake(false);
                    Problem = null;
                    break;
                case Act.Hold:
                    Native.StayAwake(true);
                    break;
                case Act.Nudge:
                    Native.StayAwake(true);
                    Nudge(now);
                    break;
            }
            if (_tracker.Observe(now, AwayFor, Covering) is { } absence) Back(absence);
            Changed?.Invoke();
        }

        void Back(Absence absence)
        {
            Log.Write(absence.Fully
                ? $"Back after {Policy.Format(absence.Duration)}, covered throughout."
                : $"Back after {Policy.Format(absence.Duration)}, covered for {Policy.Format(absence.Covered)}.");
            var today = DateOnly.FromDateTime(DateTime.Now);
            if (_settings.Today.Date != today) _settings.Today = new Coverage { Date = today };
            _settings.Today.Breaks++;
            _settings.Today.Covered += absence.Covered;
            _settings.Save();
            CameBack?.Invoke(absence);
        }

        /// <summary>Whether any of these processes runs in this session; <paramref name="teams"/> tells about new Teams.</summary>
        static bool AnyRunning(System.Collections.Generic.IEnumerable<string> names, out bool teams)
        {
            var chatApps = names.ToHashSet(StringComparer.OrdinalIgnoreCase);
            bool any = false;
            teams = false;
            foreach (var p in Process.GetProcesses())
            {
                using (p)
                {
                    if (p.SessionId != Session) continue;
                    if (p.ProcessName.Equals("ms-teams", StringComparison.OrdinalIgnoreCase)) teams = true;
                    if (chatApps.Contains(p.ProcessName)) any = true;
                }
            }
            return any;
        }

        static readonly int Session = Process.GetCurrentProcess().SessionId;

        /// <summary>Charge left while on battery; null when plugged in, without a battery, or unknown.</summary>
        static int? BatteryPercent()
        {
            var p = System.Windows.Forms.SystemInformation.PowerStatus;
            if (p.PowerLineStatus != System.Windows.Forms.PowerLineStatus.Offline) return null;
            if (p.BatteryChargeStatus.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery)) return null;
            float f = p.BatteryLifePercent; // 0–1, or 255 when unknown
            return f is >= 0 and <= 1 ? (int)Math.Round(f * 100) : null;
        }

        async void Nudge(DateTimeOffset now)
        {
            bool sent = Native.NudgeInput();
            // Windows may accept the input yet drop it, e.g. when an app running as administrator is in front.
            // So check that the idle time actually went back to zero.
            await Task.Delay(150);
            uint tick = Native.LastInputTick();
            bool worked = sent && Native.Since(tick) < TimeSpan.FromSeconds(1);
            if (worked) _nudgeTick = tick;
            string? problem = worked ? null
                : "Windows didn't accept KeepAlive's input, so apps may show you as away. " +
                  "This happens when an app running as administrator is in front; switch to another window.";
            if (problem != Problem) Log.Write(problem ?? "Input accepted again.");
            Problem = problem;
            if (worked) LastNudge = now;
            Changed?.Invoke();
        }

        // SystemEvents may call these on its own thread; checks must run on the UI thread (see the class summary).
        void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
        {
            bool? locked = e.Reason switch
            {
                SessionSwitchReason.SessionLock => true,
                SessionSwitchReason.SessionUnlock => false,
                _ => null,
            };
            if (locked is { } l) _timer.Dispatcher.BeginInvoke(() => { _locked = l; Check(); });
        }

        void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode is PowerModes.Resume or PowerModes.StatusChange) _timer.Dispatcher.BeginInvoke(Check); // an "until" time may have passed while asleep, or the PC was plugged in
        }

        public void Dispose()
        {
            _timer.Stop();
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            Native.StayAwake(false);
        }
    }
}
