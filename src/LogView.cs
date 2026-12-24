using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace ZodiarkManager
{
    // One filtered view over the shared LogStore (a tab: All, Map, World, Lobby or Errors).
    public class LogView : UserControl
    {
        private readonly LogStore store;
        public readonly string SourceFilter;   // null = all servers
        public readonly bool ErrorsOnly;

        private readonly List<LogEntry> rows = new List<LogEntry>();
        private readonly ListView list;
        private readonly TextBox detail;
        private readonly SplitContainer split;
        private readonly ToolStripComboBox levelBox;
        private readonly ToolStripTextBox searchBox;
        private readonly ToolStripButton showPackets, showPathfinding, showMissing, autoScroll, pause;
        private readonly ToolStripLabel countLabel;
        private readonly Timer searchDelay;
        private bool dirty;
        private bool suppressDetail;
        private long clearedBeforeSeq;

        private static readonly Font MarkerFont = new Font("Consolas", 9f, FontStyle.Bold);
        private static readonly Font ListFont = new Font("Consolas", 9f);

        public event Action<int> UnreadErrors; // for tab badges

        public LogView(LogStore store, string sourceFilter, bool errorsOnly)
        {
            this.store = store;
            SourceFilter = sourceFilter;
            ErrorsOnly = errorsOnly;
            Dock = DockStyle.Fill;
            BackColor = Theme.Window;

            ToolStrip bar = new ToolStrip();
            bar.GripStyle = ToolStripGripStyle.Hidden;
            Theme.StyleStrip(bar);
            bar.Padding = new Padding(2, 4, 2, 4);
            bar.Items.Add(new ToolStripLabel("Level"));
            levelBox = new ToolStripComboBox();
            levelBox.DropDownStyle = ComboBoxStyle.DropDownList;
            levelBox.Items.AddRange(new object[] { "Trace", "Debug", "Info", "Warn", "Error" });
            levelBox.SelectedIndex = errorsOnly ? 3 : 1;
            levelBox.AutoSize = false;
            levelBox.Width = 70;
            levelBox.FlatStyle = FlatStyle.Flat;
            levelBox.BackColor = Theme.FieldBack;
            levelBox.ForeColor = Theme.Text;
            levelBox.SelectedIndexChanged += delegate { Rebuild(); };
            bar.Items.Add(levelBox);

            bar.Items.Add(new ToolStripLabel("Find"));
            searchBox = new ToolStripTextBox();
            searchBox.AutoSize = false;
            searchBox.Width = 220;
            searchBox.BackColor = Theme.FieldBack;
            searchBox.ForeColor = Theme.Text;
            searchBox.BorderStyle = BorderStyle.FixedSingle;
            searchBox.ToolTipText = "Filter: text that must appear in the entry (case-insensitive). Ctrl+F. Esc clears.";
            searchBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { searchBox.Text = ""; e.Handled = true; e.SuppressKeyPress = true; }
            };
            bar.Items.Add(searchBox);
            searchDelay = new Timer();
            searchDelay.Interval = 250;
            searchDelay.Tick += delegate { searchDelay.Stop(); Rebuild(); };
            searchBox.TextChanged += delegate { searchDelay.Stop(); searchDelay.Start(); };

            bar.Items.Add(new ToolStripSeparator());
            showPackets = Toggle(bar, "Packets", "Show raw packet dumps (Size:0x.. Opcode:0x..)", false);
            showPathfinding = Toggle(bar, "Pathfinding", "Show the 'Number of pathfinding calls' lines", false);
            showMissing = Toggle(bar, "Missing scripts", "Show 'Could not find script for actor' lines", false);
            bar.Items.Add(new ToolStripSeparator());
            autoScroll = Toggle(bar, "Auto-scroll", "Keep the newest entry in view", true);
            pause = Toggle(bar, "Pause", "Freeze this view (entries are still collected)", false);
            showPackets.CheckedChanged += delegate { Rebuild(); };
            showPathfinding.CheckedChanged += delegate { Rebuild(); };
            showMissing.CheckedChanged += delegate { Rebuild(); };
            pause.CheckedChanged += delegate { if (!pause.Checked) Rebuild(); };

            bar.Items.Add(new ToolStripSeparator());
            ToolStripButton copy = new ToolStripButton("Copy");
            copy.ToolTipText = "Copy the selected entries (all of them if none is selected)";
            copy.Click += delegate { CopySelected(); };
            bar.Items.Add(copy);
            ToolStripButton copyMarker = new ToolStripButton("Copy since marker");
            copyMarker.ToolTipText = "Copy everything shown in this view since the last marker";
            copyMarker.Click += delegate { CopySinceMarker(); };
            bar.Items.Add(copyMarker);
            ToolStripButton save = new ToolStripButton("Save...");
            save.ToolTipText = "Save the entries shown in this view to a text file";
            save.Click += delegate { SaveView(); };
            bar.Items.Add(save);
            ToolStripButton clear = new ToolStripButton("Clear");
            clear.ToolTipText = "Hide everything currently in this view (the log files are not touched)";
            clear.Click += delegate { clearedBeforeSeq = store.Entries.Count > 0 ? store.Entries[store.Entries.Count - 1].Seq + 1 : 0; Rebuild(); };
            bar.Items.Add(clear);
            countLabel = new ToolStripLabel("");
            countLabel.Alignment = ToolStripItemAlignment.Right;
            bar.Items.Add(countLabel);

            list = new ListView();
            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.VirtualMode = true;
            list.FullRowSelect = true;
            list.HideSelection = false;
            list.Font = ListFont;
            list.Columns.Add("Time", 95);
            list.Columns.Add("Server", 62);
            list.Columns.Add("Level", 55);
            list.Columns.Add("Message", 1200);
            Theme.StyleListView(list, Theme.LogBack, 1200);
            list.RetrieveVirtualItem += OnRetrieve;
            list.SelectedIndexChanged += delegate { ShowDetail(); };
            list.VirtualItemsSelectionRangeChanged += delegate { ShowDetail(); };
            list.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Control && e.KeyCode == Keys.C) { CopySelected(); e.Handled = true; }
                if (e.Control && e.KeyCode == Keys.A) { SelectAll(); e.Handled = true; }
            };
            typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(list, true, null);

            ContextMenuStrip menu = new ContextMenuStrip();
            Theme.StyleMenu(menu);
            menu.Items.Add("Copy", null, delegate { CopySelected(); });
            menu.Items.Add("Copy since last marker", null, delegate { CopySinceMarker(); });
            menu.Items.Add("Select all", null, delegate { SelectAll(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Find entries like this one", null, delegate
            {
                LogEntry e = Selected();
                if (e == null) return;
                string text = e.FirstLine;   // an event block has a blank message
                searchBox.Text = text.Length > 60 ? text.Substring(0, 60) : text;
            });
            list.ContextMenuStrip = menu;

            detail = new TextBox();
            detail.Dock = DockStyle.Fill;
            detail.Multiline = true;
            detail.ReadOnly = true;
            detail.ScrollBars = ScrollBars.Both;
            detail.WordWrap = false;
            detail.Font = ListFont;
            Theme.StyleTextBox(detail, Color.FromArgb(21, 18, 32));

            split = new SplitContainer();
            split.Dock = DockStyle.Fill;
            split.Orientation = Orientation.Horizontal;
            split.Panel1.Controls.Add(list);
            split.Panel2.Controls.Add(detail);
            split.FixedPanel = FixedPanel.Panel2;
            split.SplitterWidth = 5;
            Theme.StyleSplit(split);

            Controls.Add(split);
            Controls.Add(bar);

            store.Added += OnAdded;
            store.Updated += OnUpdated;
            store.Trimmed += OnTrimmed;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            SizeDetailPane();
            Rebuild();
        }

        // The detail pane keeps its height when the window is resized (FixedPanel). Pages start hidden, so wait
        // until the view has a real height before giving the pane its 130 pixels.
        private bool detailSized;

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            SizeDetailPane();
        }

        private void SizeDetailPane()
        {
            if (detailSized || split == null || split.Height < 300) return;
            try { split.SplitterDistance = split.Height - 130; detailSized = true; } catch (Exception) { }
        }

        private static ToolStripButton Toggle(ToolStrip bar, string text, string tip, bool on)
        {
            ToolStripButton b = new ToolStripButton(text);
            b.CheckOnClick = true;
            b.Checked = on;
            b.ToolTipText = tip;
            bar.Items.Add(b);
            return b;
        }

        public void FocusSearch()
        {
            searchBox.Focus();
            searchBox.SelectAll();
        }

        private LogLevel MinLevel
        {
            get { return (LogLevel)Math.Max(0, levelBox.SelectedIndex); }
        }

        public bool Matches(LogEntry e)
        {
            if (e.Seq < clearedBeforeSeq) return false;
            if (e.Kind == EntryKind.Marker) return true;
            if (SourceFilter != null && e.Source != SourceFilter) return false;
            if (ErrorsOnly)
            {
                bool bad = e.Level >= LogLevel.Error || e.IsLuaError || (e.Kind == EntryKind.Panel && e.Level >= LogLevel.Warn);
                if (!bad) return false;
            }
            if (e.Kind != EntryKind.Panel && e.Level < MinLevel && !e.IsLuaError) return false;
            if (e.Kind == EntryKind.Packet && !showPackets.Checked) return false;
            if (e.Kind == EntryKind.Pathfinding && !showPathfinding.Checked) return false;
            if (e.Kind == EntryKind.MissingScript && !showMissing.Checked) return false;
            if (e.IsBlank) return false;
            string q = searchBox.Text;
            if (q.Length > 0 && e.SearchText.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) return false;
            return true;
        }

        private void OnAdded(LogEntry e)
        {
            if (pause.Checked && !ErrorsOnly) return;
            if (!Matches(e)) return;
            if (ErrorsOnly && UnreadErrors != null) UnreadErrors(1);   // counts while paused too
            if (pause.Checked) return;
            rows.Add(e);
            dirty = true;
        }

        private void OnUpdated(LogEntry e)
        {
            if (pause.Checked || e.Dropped) return;
            dirty = true;   // the row may be on screen with new text
            // A blank entry becomes an event block once its lines arrive, so it may match now.
            // Other servers' lines can arrive in between, so insert it in sequence order, not at the end.
            int at = FindRow(e.Seq);
            if (at >= 0 || !Matches(e)) return;
            rows.Insert(~at, e);
        }

        // Binary search on Seq (rows are kept in Seq order). Returns the index, or the bitwise complement of the insert position.
        private int FindRow(long seq)
        {
            int lo = 0, hi = rows.Count - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                long s = rows[mid].Seq;
                if (s == seq) return mid;
                if (s < seq) lo = mid + 1; else hi = mid - 1;
            }
            return ~lo;
        }

        // The store dropped entries: drop the same rows instead of rebuilding every view, and keep the first
        // visible row, the selection and the detail pane on the entries they were on.
        private void OnTrimmed()
        {
            if (pause.Checked) return;   // stays as it is; switching Pause off rebuilds the view

            int[] newIndex = new int[rows.Count];
            int kept = 0;
            for (int i = 0; i < newIndex.Length; i++) newIndex[i] = rows[i].Dropped ? -1 : kept++;
            if (kept == newIndex.Length) return;

            LogEntry shown = Selected();
            ListViewItem topItem = list.IsHandleCreated ? list.TopItem : null;
            ListViewItem focusItem = list.IsHandleCreated ? list.FocusedItem : null;
            int top = topItem == null ? -1 : topItem.Index;
            int focus = focusItem == null ? -1 : focusItem.Index;
            // Rows are selected one by one, so a very large selection is given up (Copy without one copies all).
            int[] selected = new int[list.SelectedIndices.Count <= 2000 ? list.SelectedIndices.Count : 0];
            if (selected.Length > 0) list.SelectedIndices.CopyTo(selected, 0);

            rows.RemoveAll(e => e.Dropped);
            suppressDetail = true;
            list.BeginUpdate();
            try
            {
                list.SelectedIndices.Clear();
                list.VirtualListSize = rows.Count;
                foreach (int i in selected)
                    if (i < newIndex.Length && newIndex[i] >= 0) list.SelectedIndices.Add(newIndex[i]);
                if (focus >= 0 && focus < newIndex.Length && newIndex[focus] >= 0) list.FocusedItem = list.Items[newIndex[focus]];
                while (top >= 0 && top < newIndex.Length && newIndex[top] < 0) top++;
                if (top >= 0 && top < newIndex.Length) list.TopItem = list.Items[newIndex[top]];
            }
            finally
            {
                list.EndUpdate();
                suppressDetail = false;
            }
            if (Selected() != shown) ShowDetail();
            dirty = true;
        }

        // Called by the form's UI timer so bursts of lines cause one repaint.
        public void Flush()
        {
            if (!dirty) return;
            dirty = false;
            list.VirtualListSize = rows.Count;
            countLabel.Text = rows.Count + " shown";
            if (autoScroll.Checked && rows.Count > 0 && list.SelectedIndices.Count <= 1)
            {
                try { list.EnsureVisible(rows.Count - 1); } catch (Exception) { }
            }
            Theme.FitLastColumn(list);
            list.Invalidate();
        }

        public void Rebuild()
        {
            rows.Clear();
            foreach (LogEntry e in store.Entries)
                if (Matches(e)) rows.Add(e);
            list.SelectedIndices.Clear();
            list.VirtualListSize = rows.Count;
            countLabel.Text = rows.Count + " shown";
            if (autoScroll.Checked && rows.Count > 0)
            {
                try { list.EnsureVisible(rows.Count - 1); } catch (Exception) { }
            }
            Theme.FitLastColumn(list);
            list.Invalidate();
            detail.Text = "";
        }

        private void OnRetrieve(object sender, RetrieveVirtualItemEventArgs ev)
        {
            if (ev.ItemIndex < 0 || ev.ItemIndex >= rows.Count)
            {
                ev.Item = new ListViewItem(new string[] { "", "", "", "" });
                return;
            }
            LogEntry e = rows[ev.ItemIndex];
            string summary = e.Summary;
            if (summary.Length > 2000) summary = summary.Substring(0, 2000);
            ListViewItem item = new ListViewItem(new string[]
            {
                e.Time.ToString("HH:mm:ss.fff"),
                e.Source,
                e.Kind == EntryKind.Marker ? "NOTE" : e.Level.ToString().ToUpperInvariant(),
                summary
            });
            Colorize(item, e);
            ev.Item = item;
        }

        // Colours chosen to read on the dark log background.
        private static void Colorize(ListViewItem item, LogEntry e)
        {
            if (e.Kind == EntryKind.Marker)
            {
                item.BackColor = Color.FromArgb(62, 48, 98);
                item.ForeColor = Color.FromArgb(232, 220, 255);
                item.Font = MarkerFont;
                return;
            }
            if (e.Kind == EntryKind.Panel)
            {
                item.ForeColor = e.Level >= LogLevel.Error ? Color.White
                               : e.Level == LogLevel.Warn ? Color.FromArgb(240, 204, 150)
                               : Color.FromArgb(160, 190, 240);
                item.BackColor = e.Level >= LogLevel.Error ? Color.FromArgb(130, 34, 30)
                               : e.Level == LogLevel.Warn ? Color.FromArgb(66, 48, 22)
                               : Color.FromArgb(26, 36, 58);
                return;
            }
            if (e.Level >= LogLevel.Error) { item.ForeColor = Color.FromArgb(244, 128, 112); item.BackColor = Color.FromArgb(54, 24, 26); return; }
            if (e.IsLuaError) { item.ForeColor = Color.FromArgb(220, 150, 235); return; }
            if (e.Level == LogLevel.Warn) { item.ForeColor = Theme.Amber; return; }
            if (e.Kind == EntryKind.Event) { item.ForeColor = Color.FromArgb(126, 172, 240); return; }
            if (e.Kind == EntryKind.Packet || e.Kind == EntryKind.Pathfinding || e.Kind == EntryKind.MissingScript) { item.ForeColor = Color.FromArgb(112, 114, 124); return; }

            string m = e.Message;
            if (m.StartsWith("[combat]")) item.ForeColor = Color.FromArgb(132, 200, 132);
            else if (m.StartsWith("[zone]")) item.ForeColor = Color.FromArgb(104, 196, 200);
            else if (m.StartsWith("[refresh]")) item.ForeColor = Color.FromArgb(184, 146, 234);
            else if (m.IndexOf("has been added to the session list", StringComparison.Ordinal) >= 0) { item.ForeColor = Color.FromArgb(146, 222, 146); item.Font = MarkerFont; }
            else if (e.Level == LogLevel.Debug || e.Level == LogLevel.Trace) item.ForeColor = Color.FromArgb(150, 148, 140);
        }

        private LogEntry Selected()
        {
            if (list.SelectedIndices.Count == 0) return null;
            int i = list.SelectedIndices[0];
            return i < rows.Count ? rows[i] : null;
        }

        private void ShowDetail()
        {
            if (suppressDetail) return;
            LogEntry e = Selected();
            if (e == null) { detail.Text = ""; return; }
            string text = e.FullText;
            if (text.Length > 200000) text = text.Substring(0, 200000) + Environment.NewLine + "...";
            detail.Text = text.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
        }

        private void SelectAll()
        {
            // Rows that arrived since the last Flush are not in the list yet.
            if (list.VirtualListSize != rows.Count) list.VirtualListSize = rows.Count;
            if (rows.Count == 0 || !list.IsHandleCreated) return;
            // Item -1 means every row, in one step. Adding them one by one takes seconds in a large view.
            LVITEM all = new LVITEM();
            all.state = all.stateMask = LVIS_SELECTED;
            suppressDetail = true;
            try { SendMessage(list.Handle, LVM_SETITEMSTATE, new IntPtr(-1), ref all); }
            finally { suppressDetail = false; }
            ShowDetail();
        }

        private const int LVM_SETITEMSTATE = 0x102B;
        private const uint LVIS_SELECTED = 0x2;

        [StructLayout(LayoutKind.Sequential)]
        private struct LVITEM
        {
            public uint mask;
            public int iItem, iSubItem;
            public uint state, stateMask;
            public IntPtr pszText;
            public int cchTextMax, iImage;
            public IntPtr lParam;
            public int iIndent, iGroupId;
            public uint cColumns;
            public IntPtr puColumns, piColFmt;
            public int iGroup;
        }

        [DllImport("user32", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref LVITEM lParam);

        private static string Join(IEnumerable<LogEntry> entries)
        {
            StringBuilder sb = new StringBuilder();
            foreach (LogEntry e in entries)
                sb.AppendLine(e.FullText);
            return sb.ToString();
        }

        private void SetClipboard(string text, string what)
        {
            if (text.Length == 0) { MessageBox.Show(this, "Nothing to copy.", "Copy", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            try { Clipboard.SetText(text); }
            catch (Exception ex) { MessageBox.Show(this, "Could not copy: " + ex.Message, "Copy"); return; }
            countLabel.Text = what + " copied";
        }

        private void CopySelected()
        {
            List<LogEntry> sel = new List<LogEntry>();
            if (list.SelectedIndices.Count == 0) sel.AddRange(rows);
            else foreach (int i in list.SelectedIndices) if (i < rows.Count) sel.Add(rows[i]);
            SetClipboard(Join(sel), sel.Count + " entries");
        }

        private void CopySinceMarker()
        {
            int start = -1;
            for (int i = rows.Count - 1; i >= 0; i--)
                if (rows[i].Kind == EntryKind.Marker) { start = i; break; }
            if (start < 0)
            {
                MessageBox.Show(this, "There is no marker in this view yet. Add one with the Marker box at the top (Ctrl+M).", "Copy since marker", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SetClipboard(Join(rows.GetRange(start, rows.Count - start)), (rows.Count - start) + " entries");
        }

        private void SaveView()
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.RestoreDirectory = true;
                d.Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*";
                d.FileName = "log_" + (SourceFilter ?? (ErrorsOnly ? "errors" : "all")) + "_" + DateTime.Now.ToString("yyyy-MM-dd_HHmm") + ".txt";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { File.WriteAllText(d.FileName, Join(rows)); }
                catch (Exception ex) { MessageBox.Show(this, "Could not save:\n\n" + ex.Message, "Save", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }
}
