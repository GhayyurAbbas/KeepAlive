using System;
using System.IO;
using System.Linq;
using System.Text;

namespace KeepAlive.Tray
{
    /// <summary>
    /// Follows new Teams' local log for the status it shows (see <see cref="TeamsLog"/>). Reads only what was added
    /// since the last look, keeps only the status, and never writes or sends anything.
    /// </summary>
    sealed class TeamsWatcher
    {
        static readonly string LogDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Packages\MSTeams_8wekyb3d8bbwe\LocalCache\Microsoft\MSTeams\Logs");
        /// <summary>How far back to look in a log seen for the first time; Teams writes its status every 5 minutes.</summary>
        const int FirstLook = 512 * 1024;

        string? _file;
        long _position;

        /// <summary>The status Teams last wrote, such as "Available" or "Away"; null if unknown.</summary>
        public string? Availability { get; private set; }

        public void Read()
        {
            try
            {
                var newest = new DirectoryInfo(LogDirectory).EnumerateFiles("MSTeams_*.log")
                    .OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
                if (newest is null) { Availability = null; return; }
                if (newest.FullName != _file)
                {
                    // A log Teams started after we did is read from its start; otherwise just its end.
                    _position = _file is null ? Math.Max(0, newest.Length - FirstLook) : 0;
                    _file = newest.FullName;
                }
                if (newest.Length < _position) _position = 0;
                if (newest.Length == _position) return;

                using var stream = new FileStream(_file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                stream.Seek(_position, SeekOrigin.Begin);
                var buffer = new byte[Math.Min(stream.Length - _position, 8 * 1024 * 1024)];
                int read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
                // Stop at the last complete line; the rest is read next time, once Teams has finished it.
                int end = Array.LastIndexOf(buffer, (byte)'\n', read - 1);
                if (end < 0) return;
                _position += end + 1;
                if (TeamsLog.LastAvailability(Encoding.UTF8.GetString(buffer, 0, end + 1)) is { } availability)
                    Availability = availability;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        /// <summary>Forgets the status, e.g. when Teams has closed.</summary>
        public void Clear() => Availability = null;
    }
}
