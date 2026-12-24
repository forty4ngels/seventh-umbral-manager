using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace ZodiarkManager
{
    // The log views and the store behind them, on the tests' own desktop.
    internal static partial class Tests
    {
        private static object Part(LogView v, string name) { return typeof(LogView).GetField(name, Any).GetValue(v); }
        private static ListView ListOf(LogView v) { return (ListView)Part(v, "list"); }
        private static List<LogEntry> Rows(LogView v) { return (List<LogEntry>)Part(v, "rows"); }
        private static void Toggle(LogView v, string name, bool on) { ((ToolStripButton)Part(v, name)).Checked = on; }
        private static void Line(LogStore s, string source, string level, string text) { s.AddLine(source, "[24 Dec 2026 12:00:00.000] [" + level + "] " + text); }

        private static Form Show(LogStore s, params LogView[] views)
        {
            Form f = new Form();
            f.Size = new Size(1000, 600);
            foreach (LogView v in views)
            {
                f.Controls.Clear(); // each has the whole window once, so all have their handles
                f.Controls.Add(v);
                f.Show();
                Application.DoEvents();
            }
            return f;
        }

        private static string Top(LogView v) { return Rows(v)[ListOf(v).TopItem.Index].Message; }

        private static void LogViewTests()
        {
            LogStore s = new LogStore();
            s.MaxEntries = 10000;
            LogView v = new LogView(s, null, false);
            using (Show(s, v))
            {
                Line(s, "World", "ERROR", "the error");
                s.AddPanel("Note", LogLevel.Info, "the marker", EntryKind.Marker);
                for (int i = 0; i < 30000; i++) Line(s, "Map", "DEBUG", "Size:0x40 Opcode:0x1 n" + i);
                Check("packets don't push errors and markers out", s.Entries.Count <= 10000 && s.Entries.Any(e => e.Message == "the error") && s.Entries.Any(e => e.Kind == EntryKind.Marker));
                Check("the newest packets stay, in order", s.Entries[s.Entries.Count - 1].Message.EndsWith("n29999") && Enumerable.Range(1, s.Entries.Count - 1).All(i => s.Entries[i].Seq > s.Entries[i - 1].Seq));
                s.AddLine("World", "late second line");
                v.Flush();
                Check("the view shows the same", Rows(v).Count == 2 && Rows(v).All(e => s.Entries.Contains(e)));
            }

            s = new LogStore();
            s.MaxEntries = 10000;
            v = new LogView(s, null, false);
            LogView paused = new LogView(s, null, false);
            using (Show(s, paused, v))
            {
                Toggle(v, "autoScroll", false);
                for (int i = 0; i < 9990; i++) Line(s, "Map", "INFO", "line " + i);
                v.Flush(); paused.Flush();
                Toggle(paused, "pause", true);
                ListOf(v).TopItem = ListOf(v).Items[5000];
                ListOf(v).SelectedIndices.Add(5003);
                Application.DoEvents();
                string top = Top(v), detail = ((TextBox)Part(v, "detail")).Text;
                int before = Rows(paused).Count;
                for (int i = 9990; i < 10030; i++) Line(s, "Map", "INFO", "line " + i);
                v.Flush(); paused.Flush();
                Check("without Auto-scroll the view stays on its line when old entries go (" + top + ")", s.Entries.Count < 9000 && Top(v) == top);
                Check("... with the selection and the detail pane", ListOf(v).SelectedIndices.Count == 1 && Rows(v)[ListOf(v).SelectedIndices[0]].Message == "line 5003" && detail.Contains("line 5003") && ((TextBox)Part(v, "detail")).Text == detail);
                Check("a paused view doesn't change", Rows(paused).Count == before && Rows(paused)[0].Message == "line 0");
                Toggle(paused, "pause", false);
                Check("... and is up to date after Pause", Rows(paused).Count == s.Entries.Count);

                Line(s, "Map", "INFO", "not in the list yet");
                Exception error = null;
                try { typeof(LogView).GetMethod("SelectAll", Any).Invoke(v, null); }
                catch (TargetInvocationException ex) { error = ex.InnerException; }
                Check("Select all works while lines arrive, and selects every one", error == null && ListOf(v).SelectedIndices.Count == Rows(v).Count);
            }

            s = new LogStore();
            LogView errors = new LogView(s, null, true);
            int unread = 0;
            errors.UnreadErrors += delegate(int n) { unread += n; };
            using (Show(s, errors))
            {
                Line(s, "Map", "ERROR", "one");
                Toggle(errors, "pause", true);
                Line(s, "Map", "ERROR", "two");
                Check("errors are counted while the Errors tab is paused", unread == 2 && Rows(errors).Count == 1);
            }

            LogEntry ev = new LogEntry();
            ev.Message = "";
            ev.More = new List<string> { "", "===Event START===", "x" };
            Check("an event block has a line to search for", ev.FirstLine == "===Event START===");
            string[] values = new string[9];
            values[8] = "1a2c";
            Check("a game crash is told by its process", ClientCrashInfo.IsFrom(values, 0x1a2c) && !ClientCrashInfo.IsFrom(values, 77));
            values[8] = "0x1A2C";
            Check("... however Windows writes the number", ClientCrashInfo.IsFrom(values, 0x1a2c) && !ClientCrashInfo.IsFrom(values, 77) && ClientCrashInfo.IsFrom(null, 77));
        }
    }
}
