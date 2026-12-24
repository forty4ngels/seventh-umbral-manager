using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace ZodiarkManager
{
    public enum LogLevel { Trace = 0, Debug = 1, Info = 2, Warn = 3, Error = 4, Fatal = 5 }

    public enum EntryKind
    {
        Normal,
        Packet,         // "Size:0x.. Opcode:0x.." plus its hex dump
        Event,          // "===Event START===" style blocks
        Pathfinding,    // "Number of pathfinding calls ..." every 10 s
        MissingScript,  // "[LuaError] Could not find script for actor ..." on every login
        Marker,         // note added from the panel
        Panel           // message from the panel itself (start, stop, crash...)
    }

    public class LogEntry
    {
        public long Seq;
        public DateTime Time;
        public string Source;     // "Lobby", "World", "Map", "Manager", "Note"
        public LogLevel Level;
        public string Message;
        public List<string> More; // continuation lines (hex dumps, stack traces, event blocks)
        public EntryKind Kind;
        public bool Dropped;      // no longer in the store; views take its row out

        public int ExtraLines { get { return More == null ? 0 : More.Count; } }

        public bool IsBlank
        {
            get { return Message.Trim().Length == 0 && (More == null || More.Count == 0); }
        }

        public bool IsLuaError
        {
            get { return Message.IndexOf("[LuaError]", StringComparison.Ordinal) >= 0 && Kind != EntryKind.MissingScript; }
        }

        // One-line text shown in the list.
        public string Summary
        {
            get
            {
                if (Kind == EntryKind.Event)
                {
                    string head = null, starter = null, caller = null, step = null, prm = null;
                    if (More != null)
                    {
                        foreach (string l in More)
                        {
                            if (l.StartsWith("===")) head = l.Trim('=', ' ');
                            else if (l.StartsWith("Event Starter:")) starter = l.Substring(14).Trim();
                            else if (l.StartsWith("Caller Actor:")) caller = l.Substring(13).Trim();
                            else if (l.StartsWith("Step:")) step = l.Substring(5).Trim();
                            else if (l.StartsWith("Params:")) prm = l.Substring(7).Trim();
                        }
                    }
                    if (head == null)
                        return FirstLine;
                    StringBuilder sb = new StringBuilder(head);
                    if (starter != null) sb.Append("  ").Append(starter);
                    if (caller != null) sb.Append("  caller ").Append(caller);
                    if (step != null) sb.Append("  step ").Append(step);
                    if (!String.IsNullOrEmpty(prm)) sb.Append("  params ").Append(prm);
                    return sb.ToString();
                }
                if (ExtraLines > 0)
                {
                    return FirstLine + "   (+" + ExtraLines + " lines)";
                }
                return Message;
            }
        }

        // The message, or the first line with text when the message is blank (event blocks).
        public string FirstLine
        {
            get
            {
                if (Message.Trim().Length > 0 || More == null) return Message;
                foreach (string l in More)
                    if (l.Trim().Length > 0) return l.Trim();
                return "";
            }
        }

        public string FullText
        {
            get
            {
                StringBuilder sb = new StringBuilder();
                sb.Append('[').Append(Time.ToString("HH:mm:ss.fff")).Append("] [").Append(Source).Append("] [")
                  .Append(Level.ToString().ToUpperInvariant()).Append("] ").Append(Message);
                if (More != null)
                    foreach (string l in More)
                        sb.Append(Environment.NewLine).Append(l);
                return sb.ToString();
            }
        }

        public string SearchText
        {
            get
            {
                if (More == null) return Message;
                return Message + "\n" + String.Join("\n", More);
            }
        }
    }

    // Holds every entry from every server, in arrival order.
    public class LogStore
    {
        private static readonly Regex LineRx = new Regex(@"^\[(\d{2} \w{3} \d{4} \d{2}:\d{2}:\d{2}\.\d{3})\] \[(\w+)\] ?(.*)$", RegexOptions.Compiled);
        private static readonly Regex HexRx = new Regex(@"^[0-9A-F]{8}\s{2,}", RegexOptions.Compiled);

        public readonly List<LogEntry> Entries = new List<LogEntry>();
        public int MaxEntries = 150000;
        private long nextSeq = 1;
        private readonly Dictionary<string, LogEntry> lastBySource = new Dictionary<string, LogEntry>();

        public event Action<LogEntry> Added;
        public event Action<LogEntry> Updated;
        public event Action Trimmed;

        public void AddLine(string source, string line)
        {
            Match m = LineRx.Match(line);
            LogEntry last;
            lastBySource.TryGetValue(source, out last);

            if (!m.Success)
            {
                // Continuation of the previous entry (hex dump, stack trace, event block).
                if (last != null)
                {
                    if (last.More == null) last.More = new List<string>();
                    last.More.Add(line);
                    if (last.Kind == EntryKind.Normal && last.Message.Trim().Length == 0 && line.StartsWith("===Event"))
                        last.Kind = EntryKind.Event;
                    if (Updated != null) Updated(last);
                }
                return;
            }

            string msg = m.Groups[3].Value;

            // Timestamped hex rows of a packet dump belong to the packet entry before them.
            if (last != null && last.Kind == EntryKind.Packet && HexRx.IsMatch(msg))
            {
                if (last.More == null) last.More = new List<string>();
                last.More.Add(msg);
                if (Updated != null) Updated(last);
                return;
            }

            DateTime time;
            if (!DateTime.TryParseExact(m.Groups[1].Value, "dd MMM yyyy HH:mm:ss.fff", CultureInfo.InvariantCulture, DateTimeStyles.None, out time))
                time = DateTime.Now;

            LogEntry e = new LogEntry();
            e.Time = time;
            e.Source = source;
            e.Level = ParseLevel(m.Groups[2].Value);
            e.Message = msg;
            e.Kind = Classify(msg);
            Append(e);
            lastBySource[source] = e;
        }

        public LogEntry AddPanel(string source, LogLevel level, string message, EntryKind kind)
        {
            LogEntry e = new LogEntry();
            e.Time = DateTime.Now;
            e.Source = source;
            e.Level = level;
            e.Message = message;
            e.Kind = kind;
            Append(e);
            return e;
        }

        private void Append(LogEntry e)
        {
            e.Seq = nextSeq++;
            Entries.Add(e);
            if (Added != null) Added(e);
            if (Entries.Count > MaxEntries) Trim();
        }

        // Trims down to 80% in one go, even if MaxEntries was just lowered a long way. Packet dumps and pathfinding
        // counters go first, oldest first, so that they don't push errors and markers out. The newest entries
        // (a fifth of the limit) are left out of that, so a view that shows packets keeps its latest ones.
        private void Trim()
        {
            int drop = Entries.Count - MaxEntries / 5 * 4;
            int older = Entries.Count - MaxEntries / 5;
            for (int i = 0; i < older && drop > 0; i++)
            {
                LogEntry e = Entries[i];
                if (e.Kind != EntryKind.Packet && e.Kind != EntryKind.Pathfinding) continue;
                e.Dropped = true;
                drop--;
            }
            for (int i = 0; i < Entries.Count && drop > 0; i++)
            {
                if (Entries[i].Dropped) continue;
                Entries[i].Dropped = true;
                drop--;
            }
            Entries.RemoveAll(e => e.Dropped);
            if (Trimmed != null) Trimmed();
        }

        public static LogLevel ParseLevel(string s)
        {
            switch (s.ToUpperInvariant())
            {
                case "TRACE": return LogLevel.Trace;
                case "DEBUG": return LogLevel.Debug;
                case "INFO": return LogLevel.Info;
                case "WARN": case "WARNING": return LogLevel.Warn;
                case "ERROR": return LogLevel.Error;
                case "FATAL": return LogLevel.Fatal;
            }
            return LogLevel.Info;
        }

        public static EntryKind Classify(string msg)
        {
            if (msg.StartsWith("Size:0x")) return EntryKind.Packet;
            if (msg.StartsWith("Number of pathfinding calls")) return EntryKind.Pathfinding;
            if (msg.IndexOf("Could not find script for actor", StringComparison.Ordinal) >= 0) return EntryKind.MissingScript;
            return EntryKind.Normal;
        }
    }

    // The servers' NLog writes the Windows code page unless its config says otherwise, and other versions write UTF-8.
    // This reads UTF-8 and takes the bytes that aren't valid UTF-8 as the Windows code page.
    internal sealed class LogText : DecoderFallback
    {
        public static Decoder GetDecoder()
        {
            return Encoding.GetEncoding("utf-8", EncoderFallback.ReplacementFallback, new LogText()).GetDecoder();
        }

        public override int MaxCharCount { get { return 4; } }
        public override DecoderFallbackBuffer CreateFallbackBuffer() { return new CodePage(); }

        private sealed class CodePage : DecoderFallbackBuffer
        {
            private string text = "";
            private int next;
            public override int Remaining { get { return text.Length - next; } }
            public override bool Fallback(byte[] unknown, int index) { text = Encoding.Default.GetString(unknown); next = 0; return text.Length > 0; }
            public override char GetNextChar() { return next < text.Length ? text[next++] : '\0'; }
            public override bool MovePrevious() { if (next == 0) return false; next--; return true; }
            public override void Reset() { text = ""; next = 0; }
        }
    }

    // Follows one server's daily log file, switching to the new file after midnight.
    public class LogTailer
    {
        public readonly string Source;
        private readonly Func<DateTime, string> pathForDay;
        private string currentPath;
        private long offset;
        private Decoder decoder;
        private readonly StringBuilder partial = new StringBuilder();
        private bool skipFirstLine;
        public string CurrentPath { get { return currentPath; } }

        public LogTailer(string source, Func<DateTime, string> pathForDay)
        {
            Source = source;
            this.pathForDay = pathForDay;
        }

        // Reads whatever was appended since the last call. Returns the number of lines read.
        public int Poll(LogStore store, long initialBytes)
        {
            string path = pathForDay(DateTime.Now);
            int lines = 0;
            if (path != currentPath)
            {
                // Same logs folder, next day: finish yesterday's file first (no size cap, including a last line
                // without a newline), then read the new day's file from its start. Any other change (panel start,
                // a new server folder in Settings) reads only the tail of the file.
                bool rollover = currentPath != null && SameLogsRoot(currentPath, path);
                if (rollover && offset >= 0)
                {
                    lines += ReadAppended(store, long.MaxValue);
                    if (partial.Length > 0 && !skipFirstLine) { store.AddLine(Source, partial.ToString().TrimEnd('\r')); lines++; }
                }
                currentPath = path;
                offset = -1;
                partial.Length = 0;
                decoder = LogText.GetDecoder();
                skipFirstLine = false;
                pendingInitial = rollover ? long.MaxValue : initialBytes;
            }
            return lines + ReadAppended(store, 16L * 1024 * 1024);
        }

        // <root>\logs\<date>\x.log: two paths share a root when only the date folder differs, or the file name, which
        // can change between lobby.log and map.log (see Settings.LogPath).
        private static bool SameLogsRoot(string a, string b)
        {
            try
            {
                return String.Equals(Path.GetDirectoryName(Path.GetDirectoryName(a)), Path.GetDirectoryName(Path.GetDirectoryName(b)), StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { return false; }
        }

        // Reads up to maxBytes appended to the current file since the last read.
        private int ReadAppended(LogStore store, long maxBytes)
        {
            if (!File.Exists(currentPath)) return 0;

            int lines = 0;
            try
            {
                using (FileStream fs = new FileStream(currentPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    long len = fs.Length;
                    if (offset < 0)
                    {
                        offset = (pendingInitial >= len) ? 0 : len - pendingInitial;
                        skipFirstLine = offset > 0;
                    }
                    if (len < offset)
                    {
                        // File was truncated or replaced: start again.
                        offset = 0;
                        partial.Length = 0;
                        decoder.Reset();
                    }
                    if (len == offset) return 0;

                    fs.Seek(offset, SeekOrigin.Begin);
                    byte[] buf = new byte[64 * 1024];
                    char[] chars = new char[buf.Length + 8];
                    long toRead = Math.Min(len - offset, maxBytes);
                    while (toRead > 0)
                    {
                        int n = fs.Read(buf, 0, (int)Math.Min(buf.Length, toRead));
                        if (n <= 0) break;
                        toRead -= n;
                        offset += n;
                        int c = decoder.GetChars(buf, 0, n, chars, 0);
                        for (int i = 0; i < c; i++)
                        {
                            char ch = chars[i];
                            if (ch == '\n')
                            {
                                string line = partial.ToString();
                                partial.Length = 0;
                                if (line.EndsWith("\r")) line = line.Substring(0, line.Length - 1);
                                if (skipFirstLine) { skipFirstLine = false; continue; }
                                store.AddLine(Source, line);
                                lines++;
                            }
                            else
                            {
                                partial.Append(ch);
                            }
                        }
                    }
                }
            }
            catch (IOException)
            {
                // The server may be rotating or holding the file exclusively for a moment; try again next poll.
            }
            catch (UnauthorizedAccessException)
            {
            }
            return lines;
        }

        private long pendingInitial;
    }
}
