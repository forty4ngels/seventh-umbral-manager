using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace ZodiarkManager
{
    // Reads and changes the file logger level in a server's NLog.config
    // (the line  <logger name='*' minlevel='Info' writeTo='file' />  that a rebuild resets).
    public static class NLogLevel
    {
        private static readonly Regex Rx = new Regex(@"(<logger\s+name=['""]\*['""]\s+minlevel=['""])(\w+)(['""]\s+writeTo=['""]file['""])", RegexOptions.Compiled);

        // Latin-1 maps every byte to one character and back, so a file in any encoding keeps its other bytes.
        private static readonly Encoding Bytes = Encoding.GetEncoding(28591);

        // Skips lines inside comments; blanking them keeps every position.
        private static Match Find(string text)
        {
            return Rx.Match(Regex.Replace(text, "<!--.*?-->", c => new string(' ', c.Length), RegexOptions.Singleline));
        }

        // True for the levels that write everything the views need.
        public static bool IsVerbose(string level)
        {
            return level != null && (level.Equals("Debug", StringComparison.OrdinalIgnoreCase) || level.Equals("Trace", StringComparison.OrdinalIgnoreCase));
        }

        public static string Read(string configPath)
        {
            try
            {
                if (!File.Exists(configPath)) return null;
                Match m = Find(Bytes.GetString(File.ReadAllBytes(configPath)));
                return m.Success ? m.Groups[2].Value : null;
            }
            catch (Exception) { return null; }
        }

        // Changes only the level word; encoding, BOM and line endings are kept byte for byte.
        public static bool Write(string configPath, string level, out string error)
        {
            error = null;
            string tmp = configPath + ".tmp";
            try
            {
                string text = Bytes.GetString(File.ReadAllBytes(configPath));
                Match m = Find(text);
                if (!m.Success) { error = "No <logger name='*' ... writeTo='file'> line found."; return false; }
                string updated = text.Substring(0, m.Groups[2].Index) + level + text.Substring(m.Groups[2].Index + m.Groups[2].Length);
                // Write a temporary file and swap it in, so the server's autoReload never reads a half-written config.
                File.WriteAllBytes(tmp, Bytes.GetBytes(updated));
                File.Replace(tmp, configPath, null);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                try { if (File.Exists(configPath)) File.Delete(tmp); } catch (Exception) { }
                return false;
            }
        }

        public static bool AutoReload(string configPath)
        {
            try { return Regex.IsMatch(File.ReadAllText(configPath), @"autoReload=['""]true['""]", RegexOptions.IgnoreCase); }
            catch (Exception) { return false; }
        }
    }

    public class ScriptSyncResult
    {
        public int SourceFiles;
        public List<string> Changed = new List<string>();      // differs from the build copy
        public List<string> Missing = new List<string>();      // not in the build folder
        public List<string> NewerInBuild = new List<string>(); // those of Changed whose build copy is the newer one (edited there?)
        public List<string> ExtraInBuild = new List<string>(); // only in the build folder (reported, never deleted)
        public string Error;
        public DateTime CheckedAt;

        public bool InSync { get { return Error == null && Changed.Count == 0 && Missing.Count == 0; } }

        public string Describe()
        {
            if (Error != null) return Error;
            if (InSync) return "In sync (" + SourceFiles + " files)";
            List<string> parts = new List<string>();
            if (Changed.Count > 0) parts.Add(Changed.Count + " changed");
            if (Missing.Count > 0) parts.Add(Missing.Count + " missing in build");
            return String.Join(", ", parts.ToArray());
        }
    }

    // Compares Data\scripts with the Map Server's build copy. Unchanged files are not re-read.
    public class ScriptSync
    {
        private class Stamp { public long Len1, Len2; public DateTime T1, T2; public bool Equal; }
        private readonly Dictionary<string, Stamp> cache = new Dictionary<string, Stamp>(StringComparer.OrdinalIgnoreCase);
        private readonly object gate = new object();

        public ScriptSyncResult Compare(string src, string dst)
        {
            lock (gate)
            {
                ScriptSyncResult r = new ScriptSyncResult();
                r.CheckedAt = DateTime.Now;
                if (!Directory.Exists(src)) { r.Error = "Scripts folder not found: " + src; return r; }
                if (!Directory.Exists(dst)) { r.Error = "Build scripts folder not found: " + dst; return r; }

                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
                {
                    string rel = f.Substring(src.Length).TrimStart('\\', '/');
                    seen.Add(rel);
                    r.SourceFiles++;
                    string other = Path.Combine(dst, rel);
                    FileInfo a = new FileInfo(f);
                    FileInfo b = new FileInfo(other);
                    if (!b.Exists) { r.Missing.Add(rel); continue; }

                    bool newer = b.LastWriteTimeUtc > a.LastWriteTimeUtc;
                    Stamp st;
                    if (cache.TryGetValue(rel, out st) && st.Len1 == a.Length && st.Len2 == b.Length && st.T1 == a.LastWriteTimeUtc && st.T2 == b.LastWriteTimeUtc)
                    {
                        if (!st.Equal) { r.Changed.Add(rel); if (newer) r.NewerInBuild.Add(rel); }
                        continue;
                    }
                    bool eq;
                    try { eq = a.Length == b.Length && SameBytes(f, other); }
                    catch (Exception) { r.Changed.Add(rel); if (newer) r.NewerInBuild.Add(rel); continue; } // locked for a moment: compare again next time
                    st = new Stamp();
                    st.Len1 = a.Length; st.Len2 = b.Length; st.T1 = a.LastWriteTimeUtc; st.T2 = b.LastWriteTimeUtc; st.Equal = eq;
                    cache[rel] = st;
                    if (!eq) { r.Changed.Add(rel); if (newer) r.NewerInBuild.Add(rel); }
                }
                foreach (string f in Directory.GetFiles(dst, "*", SearchOption.AllDirectories))
                {
                    string rel = f.Substring(dst.Length).TrimStart('\\', '/');
                    if (!seen.Contains(rel)) r.ExtraInBuild.Add(rel);
                }
                return r;
            }
        }

        private static bool SameBytes(string p1, string p2)
        {
            byte[] a = File.ReadAllBytes(p1);
            byte[] b = File.ReadAllBytes(p2);
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        // Copies changed and missing files from the source to the build folder. Returns the files copied.
        // With keepNewer, files whose build copy is the newer one are left alone.
        public List<string> Sync(string src, string dst, bool keepNewer, out string error)
        {
            error = null;
            List<string> copied = new List<string>();
            ScriptSyncResult r = Compare(src, dst);
            if (r.Error != null) { error = r.Error; return copied; }
            List<string> todo = new List<string>(r.Changed);
            todo.AddRange(r.Missing);
            if (keepNewer) todo.RemoveAll(r.NewerInBuild.Contains);
            foreach (string rel in todo)
            {
                try
                {
                    string target = Path.Combine(dst, rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.Copy(Path.Combine(src, rel), target, true);
                    copied.Add(rel);
                }
                catch (Exception ex) { error = (error == null ? "" : error + "; ") + rel + ": " + ex.Message; }
            }
            lock (gate) cache.Clear();
            return copied;
        }
    }

    // Checks that need no server running: is a build older than its source, and would a rebuild erase public_address.
    public static class BuildCheck
    {
        // True if a .cs file of this server or of the shared library is newer than the server's exe.
        public static bool IsStale(Settings s, string key)
        {
            try
            {
                string exe = s.ExePath(key);
                if (!File.Exists(exe)) return false;
                DateTime built = File.GetLastWriteTimeUtc(exe);
                return NewestSource(s.ServerDir(key)) > built || NewestSource(Path.Combine(s.ServerRoot, "Common Class Lib")) > built;
            }
            catch (Exception) { return false; }
        }

        private static DateTime NewestSource(string dir)
        {
            DateTime newest = DateTime.MinValue;
            if (!Directory.Exists(dir)) return newest;
            string sep = Path.DirectorySeparatorChar.ToString();
            foreach (string f in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                string rel = f.Substring(dir.Length);
                if (rel.IndexOf(sep + "bin" + sep, StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (rel.IndexOf(sep + "obj" + sep, StringComparison.OrdinalIgnoreCase) >= 0) continue;
                DateTime t = File.GetLastWriteTimeUtc(f);
                if (t > newest) newest = t;
            }
            return newest;
        }

        // True if public_address has a value in the Lobby Server's build folder and none in the Data folder's
        // lobby_config.ini. A rebuild copies the Data file over the build copy, and players outside the
        // network then get error 30002 at character select.
        public static bool PublicAddressOnlyInBuild(Settings s)
        {
            try
            {
                string data = ReadIniValue(Path.Combine(Path.Combine(s.ServerRoot, "Data"), "lobby_config.ini"), "public_address");
                string build = ReadIniValue(Path.Combine(s.BinDir("Lobby"), "lobby_config.ini"), "public_address");
                return !String.IsNullOrEmpty(build) && String.IsNullOrEmpty(data);
            }
            catch (Exception) { return false; }
        }

        private static string ReadIniValue(string path, string key)
        {
            if (!File.Exists(path)) return null;
            foreach (string line in File.ReadAllLines(path))
            {
                string t = line.Trim();
                if (t.StartsWith(";") || t.StartsWith("#")) continue;
                int eq = t.IndexOf('=');
                if (eq > 0 && t.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                    return t.Substring(eq + 1).Trim();
            }
            return null;
        }
    }

    public static class Net
    {
        public static bool IsLocal(string host)
        {
            return host == "127.0.0.1" || host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host == "::1";
        }

        // For a remote database host: a short TCP connect test.
        public static bool CanConnect(string host, int port, int timeoutMs)
        {
            try
            {
                using (TcpClient c = new TcpClient())
                {
                    IAsyncResult ar = c.BeginConnect(host, port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(timeoutMs)) return false;
                    c.EndConnect(ar);
                    return true;
                }
            }
            catch (Exception) { return false; }
        }
    }

    // Looks up the Windows "Application Error" event written when the game client crashes.
    public static class ClientCrashInfo
    {
        private static readonly Regex OffsetRx = new Regex(@"(?:Fault offset|Offset):\s*(0x[0-9a-fA-F]+)", RegexOptions.Compiled);

        public static string FindRecentCrash(string processName, DateTime since, int pid)
        {
            try
            {
                using (EventLog log = new EventLog("Application"))
                {
                    int count = log.Entries.Count;
                    for (int i = count - 1; i >= 0 && i >= count - 400; i--)
                    {
                        EventLogEntry e = log.Entries[i];
                        if (e.TimeGenerated < since) break;
                        if ((e.InstanceId & 0xFFFF) != 1000) continue;
                        if (e.Message == null || e.Message.IndexOf(processName + ".exe", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (!IsFrom(e.ReplacementStrings, pid)) continue;
                        Match m = OffsetRx.Match(e.Message);
                        return "crashed at " + e.TimeGenerated.ToString("HH:mm:ss") + (m.Success ? ", fault offset " + m.Groups[1].Value : "");
                    }
                }
            }
            catch (Exception) { }
            return null;
        }

        // The ninth value of the event is the process id in hexadecimal, with or without 0x.
        // If it can't be read, the event counts, as it did before; pid 0 asks for any process.
        public static bool IsFrom(string[] values, int pid)
        {
            if (pid == 0 || values == null || values.Length < 9 || values[8] == null) return true;
            string hex = values[8].Trim();
            if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) hex = hex.Substring(2);
            int id;
            return !Int32.TryParse(hex, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out id) || id == pid;
        }
    }
}
