using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace KeepAlive.Tray
{
    public partial class MainWindow : Window
    {
        readonly Settings _settings;
        readonly Engine _engine;
        readonly DispatcherTimer _clock;
        readonly ToggleButton[] _dayButtons;
        bool _loading;

        /// <summary>Choices for work hours and breaks: every half hour.</summary>
        static readonly TimeOnly[] Times = Enumerable.Range(0, 48).Select(i => new TimeOnly(i / 2, i % 2 * 30)).ToArray();
        static readonly int[] LimitHours = [2, 4, 6, 8, 10, 12];
        static readonly int[] CoverMinutes = [15, 30, 45, 60, 90, 120];
        static readonly int[] BatteryLevels = [10, 20, 30, 40, 50];

        internal event Action? SettingsChanged;
        internal event Action? HiddenToTray;
        internal bool ReallyClosing { get; set; }

        internal MainWindow(Settings settings, Engine engine, Hotkey hotkey)
        {
            InitializeComponent();
            _settings = settings;
            _engine = engine;
            Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(Icons.On.Handle, Int32Rect.Empty,
                System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());

            foreach (var (label, _) in App.Durations) DurationBox.Items.Add(label);
            DurationBox.Items.Add("Until");
            DurationBox.SelectedIndex = 1;
            foreach (var t in Times) UntilBox.Items.Add(t.ToString("t"));
            UntilBox.SelectedIndex = TimeIndex(new TimeOnly(17, 0));
            HotkeyKeys.Text = hotkey.Text;
            HotkeyText.Text = hotkey.Registered
                ? "Turns KeepAlive on or off from anywhere."
                : "Taken by another app, so use the tray icon to turn KeepAlive on or off.";

            // Day buttons in the order of the user's week (Sunday or Monday first).
            var first = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
            _dayButtons = Enumerable.Range(0, 7).Select(i =>
            {
                var day = (DayOfWeek)(((int)first + i) % 7);
                var b = new ToggleButton
                {
                    Content = CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedDayName(day),
                    Tag = day, MinWidth = 52, Margin = new Thickness(0, 0, 4, 4),
                };
                b.Checked += Rules_Changed;
                b.Unchecked += Rules_Changed;
                DaysPanel.Children.Add(b);
                return b;
            }).ToArray();
            foreach (var box in new[] { WorkStartBox, WorkEndBox, BreakStartBox, BreakEndBox })
                foreach (var t in Times) box.Items.Add(t.ToString("t"));
            foreach (var h in LimitHours) LimitBox.Items.Add($"{h} hours");
            foreach (var m in CoverMinutes) CoverBox.Items.Add(Policy.Format(TimeSpan.FromMinutes(m)));
            foreach (var p in BatteryLevels) BatteryBox.Items.Add($"{p}%");
            LoadRules();

            _engine.Changed += () => { if (IsVisible) Refresh(); };
            // Keeps "2 min ago" and the time left current while the window is open.
            _clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _clock.Tick += (_, _) => Refresh();
            IsVisibleChanged += (_, _) => { if (IsVisible) _clock.Start(); else _clock.Stop(); };
            Refresh();
        }

        internal void ShowAndFocus()
        {
            Refresh();
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        internal void Refresh()
        {
            var s = _engine.Status;
            StatusTitle.Text = StatusText.Title(_engine);
            StatusDetail.Text = StatusText.Detail(_engine);
            // Same look as the tray icon: filled when working, a ring when off or paused.
            var c = !s.IsOn ? Icons.Grey : _engine.Problem is not null ? Icons.Amber : Icons.Green;
            var brush = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
            bool paused = s.IsOn && _engine.Problem is null && _engine.Decision.Act == Act.Pause;
            bool filled = s.IsOn && !paused;
            StatusDot.Fill = filled ? brush : Brushes.Transparent;
            StatusDot.Stroke = brush;
            StatusDot.StrokeThickness = filled ? 0 : 2.5;
            // Segoe Fluent Icons: checkmark, warning, pause, power.
            StatusGlyph.Text = !s.IsOn ? "\uE7E8" : _engine.Problem is not null ? "\uE7BA" : paused ? "\uE769" : "\uE73E";
            StatusGlyph.Foreground = filled ? Brushes.White : brush;
            ToggleButton.Content = s.IsOn ? "Turn off" : "Keep me available";

            if (StatusText.Teams(_engine) is { } teams)
            {
                TeamsText.Text = teams.Text;
                TeamsText.SetResourceReference(TextBlock.ForegroundProperty,
                    teams.Warning ? "SystemFillColorCautionBrush" : "TextFillColorSecondaryBrush");
                TeamsText.Visibility = Visibility.Visible;
            }
            else TeamsText.Visibility = Visibility.Collapsed;
            var today = StatusText.Today(_settings.Today);
            TodayText.Text = today;
            TodayText.Visibility = today is null ? Visibility.Collapsed : Visibility.Visible;

            if (s.IsOn && _engine.LastNudge is { } last)
            {
                LastNudge.Text = $"Last kept you active {Policy.Format(DateTimeOffset.Now - last)} ago.";
                LastNudge.Visibility = Visibility.Visible;
            }
            else LastNudge.Visibility = Visibility.Collapsed;

            StartupCheck.IsChecked = _settings.StartWithWindows;
            WelcomeCheck.IsChecked = _settings.WelcomeBack;
        }

        /// <summary>Shows the saved rules. Rules that are off show sensible values to start from.</summary>
        void LoadRules()
        {
            _loading = true;
            var r = _settings.Rules;
            CoverCheck.IsChecked = r.CoverAwayUpTo is not null;
            CoverBox.SelectedIndex = Nearest(CoverMinutes, r.CoverAwayUpTo?.TotalMinutes ?? 30);
            ChatAppCheck.IsChecked = r.OnlyWhileChatAppRuns;

            var hours = r.WorkHours ?? WorkHours.Default;
            WorkHoursCheck.IsChecked = r.WorkHours is not null;
            foreach (var b in _dayButtons) b.IsChecked = hours.Days.Contains((DayOfWeek)b.Tag);
            WorkStartBox.SelectedIndex = TimeIndex(hours.Hours.Start);
            WorkEndBox.SelectedIndex = TimeIndex(hours.Hours.End);

            var brk = r.Breaks.FirstOrDefault() ?? new TimeRange(new TimeOnly(13, 0), new TimeOnly(14, 0));
            BreakCheck.IsChecked = r.Breaks.Count > 0;
            BreakStartBox.SelectedIndex = TimeIndex(brk.Start);
            BreakEndBox.SelectedIndex = TimeIndex(brk.End);

            LimitCheck.IsChecked = r.TurnOffAfter is not null;
            LimitBox.SelectedIndex = Nearest(LimitHours, r.TurnOffAfter?.TotalHours ?? 8);
            BatteryCheck.IsChecked = r.PauseBelowBattery is not null;
            BatteryBox.SelectedIndex = Nearest(BatteryLevels, r.PauseBelowBattery ?? 20);
            _loading = false;
            UpdateRuleControls();
        }

        void Rules_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            var r = _settings.Rules;
            r.CoverAwayUpTo = CoverCheck.IsChecked == true ? TimeSpan.FromMinutes(CoverMinutes[CoverBox.SelectedIndex]) : null;
            r.OnlyWhileChatAppRuns = ChatAppCheck.IsChecked == true;
            r.WorkHours = WorkHoursCheck.IsChecked == true
                ? new WorkHours(_dayButtons.Where(b => b.IsChecked == true).Select(b => (DayOfWeek)b.Tag).ToArray(),
                    new TimeRange(Times[WorkStartBox.SelectedIndex], Times[WorkEndBox.SelectedIndex]))
                : null;
            // Only the first break is shown here; more can be added in settings.json and are kept.
            var others = r.Breaks.Skip(1).ToList();
            r.Breaks = BreakCheck.IsChecked == true
                ? [new TimeRange(Times[BreakStartBox.SelectedIndex], Times[BreakEndBox.SelectedIndex]), .. others]
                : others;
            r.TurnOffAfter = LimitCheck.IsChecked == true ? TimeSpan.FromHours(LimitHours[LimitBox.SelectedIndex]) : null;
            r.PauseBelowBattery = BatteryCheck.IsChecked == true ? BatteryLevels[BatteryBox.SelectedIndex] : null;
            UpdateRuleControls();
            _engine.RulesChanged();
        }

        void UpdateRuleControls()
        {
            CoverBox.IsEnabled = CoverCheck.IsChecked == true;
            bool work = WorkHoursCheck.IsChecked == true;
            WorkHoursPanel.Visibility = work ? Visibility.Visible : Visibility.Collapsed;
            BreakPanel.Visibility = BreakCheck.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            // Work hours already end every day, so the time limit only applies without them.
            LimitCheck.IsEnabled = !work;
            LimitBox.IsEnabled = !work && LimitCheck.IsChecked == true;
            LimitDescription.Text = work
                ? "Not needed while work hours are on: they end every day."
                : "Turns KeepAlive off by itself, in case you forget.";
            BatteryBox.IsEnabled = BatteryCheck.IsChecked == true;
        }

        static int TimeIndex(TimeOnly t) => Math.Clamp(t.Hour * 2 + (t.Minute >= 30 ? 1 : 0), 0, Times.Length - 1);

        static int Nearest(int[] options, double value) =>
            Array.IndexOf(options, options.OrderBy(o => Math.Abs(o - value)).First());

        void Toggle_Click(object sender, RoutedEventArgs e) => _engine.Toggle();

        bool UntilChosen => DurationBox.SelectedIndex == App.Durations.Length;

        void Duration_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (UntilBox is not null) UntilBox.Visibility = UntilChosen ? Visibility.Visible : Visibility.Collapsed;
        }

        void StartFor_Click(object sender, RoutedEventArgs e)
        {
            if (DurationBox.SelectedIndex < 0) return;
            _engine.Set(UntilChosen
                ? Status.UntilTime(Times[UntilBox.SelectedIndex], DateTimeOffset.Now)
                : Status.For(App.Durations[DurationBox.SelectedIndex].Duration, DateTimeOffset.Now));
        }

        void Welcome_Click(object sender, RoutedEventArgs e)
        {
            _settings.WelcomeBack = WelcomeCheck.IsChecked == true;
            _settings.Save();
        }

        void Startup_Click(object sender, RoutedEventArgs e)
        {
            _settings.StartWithWindows = StartupCheck.IsChecked == true;
            _settings.Save();
            Autostart.Set(_settings.StartWithWindows);
            SettingsChanged?.Invoke();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (!ReallyClosing)
            {
                e.Cancel = true;
                Hide();
                HiddenToTray?.Invoke();
            }
            base.OnClosing(e);
        }
    }
}
