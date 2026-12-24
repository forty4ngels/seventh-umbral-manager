using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ZodiarkManager
{
    // ZodiarkManager.exe --selftest [report]: checks parsing and detection against the real files without opening a window.
    public static class SelfTest
    {
        public static int Run(Settings settings, string settingsError, string reportPath)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Zodiark Manager self-test " + DateTime.Now);
            sb.AppendLine("Server root: " + settings.ServerRoot + (Settings.IsServerRoot(settings.ServerRoot) ? "" : "  (NOT a server checkout)"));
            sb.AppendLine("Server checkout found near the manager: " + (Settings.DetectServerRoot() ?? "none"));
            sb.AppendLine("Version " + MainForm.Version);
            sb.AppendLine();
            int result = 0;
            if (settingsError != null)
            {
                sb.AppendLine("Settings file FAILED to load, default settings are used: " + settingsError);
                sb.AppendLine();
                result = 2;
            }
            try
            {
                string[] keys = { "Lobby", "World", "Map" };
                ListeningPorts ports = ListeningPorts.Now();

                foreach (string k in keys)
                {
                    sb.AppendLine("== " + k);
                    sb.AppendLine("  exe:      " + settings.ExePath(k) + (File.Exists(settings.ExePath(k)) ? "" : "  (MISSING)"));
                    string log = settings.LogPath(k, DateTime.Now);
                    sb.AppendLine("  log:      " + log + (File.Exists(log) ? "  (" + new FileInfo(log).Length.ToString("N0") + " bytes)" : "  (no log today)"));
                    sb.AppendLine("  nlog:     " + (NLogLevel.Read(settings.NLogConfigPath(k)) ?? "n/a") + (NLogLevel.AutoReload(settings.NLogConfigPath(k)) ? ", autoReload" : ""));
                    sb.AppendLine("  port " + settings.Port(k) + ": " + (ports.Any(settings.Port(k)) ? "listening" : "not listening"));
                    ServerController c = new ServerController(k, settings);
                    c.TryAttach();
                    c.Poll(ports);
                    sb.AppendLine("  process:  " + (c.IsAlive ? "running, PID " + c.Proc.Id + ", started " + c.StartTime.ToString("HH:mm:ss") : "not running"));

                    // Parse the whole of today's log.
                    LogStore store = new LogStore();
                    store.MaxEntries = int.MaxValue;
                    LogTailer t = new LogTailer(k, day => settings.LogPath(k, day));
                    DateTime t0 = DateTime.Now;
                    int lines = t.Poll(store, long.MaxValue);
                    double ms = (DateTime.Now - t0).TotalMilliseconds;
                    sb.AppendLine("  parsed " + lines.ToString("N0") + " lines into " + store.Entries.Count.ToString("N0") + " entries in " + ms.ToString("0") + " ms");
                    foreach (EntryKind kind in Enum.GetValues(typeof(EntryKind)))
                    {
                        int n = store.Entries.Count(e => e.Kind == kind);
                        if (n > 0) sb.AppendLine("    " + kind + ": " + n);
                    }
                    foreach (LogLevel lvl in Enum.GetValues(typeof(LogLevel)))
                    {
                        int n = store.Entries.Count(e => e.Level == lvl);
                        if (n > 0) sb.AppendLine("    level " + lvl + ": " + n);
                    }
                    sb.AppendLine("    Lua errors (excluding missing scripts): " + store.Entries.Count(e => e.IsLuaError));
                    foreach (LogEntry e in store.Entries.Where(x => x.Level >= LogLevel.Error).Reverse().Take(5).Reverse())
                        sb.AppendLine("    last errors: " + e.Time.ToString("HH:mm:ss") + " " + Trim(e.Summary, 140));
                    LogEntry ev = store.Entries.LastOrDefault(e => e.Kind == EntryKind.Event);
                    if (ev != null) sb.AppendLine("    sample event: " + Trim(ev.Summary, 160));
                    LogEntry pk = store.Entries.LastOrDefault(e => e.Kind == EntryKind.Packet);
                    if (pk != null) sb.AppendLine("    sample packet: " + Trim(pk.Summary, 160));
                    int fails = store.Entries.Count(e => e.Message.StartsWith("Press any key to continue"));
                    if (fails > 0) sb.AppendLine("    startup failures today: " + fails);
                    if (k == "Map")
                    {
                        int logins = store.Entries.Count(e => e.Message.EndsWith("has been added to the session list."));
                        sb.AppendLine("    logins today: " + logins);
                    }

                    // Tail mode: only the last 64 KB, then nothing new on a second poll.
                    LogStore tail = new LogStore();
                    LogTailer t2 = new LogTailer(k, day => settings.LogPath(k, day));
                    t2.Poll(tail, 64 * 1024);
                    int again = t2.Poll(tail, 64 * 1024);
                    sb.AppendLine("  tail(64KB): " + tail.Entries.Count + " entries, second poll read " + again + " lines");
                    sb.AppendLine();
                }

                string rollover = RolloverTest();
                if (!rollover.StartsWith("ok")) result = 2;
                sb.AppendLine("== Midnight rollover (simulated): " + rollover);

                // NLog level change on a temporary copy: flip the level twice and check the file comes back byte for byte.
                string cfg = settings.NLogConfigPath("Map");
                if (File.Exists(cfg) && NLogLevel.Read(cfg) == null)
                    sb.AppendLine("== NLog level: the config has no logger line that the manager can change");
                else if (File.Exists(cfg))
                {
                    string copy = Path.Combine(Path.GetTempPath(), "ZodiarkManager_selftest_NLog.config");
                    File.Copy(cfg, copy, true);
                    byte[] before = File.ReadAllBytes(copy);
                    string lvl = NLogLevel.Read(copy);
                    string err1, err2;
                    bool ok1 = NLogLevel.Write(copy, lvl == "Info" ? "Debug" : "Info", out err1);
                    string flipped = NLogLevel.Read(copy);
                    bool ok2 = NLogLevel.Write(copy, lvl, out err2);
                    bool same = before.SequenceEqual(File.ReadAllBytes(copy));
                    if (!ok1 || !ok2 || !same) result = 2;
                    sb.AppendLine("== NLog level round trip on a copy: " + lvl + " -> " + flipped + " -> " + NLogLevel.Read(copy) +
                        (ok1 && ok2 && same ? ", bytes identical" : ", FAILED " + (err1 ?? err2 ?? "bytes differ")));
                    File.Delete(copy);
                }

                ScriptSyncResult r = new ScriptSync().Compare(settings.ScriptsSourceDir(), settings.ScriptsBuildDir());
                sb.AppendLine("== Scripts: " + r.Describe() + (r.ExtraInBuild.Count > 0 ? ", " + r.ExtraInBuild.Count + " only in build" : ""));
                foreach (string f in r.Changed.Concat(r.Missing).Take(10)) sb.AppendLine("  " + f);
                sb.AppendLine("== MySQL " + settings.MySqlHost + ":" + settings.MySqlPort + ": " + (ports.Any(settings.MySqlPort) ? "listening" : "not listening"));
                string crash = ClientCrashInfo.FindRecentCrash(settings.GameClientProcess, DateTime.Now.AddDays(-2), 0);
                sb.AppendLine("== Last client crash (2 days): " + (crash ?? "none found"));
                sb.AppendLine();
                sb.AppendLine(result == 0 ? "SELFTEST OK" : "SELFTEST FAILED: see the lines with FAILED above");
            }
            catch (Exception ex)
            {
                sb.AppendLine("SELFTEST FAILED: " + ex);
                result = 2;
            }
            try { File.WriteAllText(reportPath, sb.ToString()); }
            catch (Exception) { return 3; } // the report can't be written there
            return result;
        }

        // Lines written to yesterday's file after the last poll, including a final line without a newline,
        // must still be read when the tailer moves on to today's file.
        private static string RolloverTest()
        {
            string root = Path.Combine(Path.GetTempPath(), "ZodiarkManager_selftest_logs");
            try
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
                string day1 = Path.Combine(root, "logs", "2026-01-01", "map.log");
                string day2 = Path.Combine(root, "logs", "2026-01-02", "map.log");
                Directory.CreateDirectory(Path.GetDirectoryName(day1));
                Directory.CreateDirectory(Path.GetDirectoryName(day2));
                string current = day1;
                LogStore store = new LogStore();
                LogTailer t = new LogTailer("Map", d => current);

                File.WriteAllText(day1, "[01 Jan 2026 23:59:58.000] [INFO] one\r\n");
                t.Poll(store, long.MaxValue);
                File.AppendAllText(day1, "[01 Jan 2026 23:59:59.000] [INFO] two\r\n[01 Jan 2026 23:59:59.500] [INFO] three");
                File.WriteAllText(day2, "[02 Jan 2026 00:00:00.100] [INFO] four\r\n");
                current = day2;
                t.Poll(store, 64 * 1024);

                string got = String.Join(",", store.Entries.Select(e => e.Message).ToArray());
                return got == "one,two,three,four" ? "ok (" + got + ")" : "FAILED, read: " + got;
            }
            catch (Exception ex) { return "FAILED: " + ex.Message; }
            finally { try { Directory.Delete(root, true); } catch (Exception) { } }
        }

        private static string Trim(string s, int max)
        {
            s = s.Replace("\r", " ").Replace("\n", " ");
            return s.Length > max ? s.Substring(0, max) + "..." : s;
        }
    }
}
