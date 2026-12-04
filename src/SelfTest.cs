using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ServerPanel
{
    // ServerPanel.exe --selftest [report]: checks parsing and detection against the real files without opening a window.
    public static class SelfTest
    {
        public static int Run(Settings settings, string reportPath)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Server panel self-test " + DateTime.Now);
            sb.AppendLine("Server root: " + settings.ServerRoot + (Settings.IsServerRoot(settings.ServerRoot) ? "" : "  (NOT a server checkout)"));
            sb.AppendLine("Server checkout found near the panel: " + (Settings.DetectServerRoot() ?? "none"));
            string game = GameClient.Find(settings);
            sb.AppendLine("Game client: " + (game ?? "not found") + (game != null && GameClient.ExtractIconFile(game) != null ? " (icon readable)" : ""));
            sb.AppendLine("Icon built into this exe: " + (GameClient.PanelHasBuiltInIcon() ? "yes" : "no") + ", version " + MainForm.Version);
            sb.AppendLine();
            try
            {
                string[] keys = { "Lobby", "World", "Map" };
                HashSet<int> ports = Net.ListeningPorts();

                foreach (string k in keys)
                {
                    sb.AppendLine("== " + k);
                    sb.AppendLine("  exe:      " + settings.ExePath(k) + (File.Exists(settings.ExePath(k)) ? "" : "  (MISSING)"));
                    string log = settings.LogPath(k, DateTime.Now);
                    sb.AppendLine("  log:      " + log + (File.Exists(log) ? "  (" + new FileInfo(log).Length.ToString("N0") + " bytes)" : "  (no log today)"));
                    sb.AppendLine("  nlog:     " + (NLogLevel.Read(settings.NLogConfigPath(k)) ?? "n/a") + (NLogLevel.AutoReload(settings.NLogConfigPath(k)) ? ", autoReload" : ""));
                    sb.AppendLine("  port " + settings.Port(k) + ": " + (ports.Contains(settings.Port(k)) ? "listening" : "not listening"));
                    ServerController c = new ServerController(k, settings);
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

                ScriptSyncResult r = new ScriptSync().Compare(settings.ScriptsSourceDir(), settings.ScriptsBuildDir());
                sb.AppendLine("== Scripts: " + r.Describe() + (r.ExtraInBuild.Count > 0 ? ", " + r.ExtraInBuild.Count + " only in build" : ""));
                foreach (string f in r.Changed.Concat(r.Missing).Take(10)) sb.AppendLine("  " + f);
                sb.AppendLine("== MySQL " + settings.MySqlHost + ":" + settings.MySqlPort + ": " + (ports.Contains(settings.MySqlPort) ? "listening" : "not listening"));
                string crash = ClientCrashInfo.FindRecentCrash(settings.GameClientProcess, DateTime.Now.AddDays(-2));
                sb.AppendLine("== Last client crash (2 days): " + (crash ?? "none found"));
                sb.AppendLine();
                sb.AppendLine("SELFTEST OK");
                File.WriteAllText(reportPath, sb.ToString());
                return 0;
            }
            catch (Exception ex)
            {
                sb.AppendLine("SELFTEST FAILED: " + ex);
                File.WriteAllText(reportPath, sb.ToString());
                return 2;
            }
        }

        private static string Trim(string s, int max)
        {
            s = s.Replace("\r", " ").Replace("\n", " ");
            return s.Length > max ? s.Substring(0, max) + "..." : s;
        }
    }
}
