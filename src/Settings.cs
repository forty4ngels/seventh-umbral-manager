using System;
using System.ComponentModel;
using System.IO;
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

        [Category("1. Paths"), Description("Folder for marker notes (one text file per day). Empty = 'notes' next to the panel.")]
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

        [Category("4. Behaviour"), Description("How server console windows are shown when the panel starts them. In every mode the console opens without taking the focus from the window in front. A server with the quiet start minimizes its own console as it starts, so Normal ends up minimized unless quiet_start=false is set in the [Console] section of that server's config file.")]
        public ConsoleWindowMode ConsoleWindow { get; set; }

        [Category("4. Behaviour"), Description("Restart a server automatically if it exits without being stopped from the panel (at most 3 times in 5 minutes).")]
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

        [Category("1. Paths"), Description("Full path of ffxivgame.exe, used for the panel's icon. Empty = find it automatically (running client, installed programs, usual folders).")]
        public string GameClientPath { get; set; }

        [Category("5. Logs"), Description("How much of each existing log file to load at startup, in kilobytes.")]
        public int InitialLogKilobytes { get; set; }

        [Category("5. Logs"), Description("Maximum log entries kept in memory (all servers together).")]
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
            GameClientPath = "";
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

        public string LogPath(string key, DateTime day)
        {
            return Path.Combine(BinDir(key), "logs", day.ToString("yyyy-MM-dd"), key.ToLowerInvariant() + ".log");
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
            if (!String.IsNullOrEmpty(NotesFolder)) return NotesFolder;
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "notes");
        }

        public static Settings Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    XmlSerializer xs = new XmlSerializer(typeof(Settings));
                    using (FileStream fs = File.OpenRead(path))
                        return (Settings)xs.Deserialize(fs);
                }
            }
            catch (Exception)
            {
                // A broken settings file falls back to defaults; it is rewritten on the next save.
            }
            return new Settings();
        }

        // Returns null when saved, otherwise the reason it failed (for example a read-only folder).
        public string Save(string path)
        {
            string tmp = path + ".tmp";
            try
            {
                XmlSerializer xs = new XmlSerializer(typeof(Settings));
                using (FileStream fs = File.Create(tmp))
                    xs.Serialize(fs, this);
                // Swap in one step so a failure can't leave no settings file at all.
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
                return null;
            }
            catch (Exception ex)
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
                return ex.Message;
            }
        }
    }
}
