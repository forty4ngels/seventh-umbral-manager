using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace ZodiarkManager
{
    // Tests for the program's own code, without a real server or database: test.bat compiles and runs them.
    // They work only in a folder of their own under the temporary folder.
    internal static partial class Tests
    {
        private static int failed, passed;
        private static string dir;

        [STAThread]
        private static int Main(string[] args)
        {
            string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
            if (Path.GetFileName(exe).StartsWith(Prefix)) return StandIn(exe);
            if (args.Length == 2 && args[0] == "--closeconsole") return ConsoleClose.RunHelper(int.Parse(args[1])); // as in Program.cs
            if (args.Length == 0)
            {
                // One run at a time: they share a folder and the stand-ins' names.
                bool first;
                using (new Mutex(true, "ZodiarkManager_tests", out first))
                {
                    if (first) return RunOnOwnDesktop(exe);
                    Console.WriteLine("The tests are already running.");
                    return 1;
                }
            }

            System.Windows.Forms.WindowsFormsSynchronizationContext.AutoInstall = false;
            SynchronizationContext.SetSynchronizationContext(new System.Windows.Forms.WindowsFormsSynchronizationContext());
            dir = Path.Combine(Path.GetTempPath(), "ZodiarkManager_tests");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);

            Run("Settings", SettingsTests);
            Run("Log level", LogLevelTests);
            Run("Scripts", ScriptTests);
            Run("Logs", LogTests);
            Run("Shortcuts", ShortcutTests);
            try
            {
                Run("Log views", LogViewTests);
                Run("Stopping a server", StopTests);
                Run("The window", FormTests);
            }
            finally { KillStandIns(); }

            try { Directory.Delete(dir, true); } catch (Exception) { }
            Console.WriteLine();
            Console.WriteLine(failed == 0 ? "ALL " + passed + " CHECKS PASSED" : failed + " OF " + (failed + passed) + " CHECKS FAILED");
            return failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            Console.WriteLine("== " + name);
            try { test(); }
            catch (Exception ex) { Check(name + " ended with an exception: " + ex, false); }
        }

        private static void Check(string what, bool ok)
        {
            if (ok) passed++; else failed++;
            Console.WriteLine((ok ? "  ok      " : "  FAILED  ") + what);
        }

        private static string Write(string relative, string text)
        {
            string path = Path.Combine(dir, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
            return path;
        }

        // ------------------------------------------------------------------

        private static void SettingsTests()
        {
            string error;
            bool locked;
            string path = Path.Combine(dir, "s.xml");
            Settings s = new Settings();
            s.ServerRoot = dir;
            s.LobbyPort = 5;
            Check("saves", s.Save(path) == null && !File.Exists(path + ".tmp"));
            string good = File.ReadAllText(path);
            Settings back = Settings.Load(path, out error, out locked);
            Check("loads what it saved", error == null && back.LobbyPort == 5 && back.ServerRoot == dir);

            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Settings.Load(path, out error, out locked);
            Check("a locked file is reported as locked", locked && error != null);
            FileStream hold = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            Timer t = new Timer(delegate { hold.Dispose(); }, null, 300, Timeout.Infinite);
            back = Settings.Load(path, out error, out locked);
            t.Dispose();
            Check("a file locked for a moment still loads", error == null && !locked && back.LobbyPort == 5);

            File.WriteAllText(path, good.Replace(">Minimized<", ">Tiny<"));
            Settings.Load(path, out error, out locked);
            Check("a wrong value is reported, not hidden", error != null && !locked);
            File.WriteAllText(path, good.Substring(0, good.Length / 2));
            Settings.Load(path, out error, out locked);
            Check("half a file is reported", error != null && !locked);
            File.WriteAllText(path, "");
            Settings.Load(path, out error, out locked);
            Check("an empty file is reported", error != null && !locked);
            Settings.Load(Path.Combine(dir, "none.xml"), out error, out locked);
            Check("no file is not an error", error == null && !locked);

            s = new Settings();
            s.ServerRoot = " \"C:\\a b\" ";
            s.BuildConfiguration = "\"Debug\"";
            s.TrimPaths();
            Check("quotes and spaces around paths are removed", s.ServerRoot == "C:\\a b" && s.BuildConfiguration == "Debug" && s.InvalidPathField() == null);
            s.ScriptsSource = "Data|scripts";
            Check("an impossible path is named", s.InvalidPathField() == "ScriptsSource");
            s.Save(path);
            back = Settings.Load(path);
            Check("an impossible path in the file falls back to its default, the rest stays", back.ScriptsSource == @"Data\scripts" && back.ServerRoot == "C:\\a b");

            s = new Settings();
            s.NotesFolder = "my notes";
            string old = Environment.CurrentDirectory;
            Environment.CurrentDirectory = dir;
            Check("a relative notes folder belongs to the program's folder", s.NotesDir() == Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "my notes"));
            Environment.CurrentDirectory = old;
            s.NotesFolder = @"C:\n";
            Check("an absolute notes folder stays", s.NotesDir() == @"C:\n");

            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            foreach (string c in new[] { "en-GB", "th-TH", "ar-SA", "fa-IR" })
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo(c);
                Check("log folder has the ordinary date with " + c, Settings.DayName(new DateTime(2026, 12, 24)) == "2026-12-24");
            }
            Thread.CurrentThread.CurrentCulture = before;
        }

        private static void LogLevelTests()
        {
            const string line = "<logger name='*' minlevel='Info' writeTo='file' />";
            string err;
            string cfg = Write("NLog.config", "<!-- " + line + " -->\r\n<!--\r\n" + line + "\r\n-->\r\n" + line.Replace("Info", "Warn") + "\r\n");
            Check("reads the line that isn't a comment", NLogLevel.Read(cfg) == "Warn");
            Check("changes only that line", NLogLevel.Write(cfg, "Debug", out err) &&
                File.ReadAllText(cfg) == "<!-- " + line + " -->\r\n<!--\r\n" + line + "\r\n-->\r\n" + line.Replace("Info", "Debug") + "\r\n");

            byte[] odd = new byte[] { 0xEF, 0xBB, 0xBF, 0xFC, 0xE9, 0x81, 0x0D, 0x0A }.Concat(Encoding.ASCII.GetBytes(line)).ToArray();
            File.WriteAllBytes(cfg, odd);
            NLogLevel.Write(cfg, "Debug", out err);
            NLogLevel.Write(cfg, "Info", out err);
            Check("every other byte stays, in any encoding", odd.SequenceEqual(File.ReadAllBytes(cfg)));

            using (new FileStream(cfg, FileMode.Open, FileAccess.Read, FileShare.Read))
                Check("a file in use is an error", !NLogLevel.Write(cfg, "Debug", out err) && err != null);
            Check("and leaves the config and no temporary file", odd.SequenceEqual(File.ReadAllBytes(cfg)) && !File.Exists(cfg + ".tmp"));
            Check("Debug and Trace both count as verbose, Info and none don't", NLogLevel.IsVerbose("debug") && NLogLevel.IsVerbose("Trace") && !NLogLevel.IsVerbose("Info") && !NLogLevel.IsVerbose(null));
        }

        private static void ScriptTests()
        {
            string err;
            string src = Path.Combine(dir, "src"), dst = Path.Combine(dir, "dst");
            Write(@"src\old.lua", "source");
            Write(@"src\new.lua", "source, newer");
            Write(@"src\sub\missing.lua", "m");
            Write(@"src\same.lua", "same");
            Write(@"dst\old.lua", "edited in the build folder");
            Write(@"dst\new.lua", "old");
            Write(@"dst\same.lua", "same");
            Write(@"dst\extra.lua", "x");
            DateTime day = new DateTime(2026, 1, 1);
            File.SetLastWriteTimeUtc(Path.Combine(src, "old.lua"), day);
            File.SetLastWriteTimeUtc(Path.Combine(dst, "old.lua"), day.AddDays(1));
            File.SetLastWriteTimeUtc(Path.Combine(src, "new.lua"), day.AddDays(1));
            File.SetLastWriteTimeUtc(Path.Combine(dst, "new.lua"), day);
            ScriptSync sync = new ScriptSync();
            for (int i = 1; i <= 2; i++) // the second time from the cache
            {
                ScriptSyncResult r = sync.Compare(src, dst);
                Check("comparison " + i + " finds changed, missing, extra and newer files",
                    r.Changed.Count == 2 && r.Missing.Count == 1 && r.ExtraInBuild.Count == 1 && r.NewerInBuild.Count == 1 && r.NewerInBuild[0] == "old.lua");
            }
            List<string> copied = sync.Sync(src, dst, true, out err);
            Check("the automatic sync leaves a newer build file alone", err == null && copied.Count == 2 && File.ReadAllText(Path.Combine(dst, "old.lua")).StartsWith("edited"));
            copied = sync.Sync(src, dst, false, out err);
            Check("the sync that was asked for copies it", err == null && copied.Count == 1 && sync.Compare(src, dst).InSync);

            File.SetLastWriteTimeUtc(Path.Combine(src, "same.lua"), day);
            using (new FileStream(Path.Combine(src, "same.lua"), FileMode.Open, FileAccess.Read, FileShare.None))
                Check("a script that can't be read counts as changed", sync.Compare(src, dst).Changed.Count == 1);
            Check("but only until it can be read again", sync.Compare(src, dst).InSync);
            File.SetLastWriteTimeUtc(Path.Combine(dst, "same.lua"), day.AddDays(2));
            using (new FileStream(Path.Combine(src, "same.lua"), FileMode.Open, FileAccess.Read, FileShare.None))
                Check("... and still counts as newer in the build folder if it is", sync.Compare(src, dst).NewerInBuild.Count == 1);

            Write(@"src\new.lua", "again");
            using (new FileStream(Path.Combine(dst, "new.lua"), FileMode.Open, FileAccess.Read, FileShare.Read))
                copied = sync.Sync(src, dst, false, out err);
            Check("a script that can't be copied is an error", copied.Count == 0 && err != null && err.StartsWith("new.lua"));
        }

        private static void LogTests()
        {
            Settings s = new Settings();
            s.ServerRoot = Path.Combine(dir, "root");
            DateTime day = new DateTime(2026, 12, 24);
            string own = s.LogPath("Lobby", day);
            Check("Lobby's log is lobby.log", Path.GetFileName(own) == "lobby.log");
            string shared = Path.Combine(Path.GetDirectoryName(own), "map.log");
            Directory.CreateDirectory(Path.GetDirectoryName(own));
            File.WriteAllText(shared, "x");
            Check("with only a map.log in Lobby's folder, that one is read", s.LogPath("Lobby", day) == shared);
            File.WriteAllText(own, "x");
            Check("lobby.log comes first when both are there", s.LogPath("Lobby", day) == own);

            // The first server start of a day: the day before had map.log, today has nothing yet, then map.log.
            string y = Path.Combine(dir, @"logs\2026-01-01\map.log"), t0 = Path.Combine(dir, @"logs\2026-01-02\lobby.log"), t1 = Path.Combine(dir, @"logs\2026-01-02\map.log");
            Directory.CreateDirectory(Path.GetDirectoryName(y));
            Directory.CreateDirectory(Path.GetDirectoryName(t0));
            string current = y;
            LogStore store = new LogStore();
            LogTailer tail = new LogTailer("Lobby", d => current);
            File.WriteAllText(y, "[01 Jan 2026 23:59:58.000] [INFO] one\r\n");
            tail.Poll(store, 1000000);
            File.AppendAllText(y, "[01 Jan 2026 23:59:59.000] [INFO] two\r\n");
            current = t0;
            tail.Poll(store, 1000000);
            File.WriteAllText(t1, "[02 Jan 2026 00:00:01.000] [INFO] three\r\n");
            current = t1;
            tail.Poll(store, 1000000);
            Check("no line is lost when the day and the file name change", String.Join(",", store.Entries.Select(e => e.Message).ToArray()) == "one,two,three");

            foreach (Encoding enc in new[] { Encoding.Default, new UTF8Encoding(false) })
            {
                byte[] raw = enc.GetBytes("f\u00fcr \u00e9 Test\u00e9");
                bool all = true;
                for (int cut = 0; cut <= raw.Length; cut++)
                {
                    Decoder d = LogText.GetDecoder();
                    char[] c = new char[200];
                    int n = d.GetChars(raw, 0, cut, c, 0);
                    n += d.GetChars(raw, cut, raw.Length - cut, c, n);
                    // The last byte alone could be the start of a UTF-8 character: a real line goes on after it.
                    n += d.GetChars(new byte[] { 13, 10 }, 0, 2, c, n);
                    if (new string(c, 0, n) != "f\u00fcr \u00e9 Test\u00e9\r\n") all = false;
                }
                Check("letters with accents are right in " + enc.WebName, all);
            }
        }
    }
}
