using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Xml.Serialization;

namespace ZodiarkManager
{
    public enum ConsoleWindowMode { Minimized, Normal, Hidden }

    // Saved next to the exe as ZodiarkManager.settings.xml. Edited through the Settings dialog (a PropertyGrid).
    public class Settings
    {
        [Category("1. Paths"), Description("Root of the server checkout (contains 'Lobby Server', 'World Server', 'Map Server' and 'Data').")]
        public string ServerRoot { get; set; }

        [Category("1. Paths"), Description("Build configuration folder under bin (Debug or Release).")]
        public string BuildConfiguration { get; set; }

        [Category("1. Paths"), Description("Lua scripts source folder, relative to ServerRoot.")]
        public string ScriptsSource { get; set; }

        [Category("1. Paths"), Description("Folder for marker notes (one text file per day). Empty = 'notes' next to the manager.")]
        public string NotesFolder { get; set; }

        [Category("2. Ports"), Description("Lobby Server port.")]
        public int LobbyPort { get; set; }

        [Category("2. Ports"), Description("World Server port.")]
        public int WorldPort { get; set; }

        [Category("2. Ports"), Description("Map Server port.")]
        public int MapPort { get; set; }

        [Category("3. Database"), Description("MySQL host checked before starting the servers.")]
        public string MySqlHost { get; set; }

        [Category("3. Database"), Description("MySQL port.")]
        public int MySqlPort { get; set; }

        [Category("3. Database"), Description("Opened by the phpMyAdmin button.")]
        public string PhpMyAdminUrl { get; set; }

        [Category("4. Behaviour"), Description("How server console windows are shown when the manager starts them. In every mode the console opens without taking the focus from the window in front.")]
        public ConsoleWindowMode ConsoleWindow { get; set; }

        [Category("4. Behaviour"), Description("Restart a server automatically if it exits without being stopped from the manager (at most 3 times in 5 minutes). It doesn't cover a Map Server that crashed with its console waiting for Enter: that one is still running, so use Restart.")]
        public bool AutoRestartCrashed { get; set; }

        [Category("4. Behaviour"), Description("Seconds to wait for a server's port before reporting it as not listening. Start All waits this long for the Map Server before starting the World Server.")]
        public int StartupTimeoutSeconds { get; set; }

        [Category("4. Behaviour"), Description("Before starting the Map Server, offer to sync scripts and set the file log level to Debug if needed.")]
        public bool CheckBeforeMapStart { get; set; }

        [Category("4. Behaviour"), Description("When a new Map Server build is detected, set its file log level to Debug and sync the scripts without asking.")]
        public bool AutoFixAfterBuild { get; set; }

        [Category("4. Behaviour"), Description("Minimising the window hides it to the notification area.")]
        public bool MinimizeToTray { get; set; }

        [Category("4. Behaviour"), Description("Process name of the game client to watch (without .exe).")]
        public string GameClientProcess { get; set; }

        [Category("5. Logs"), Description("How much of each existing log file to load at startup, in kilobytes.")]
        public int InitialLogKilobytes { get; set; }

        [Category("5. Logs"), Description("Maximum log entries kept in memory (all servers together). When it is full, older packet dumps and pathfinding lines go first. The log files are not touched.")]
        public int MaxLogEntries { get; set; }

        [Browsable(false)] public int WindowX { get; set; }
        [Browsable(false)] public int WindowY { get; set; }
        [Browsable(false)] public int WindowWidth { get; set; }
        [Browsable(false)] public int WindowHeight { get; set; }
        [Browsable(false)] public bool WindowMaximized { get; set; }
        [Browsable(false)] public int SplitterDistance { get; set; }

        public Settings()
        {
            ServerRoot = "";   // found or chosen on first run
            BuildConfiguration = "Debug";
            ScriptsSource = @"Data\scripts";
            NotesFolder = "";
            LobbyPort = 54994;
            WorldPort = 54992;
            MapPort = 1989;
            MySqlHost = "127.0.0.1";
            MySqlPort = 3306;
            PhpMyAdminUrl = "http://localhost/phpmyadmin";
            ConsoleWindow = ConsoleWindowMode.Minimized;
            AutoRestartCrashed = false;
            StartupTimeoutSeconds = 60;
            CheckBeforeMapStart = true;
            AutoFixAfterBuild = false;
            MinimizeToTray = true;
            GameClientProcess = "ffxivgame";
            InitialLogKilobytes = 2048;
            MaxLogEntries = 150000;
            WindowWidth = 1400;
            WindowHeight = 900;
            WindowX = -1;
            WindowY = -1;
            SplitterDistance = 300;
        }

        // A server checkout has the three server project folders side by side.
        public static bool IsServerRoot(string path)
        {
            if (String.IsNullOrEmpty(path)) return false;
            try
            {
                return Directory.Exists(Path.Combine(path, "Map Server")) &&
                       Directory.Exists(Path.Combine(path, "World Server")) &&
                       Directory.Exists(Path.Combine(path, "Lobby Server"));
            }
            catch (Exception) { return false; }
        }

        // Looks for a server checkout around the panel: the panel's folder and each parent, and the folders directly inside each of them.
        // Several checkouts at the same level: the one with the most recently built Map Server wins.
        public static string DetectServerRoot()
        {
            int ignored;
            return DetectServerRoot(out ignored);
        }

