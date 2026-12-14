using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace KeepAlive.Tray
{
    sealed class Settings
    {
        /// <summary>On or off, kept across restarts so a reboot doesn't silently turn KeepAlive off.</summary>
        public Status Status { get; set; } = Status.Off;
        public bool StartWithWindows { get; set; }
        public Rules Rules { get; set; } = new();
        public bool TrayHintShown { get; set; }
        /// <summary>Tell the user, when they're back from a break, how long they were away and whether they stayed available.</summary>
        public bool WelcomeBack { get; set; } = true;
        /// <summary>The breaks KeepAlive covered today, for the summary in the window.</summary>
        public Coverage Today { get; set; } = new();

        public static string Directory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KeepAlive");
        static string FilePath => Path.Combine(Directory, "settings.json");
        static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

        public static Settings Load()
        {
            try
            {
                var s = File.Exists(FilePath) ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json) : null;
                s ??= new Settings();
                s.Status ??= Status.Off;
                if (s.Status.Mode == Mode.On && s.Status.Since is null) s.Status = Status.On(DateTimeOffset.Now);
                s.Rules ??= new Rules();
                s.Rules.Breaks ??= new();
                if (s.Rules.ChatApps is null || s.Rules.ChatApps.Count == 0) s.Rules.ChatApps = [.. Rules.DefaultChatApps];
                s.Today ??= new();
                // Teams shows you as away after 5 minutes, so acting later than 4 would be too late.
                s.Rules.NudgeAfter = TimeSpan.FromSeconds(Math.Clamp(s.Rules.NudgeAfter.TotalSeconds, 15, 240));
                if (s.Rules.PauseBelowBattery is { } b) s.Rules.PauseBelowBattery = Math.Clamp(b, 1, 100);
                if (s.Rules.TurnOffAfter is { } t && t < TimeSpan.FromMinutes(15)) s.Rules.TurnOffAfter = TimeSpan.FromMinutes(15);
                // Shorter than Teams' own 5 minutes would make the rule pointless.
                if (s.Rules.CoverAwayUpTo is { } c && c < TimeSpan.FromMinutes(5)) s.Rules.CoverAwayUpTo = TimeSpan.FromMinutes(5);
                return s;
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                Log.Write($"Settings couldn't be read ({ex.Message}); using defaults.");
                return new Settings();
            }
        }

        public void Save()
        {
            try
            {
                System.IO.Directory.CreateDirectory(Directory);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Write($"Saving settings failed: {ex.Message}"); }
        }
    }

    sealed class Coverage
    {
        public DateOnly Date { get; set; }
        public int Breaks { get; set; }
        public TimeSpan Covered { get; set; }
    }

    static class Autostart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "KeepAlive";

        public static void Set(bool enabled)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true) ?? Registry.CurrentUser.CreateSubKey(RunKey);
                if (enabled) key.SetValue(Name, $"\"{Environment.ProcessPath}\" --tray");
                else key.DeleteValue(Name, throwOnMissingValue: false);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            { Log.Write($"Updating the startup entry failed: {ex.Message}"); }
        }
    }

    /// <summary>A small local log of when KeepAlive was turned on and off, and of problems.</summary>
    static class Log
    {
        static readonly object Gate = new();
        public static string FilePath => Path.Combine(Settings.Directory, "keepalive.log");

        public static void Write(string message)
        {
            lock (Gate)
            {
                try
                {
                    System.IO.Directory.CreateDirectory(Settings.Directory);
                    var info = new FileInfo(FilePath);
                    if (info.Exists && info.Length > 256 * 1024) File.Delete(FilePath);
                    File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}{Environment.NewLine}");
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