        public static string DetectServerRoot(out int candidates)
        {
            candidates = 0;
            string dir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            for (int depth = 0; depth < 6 && !String.IsNullOrEmpty(dir); depth++)
            {
                if (IsServerRoot(dir)) { candidates = 1; return dir; }
                string best = null;
                DateTime bestTime = DateTime.MinValue;
                try
                {
                    foreach (string child in Directory.GetDirectories(dir))
                    {
                        if (!IsServerRoot(child)) continue;
                        candidates++;
                        DateTime t = LastMapBuild(child);
                        if (best == null || t > bestTime) { best = child; bestTime = t; }
                    }
                }
                catch (Exception) { }
                if (best != null) return best;
                dir = Path.GetDirectoryName(dir);
            }
            return null;
        }

        private static DateTime LastMapBuild(string root)
        {
            DateTime newest = DateTime.MinValue;
            try
            {
                string bin = Path.Combine(Path.Combine(root, "Map Server"), "bin");
                if (!Directory.Exists(bin)) return newest;
                foreach (string cfg in Directory.GetDirectories(bin))
                {
                    string exe = Path.Combine(cfg, "Map Server.exe");
                    if (File.Exists(exe))
                    {
                        DateTime t = File.GetLastWriteTime(exe);
                        if (t > newest) newest = t;
                    }
                }
            }
            catch (Exception) { }
            return newest;
        }

        public string ServerDir(string key)
        {
            return Path.Combine(ServerRoot, key + " Server");
        }

        public string BinDir(string key)
        {
            return Path.Combine(ServerDir(key), "bin", BuildConfiguration);
        }

        public string ExePath(string key)
        {
            return Path.Combine(BinDir(key), key + " Server.exe");
        }

        // The name of a day's log folder and notes file. The invariant culture matters: the servers always write the
        // ordinary (Gregorian) date, while Windows set to Thai, Arabic or Persian would give another year here.
        public static string DayName(DateTime day)
        {
            return day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public string LogPath(string key, DateTime day)
        {
            string dir = Path.Combine(BinDir(key), "logs", DayName(day));
            string own = Path.Combine(dir, key.ToLowerInvariant() + ".log");
            // The original Project Meteor calls the log of all three servers map.log, each in its own server's folder.
            string shared = Path.Combine(dir, "map.log");
            return !File.Exists(own) && File.Exists(shared) ? shared : own;
        }

        public string NLogConfigPath(string key)
        {
            return Path.Combine(BinDir(key), "NLog.config");
        }

        public string ScriptsSourceDir()
        {
            return Path.Combine(ServerRoot, ScriptsSource);
        }

        public string ScriptsBuildDir()
        {
            return Path.Combine(BinDir("Map"), "scripts");
        }

        public int Port(string key)
        {
            if (key == "Lobby") return LobbyPort;
            if (key == "World") return WorldPort;
            return MapPort;
        }

        public string NotesDir()
        {
            // Relative to the manager's folder, not to the current one, which a file dialog can change.
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, String.IsNullOrEmpty(NotesFolder) ? "notes" : NotesFolder);
        }

        private static readonly string[] PathFields = { "ServerRoot", "BuildConfiguration", "ScriptsSource", "NotesFolder" };

        // Removes the quotes that Explorer's "Copy as path" adds, and spaces around a path.
        public void TrimPaths()
        {
            foreach (string name in PathFields)
            {
                var p = typeof(Settings).GetProperty(name);
                p.SetValue(this, ((string)p.GetValue(this, null) ?? "").Trim(' ', '"'), null);
            }
        }

        // Returns the name of the first path setting that Windows can't use as a path, or null.
        public string InvalidPathField()
        {
            foreach (string name in PathFields)
                if (((string)typeof(Settings).GetProperty(name).GetValue(this, null) ?? "").IndexOfAny(Path.GetInvalidPathChars()) >= 0) return name;
            return null;
        }

        public static Settings Load(string path)
        {
            string error;
            bool locked;
            return Load(path, out error, out locked);
        }

        // Always returns usable settings. If the file is there but wasn't used, error says why; locked means the file
        // could not be opened (it may be fine), as opposed to a file with content that isn't valid.
        public static Settings Load(string path, out string error, out bool locked)
        {
            error = null;
            locked = false;
            if (!File.Exists(path)) return new Settings();

            byte[] raw = null;
            for (int i = 0; raw == null; i++)
            {
                try { raw = File.ReadAllBytes(path); }
                catch (Exception ex)
                {
                    // Another program (a virus scanner, a sync program) may hold the file for a moment.
                    if (i < 10) { Thread.Sleep(100); continue; }
                    error = ex.Message;
                    locked = true;
                    return new Settings();
                }
            }
            try
            {
                Settings s;
                using (MemoryStream ms = new MemoryStream(raw))
                    s = (Settings)new XmlSerializer(typeof(Settings)).Deserialize(ms);
                s.TrimPaths();
                // A path that can't work would stop the timers at every start: use the default for that field.
                for (string bad = s.InvalidPathField(); bad != null; bad = s.InvalidPathField())
                {
                    var p = typeof(Settings).GetProperty(bad);
                    p.SetValue(s, p.GetValue(new Settings(), null), null);
                }
                return s;
            }
            catch (Exception ex)
            {
                error = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return new Settings();
            }
        }

        // Returns null when saved, otherwise the reason it failed (for example a read-only folder).
        public string Save(string path)
        {
            string tmp = path + ".tmp";
            try
            {
                XmlSerializer xs = new XmlSerializer(typeof(Settings));
                using (FileStream fs = File.Create(tmp))
                {
                    xs.Serialize(fs, this);
                    fs.Flush(true); // on the disk before the swap, so a power cut can't leave an empty file
                }
                // Swap in one step so a failure can't leave no settings file at all.
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
                return null;
            }
            catch (Exception ex)
            {
                // Keep the new file if the swap failed half way and it is the only one left.
                try { if (File.Exists(path)) File.Delete(tmp); } catch (Exception) { }
                return ex.Message;
            }
        }
    }
}
