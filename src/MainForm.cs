using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ZodiarkManager
{
    public class MainForm : Form
    {
        private static readonly string[] Keys3 = { "Lobby", "World", "Map" };

        private readonly Settings settings;
        private readonly string settingsPath;
        private readonly string smokeReport;

        private readonly LogStore store = new LogStore();
        private readonly List<LogTailer> tailers = new List<LogTailer>();
        private readonly Dictionary<string, ServerController> servers = new Dictionary<string, ServerController>();
        private readonly Dictionary<string, ServerCard> cards = new Dictionary<string, ServerCard>();
        private readonly List<LogView> views = new List<LogView>();
        private readonly ScriptSync scriptSync = new ScriptSync();

        private ThemedTabs tabs;
        private ThemedTabPage errorsTab;
        private int unreadErrors;
        private TextBox markerBox;
        private Button startAllBtn, stopAllBtn, restartAllBtn;
        private Banner banner;
        private readonly ToolTip tips = new ToolTip();
        private ToolStripStatusLabel dbStatus, clientStatus, scriptsStatus, entriesStatus;
        private SplitContainer mainSplit;
        private NotifyIcon tray;

        // Maintenance panel
        private readonly Dictionary<string, Label> logLevelLabels = new Dictionary<string, Label>();
        private readonly Dictionary<string, Button> logLevelButtons = new Dictionary<string, Button>();
        private Label scriptsLabel;
        private ListView activity;

        private Timer uiTimer, pollTimer;
        private int pollTick;
        private bool busy;
        private bool initialLoadDone;
        private bool wasMaximized; // the last state that wasn't minimized
        private ScriptSyncResult lastScripts;
        private bool scriptCheckRunning;
        private DateTime mapExeTime = DateTime.MinValue;
        private readonly Dictionary<int, DateTime> clientPids = new Dictionary<int, DateTime>();
        private bool dbUp;

        private static readonly Regex LoginRx = new Regex(@"^(.+) has been added to the session list\.", RegexOptions.Compiled);
        private static readonly Regex LobbyRx = new Regex(@"^User (\d+) => (Character Created|Character deleted|Character reserved) ""(.+)""|^User (\d+) => Select character id (\d+)", RegexOptions.Compiled);

        public MainForm(Settings settings, string settingsPath, string smokeReport)
        {
            this.settings = settings;
            this.settingsPath = settingsPath;
            this.smokeReport = smokeReport;
            store.MaxEntries = Math.Max(10000, settings.MaxLogEntries);

            Text = "Zodiark Manager " + Version + "  —  " + settings.ServerRoot;
            Icon = Art.PanelIcon() ?? SystemIcons.Application;
            KeyPreview = true;
            Font = new Font("Segoe UI", 9f);
            Theme.ApplyToForm(this);
            MinimumSize = new Size(1000, 650);
            StartPosition = FormStartPosition.Manual;
            Size = new Size(settings.WindowWidth, settings.WindowHeight);
            // -1, -1 means never saved. Other negative values are fine: a monitor to the left, or a window at the left edge.
            if (!(settings.WindowX == -1 && settings.WindowY == -1) && IsOnScreen(new Rectangle(settings.WindowX, settings.WindowY, settings.WindowWidth, settings.WindowHeight)))
                Location = new Point(settings.WindowX, settings.WindowY);
            else
                StartPosition = FormStartPosition.CenterScreen;
            wasMaximized = settings.WindowMaximized;
            if (settings.WindowMaximized) WindowState = FormWindowState.Maximized;

            foreach (string k in Keys3)
            {
                ServerController c = new ServerController(k, settings);
                c.UnexpectedExit += OnUnexpectedExit;
                servers[k] = c;
            }

            BuildUi();

            store.Added += OnLogEntry;
            foreach (string k in Keys3)
            {
                string key = k;
                tailers.Add(new LogTailer(key, day => settings.LogPath(key, day)));
            }

            uiTimer = new Timer();
            uiTimer.Interval = 250;
            uiTimer.Tick += delegate { foreach (LogView v in views) v.Flush(); };
            pollTimer = new Timer();
            pollTimer.Interval = 1000;
            pollTimer.Tick += delegate { PollAll(); };
        }

        public static string Version
        {
            get { Version v = Assembly.GetExecutingAssembly().GetName().Version; return v.Major + "." + v.Minor + "." + v.Build; }
        }

        private static bool IsOnScreen(Rectangle r)
        {
            foreach (Screen s in Screen.AllScreens)
                if (s.WorkingArea.IntersectsWith(r)) return true;
            return false;
        }

        // ------------------------------------------------------------------ UI

        private void BuildUi()
        {
            banner = new Banner();
            banner.Dock = DockStyle.Top;
            banner.Caption = "FINAL FANTASY XIV 1.23b  ·  Zodiark Servers  ·  version " + Version;

            // Command bar: the silver Start All and its partners at the left, the marker in the middle, the rest at the right.
            Panel commands = new Panel();
            commands.Dock = DockStyle.Top;
            commands.Height = 48;
            commands.BackColor = Theme.Window;
            commands.Padding = new Padding(10, 8, 10, 6);

            FlowLayoutPanel leftGroup = new FlowLayoutPanel();
            leftGroup.Dock = DockStyle.Fill;
            leftGroup.WrapContents = false;
            leftGroup.BackColor = Theme.Window;

            AccentButton start = new AccentButton();
            start.Text = "Start All";
            start.ShowPlayIcon = true;
            start.Size = new Size(118, 32);
            start.Margin = new Padding(0, 0, 6, 0);
            start.Click += delegate { StartAll(); };
            tips.SetToolTip(start, "Start Lobby and Map, wait for the Map Server's port, then start World");
            leftGroup.Controls.Add(start);
            startAllBtn = start;
            stopAllBtn = CommandButton(leftGroup, "■  Stop All", "Stop World, Map, then Lobby", delegate { StopAll(true); });
            restartAllBtn = CommandButton(leftGroup, "↻  Restart All", "Stop all servers, then Start All", delegate { RestartAll(); });

            Label markerLabel = Theme.MakeCaption("Marker");
            markerLabel.Margin = new Padding(18, 8, 6, 0);
            leftGroup.Controls.Add(markerLabel);
            markerBox = new TextBox();
            Field markerField = new Field(markerBox);
            markerField.Width = 260;
            markerField.Margin = new Padding(0, 3, 6, 0);
            tips.SetToolTip(markerBox, "Type what you are about to test and press Enter. The marker appears in every log view and is saved to the notes file (Ctrl+M).");
            markerBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { AddMarker(); e.Handled = true; e.SuppressKeyPress = true; }
            };
            leftGroup.Controls.Add(markerField);
            CommandButton(leftGroup, "Add marker", "Add a timestamped marker to the logs", delegate { AddMarker(); });
            CommandButton(leftGroup, "Copy since marker", "Copy all servers' log entries since the last marker (as shown in the All tab)", delegate { CopyAllSinceMarker(); });

            FlowLayoutPanel rightGroup = new FlowLayoutPanel();
            rightGroup.Dock = DockStyle.Right;
            rightGroup.AutoSize = true;
            rightGroup.WrapContents = false;
            rightGroup.BackColor = Theme.Window;
            EventHandler openPhpMyAdmin = delegate { OpenPath(settings.PhpMyAdminUrl); };
            EventHandler openServerFolder = delegate { OpenPath(settings.ServerRoot); };
            EventHandler openNotes = delegate { OpenNotes(); };
            Button phpMyAdminBtn = CommandButton(rightGroup, "phpMyAdmin", "Open phpMyAdmin in the browser", openPhpMyAdmin);
            Button serverFolderBtn = CommandButton(rightGroup, "Server folder", "Open the server checkout", openServerFolder);
            Button notesBtn = CommandButton(rightGroup, "Notes", "Open today's marker notes", openNotes);
            CommandButton(rightGroup, "Settings", "Paths, ports and behaviour", delegate { ShowSettings(); });
            ContextMenuStrip moreMenu = new ContextMenuStrip();
            Theme.StyleMenu(moreMenu);
            moreMenu.Items.Add("Change server folder...", null, delegate { ChangeServerFolder(); });
            moreMenu.Items.Add("Create desktop and Start menu shortcuts", null, delegate { CreateShortcuts(); });
            moreMenu.Items.Add("Open the manager's folder", null, delegate { OpenPath(AppDomain.CurrentDomain.BaseDirectory); });
            moreMenu.Items.Add(new ToolStripSeparator());
            moreMenu.Items.Add("About", null, delegate
            {
                MessageBox.Show(this, "Zodiark Manager " + Version + "\n\nStarts, stops and monitors the Project Meteor Lobby, World and Map servers.\n\nMIT licence. See README.md and the licence file next to the manager.",
                    "About", MessageBoxButtons.OK, MessageBoxIcon.Information);
            });
            Button more = null;
            more = CommandButton(rightGroup, "More  ▾", "Server folder, shortcuts and About", delegate { moreMenu.Show(more, new Point(0, more.Height)); });
            more.Margin = new Padding(0);

            commands.Controls.Add(leftGroup);
            commands.Controls.Add(rightGroup);

            // In a narrow window the marker box gets shorter, and then these buttons move into the More menu one by one.
            Button[] movable = { phpMyAdminBtn, serverFolderBtn, notesBtn };
            EventHandler[] actions = { openPhpMyAdmin, openServerFolder, openNotes };
            for (int i = 0; i < movable.Length; i++)
            {
                Button b = movable[i];
                ToolStripItem item = new ToolStripMenuItem(b.Text, null, actions[i]);
                item.Visible = false;
                b.Tag = item;
                moreMenu.Items.Insert(i, item);
            }
            ToolStripSeparator movedLine = new ToolStripSeparator();
            movedLine.Visible = false;
            moreMenu.Items.Insert(movable.Length, movedLine);
            EventHandler fit = delegate { FitCommandBar(commands, leftGroup, rightGroup, markerField, movable, movedLine); };
            commands.SizeChanged += fit;
            Load += fit;

            // Top half: server cards + maintenance.
            TableLayoutPanel cardsRow = new TableLayoutPanel();
            cardsRow.Dock = DockStyle.Fill;
            cardsRow.BackColor = Theme.Window;
            cardsRow.Padding = new Padding(5, 2, 5, 2);
            cardsRow.ColumnCount = 4;
            cardsRow.RowCount = 1;
            cardsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22f));
            cardsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22f));
            cardsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22f));
            cardsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
            cardsRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            int col = 0;
            foreach (string k in Keys3)
            {
                ServerCard card = new ServerCard(this, servers[k]);
                cards[k] = card;
                cardsRow.Controls.Add(card, col++, 0);
            }
            cardsRow.Controls.Add(BuildMaintenance(), 3, 0);

            // Bottom half: log tabs.
            tabs = new ThemedTabs();
            tabs.Dock = DockStyle.Fill;
            tabs.Padding = new Padding(8, 0, 8, 0);
            AddViewTab("All servers", null, false);
            AddViewTab("Map", "Map", false);
            AddViewTab("World", "World", false);
            AddViewTab("Lobby", "Lobby", false);
            errorsTab = AddViewTab("Errors", null, true);
            tabs.SelectedIndexChanged += delegate
            {
                if (tabs.SelectedTab == errorsTab) { unreadErrors = 0; errorsTab.Text = "Errors"; errorsTab.Alert = false; }
            };

            mainSplit = new SplitContainer();
            mainSplit.Dock = DockStyle.Fill;
            mainSplit.Orientation = Orientation.Horizontal;
            mainSplit.SplitterWidth = 5;
            Theme.StyleSplit(mainSplit);
            mainSplit.Panel1.Controls.Add(cardsRow);
            mainSplit.Panel2.Controls.Add(tabs);

            StatusStrip status = new StatusStrip();
            Theme.StyleStrip(status);
            status.Padding = new Padding(6, 2, 6, 2);
            dbStatus = new ToolStripStatusLabel("MySQL: ?");
            clientStatus = new ToolStripStatusLabel("Game client: ?");
            scriptsStatus = new ToolStripStatusLabel("Scripts: ?");
            entriesStatus = new ToolStripStatusLabel("");
            entriesStatus.Spring = true;
            entriesStatus.TextAlign = ContentAlignment.MiddleRight;
            entriesStatus.ForeColor = Theme.Muted;
            foreach (ToolStripStatusLabel l in new[] { dbStatus, clientStatus, scriptsStatus })
                l.Padding = new Padding(4, 0, 8, 0);
            status.Items.AddRange(new ToolStripItem[] { dbStatus, new ToolStripSeparator(), clientStatus, new ToolStripSeparator(), scriptsStatus, entriesStatus });

            Controls.Add(mainSplit);
            Controls.Add(commands);
            Controls.Add(banner);
            Controls.Add(status);

            tray = new NotifyIcon();
            tray.Icon = Icon;
            tray.Text = "Zodiark Manager";
            tray.Visible = true;
            ContextMenuStrip trayMenu = new ContextMenuStrip();
            Theme.StyleMenu(trayMenu);
            trayMenu.Items.Add("Show Zodiark Manager", null, delegate { RestoreFromTray(); });
            trayMenu.Items.Add("Start All", null, delegate { StartAll(); });
            trayMenu.Items.Add("Stop All", null, delegate { StopAll(true); });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Close Zodiark Manager (servers keep running)", null, delegate { Close(); });
            tray.ContextMenuStrip = trayMenu;
            tray.DoubleClick += delegate { RestoreFromTray(); };
            tray.BalloonTipClicked += delegate { RestoreFromTray(); };
        }

        private static void FitCommandBar(Control bar, Control left, Control right, Control marker, Button[] movable, ToolStripItem movedLine)
        {
            const int widest = 260, narrowest = 150;
            int room = bar.ClientSize.Width - bar.Padding.Horizontal - left.Controls.Cast<Control>().Sum(x => x.Margin.Horizontal + (x == marker ? 0 : x.Width));
            int rightWidth = right.Controls.Cast<Control>().Sum(x => x.Margin.Horizontal + x.Width);
            int moved = 0;
            while (moved < movable.Length && room - rightWidth < narrowest)
            {
                rightWidth -= movable[moved].Margin.Horizontal + movable[moved].Width;
                moved++;
            }
            for (int i = 0; i < movable.Length; i++)
            {
                movable[i].Visible = i >= moved;
                ((ToolStripItem)movable[i].Tag).Visible = i < moved;
            }
            movedLine.Visible = moved > 0;
            marker.Width = Math.Max(narrowest, Math.Min(widest, room - rightWidth));
        }

        private Button CommandButton(Control parent, string text, string tip, EventHandler click)
        {
            Button b = new RoundButton();
            b.Text = text;
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.MinimumSize = new Size(0, 32);
            b.Padding = new Padding(8, 0, 8, 0);
            b.Margin = new Padding(0, 0, 6, 0);
            Theme.StyleButton(b);
            b.Click += click;
            tips.SetToolTip(b, tip);
            parent.Controls.Add(b);
            return b;
        }

        private ThemedTabPage AddViewTab(string title, string source, bool errorsOnly)
        {
            LogView v = new LogView(store, source, errorsOnly);
            views.Add(v);
            ThemedTabPage p = new ThemedTabPage(title);
            p.Controls.Add(v);
            tabs.Add(p);
            if (errorsOnly)
            {
                v.UnreadErrors += delegate(int n)
                {
                    if (!initialLoadDone || tabs.SelectedTab == errorsTab) return;
                    unreadErrors += n;
                    errorsTab.Text = "Errors (" + unreadErrors + ")";
                    errorsTab.Alert = true;
                };
            }
            return p;
        }

        private Control BuildMaintenance()
        {
            Card g = new Card();
            g.Text = "Maintenance";
            g.Dock = DockStyle.Fill;

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 1;
            t.RowCount = 4;
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            FlowLayoutPanel levels = new FlowLayoutPanel();
            levels.AutoSize = true;
            levels.WrapContents = true;
            levels.Dock = DockStyle.Fill;
            Label title = Theme.MakeCaption("File log level:");
            title.Margin = new Padding(0, 7, 4, 0);
            levels.Controls.Add(title);
            ToolTip tip = tips;
            foreach (string k in Keys3)
            {
                string key = k;
                Label l = new Label();
                l.AutoSize = true;
                l.Margin = new Padding(6, 7, 2, 0);
                l.Text = k + ": ?";
                Button b = new RoundButton();
                b.Text = "Debug";
                b.AutoSize = true;
                b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                b.Margin = new Padding(0, 2, 4, 0);
                b.MinimumSize = new Size(0, 27);
                b.Padding = new Padding(4, 0, 4, 0);
                Theme.StyleButton(b);
                b.Click += delegate { ToggleLogLevel(key); };
                tip.SetToolTip(b, "Change the file logger level in " + k + " Server's NLog.config. NLog reloads it automatically; no restart needed. A rebuild resets it to Info.");
                logLevelLabels[k] = l;
                logLevelButtons[k] = b;
                // Label and button wrap together.
                FlowLayoutPanel pair = new FlowLayoutPanel();
                pair.AutoSize = true;
                pair.WrapContents = false;
                pair.Margin = new Padding(0);
                pair.Controls.Add(l);
                pair.Controls.Add(b);
                levels.Controls.Add(pair);
            }
            t.Controls.Add(levels, 0, 0);

            FlowLayoutPanel scripts = new FlowLayoutPanel();
            scripts.AutoSize = true;
            scripts.Dock = DockStyle.Fill;
            Label st = Theme.MakeCaption("Scripts (Data\\scripts → build):");
            st.Margin = new Padding(0, 7, 4, 0);
            scriptsLabel = new Label();
            scriptsLabel.AutoSize = true;
            scriptsLabel.Margin = new Padding(0, 7, 6, 0);
            scriptsLabel.Text = "checking...";
            Button sync = new RoundButton();
            sync.Text = "Sync now";
            sync.AutoSize = true;
            sync.MinimumSize = new Size(0, 27);
            Theme.StyleButton(sync);
            sync.Click += delegate { SyncScripts(true); };
            tip.SetToolTip(sync, "Copy changed and missing scripts from Data\\scripts to the Map Server's build folder. Scripts load from disk on each use, so no restart is needed.");
            Button det = new RoundButton();
            det.Text = "Details";
            det.AutoSize = true;
            det.MinimumSize = new Size(0, 27);
            Theme.StyleButton(det);
            det.Click += delegate { ShowScriptDetails(); };
            scripts.Controls.Add(st);
            scripts.Controls.Add(scriptsLabel);
            scripts.Controls.Add(sync);
            scripts.Controls.Add(det);
            t.Controls.Add(scripts, 0, 1);

            Label actTitle = Theme.MakeCaption("Player activity (logins, character create/delete/select):");
            actTitle.Margin = new Padding(0, 8, 0, 4);
            t.Controls.Add(actTitle, 0, 2);

            activity = new ListView();
            activity.Dock = DockStyle.Fill;
            activity.View = View.Details;
            activity.FullRowSelect = true;
            activity.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            activity.Columns.Add("Time", 70);
            activity.Columns.Add("Event", 110);
            activity.Columns.Add("Detail", 260);
            Theme.StyleListView(activity, Theme.LogBack, 120);
            t.Controls.Add(activity, 0, 3);

            g.Controls.Add(t);
            return g;
        }

        // ------------------------------------------------------------------ lifecycle

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try { mainSplit.SplitterDistance = Math.Max(180, Math.Min(settings.SplitterDistance, mainSplit.Height - 200)); } catch (Exception) { }

            Cursor = Cursors.WaitCursor;
            long initial = Math.Max(64, settings.InitialLogKilobytes) * 1024L;
            // First the servers that already run, then their logs: a crash in the log only counts for a server that is known.
            foreach (ServerController c in servers.Values) c.TryAttach();
            foreach (LogTailer t in tailers) t.Poll(store, initial);
            initialLoadDone = true;
            Cursor = Cursors.Default;
            store.AddPanel("Manager", LogLevel.Info, "Zodiark Manager started. Server root: " + settings.ServerRoot, EntryKind.Panel);
            foreach (LogView v in views) v.Rebuild();

            try { mapExeTime = File.GetLastWriteTime(settings.ExePath("Map")); } catch (Exception) { }
            PollAll();
            uiTimer.Start();
            pollTimer.Start();

            if (smokeReport != null)
            {
                Timer t2 = new Timer();
                t2.Interval = 4000;
                t2.Tick += delegate { t2.Stop(); WriteSmokeReport(); Close(); };
                t2.Start();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState != FormWindowState.Minimized) wasMaximized = WindowState == FormWindowState.Maximized;
            if (WindowState == FormWindowState.Minimized && settings.MinimizeToTray && tray != null)
            {
                Hide();
                tray.ShowBalloonTip(1500, "Zodiark Manager", "Still running here. Double-click to open.", ToolTipIcon.Info);
            }
        }

        private void RestoreFromTray()
        {
            FormWindowState restore = wasMaximized ? FormWindowState.Maximized : FormWindowState.Normal;
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = restore;
            Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (busy && smokeReport == null && e.CloseReason != CloseReason.WindowsShutDown)
            {
                if (MessageBox.Show(this, "A start or stop sequence is still running. Close anyway?", "Zodiark Manager", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
            }
            settings.WindowMaximized = wasMaximized;
            if (WindowState == FormWindowState.Normal)
            {
                settings.WindowX = Left;
                settings.WindowY = Top;
                settings.WindowWidth = Width;
                settings.WindowHeight = Height;
            }
            settings.SplitterDistance = mainSplit.SplitterDistance;
            if (smokeReport == null) SaveSettings(false);
            base.OnFormClosing(e);
        }

        // Not in OnFormClosing: Windows also calls that to ask about a shutdown, which the user can still cancel.
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            pollTimer.Stop();
            uiTimer.Stop();
            tray.Visible = false;
            tray.Dispose();
            base.OnFormClosed(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F))
            {
                LogView v = CurrentView();
                if (v != null) v.FocusSearch();
                return true;
            }
            if (keyData == (Keys.Control | Keys.M))
            {
                markerBox.Focus();
                return true;
            }
            if (keyData == Keys.F5)
            {
                RefreshMaintenance(true);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private LogView CurrentView()
        {
            if (tabs.SelectedTab == null || tabs.SelectedTab.Controls.Count == 0) return null;
            return tabs.SelectedTab.Controls[0] as LogView;
        }

        // ------------------------------------------------------------------ polling

        private void PollAll()
        {
            pollTick++;
            foreach (ServerController c in servers.Values) if (c.Proc == null) c.TryAttach();
            long initial = Math.Max(64, settings.InitialLogKilobytes) * 1024L;
            foreach (LogTailer t in tailers) t.Poll(store, initial);

            ListeningPorts ports = ListeningPorts.Now();
            foreach (ServerController c in servers.Values) c.Poll(ports);
            foreach (ServerCard card in cards.Values) card.UpdateView();
            foreach (string k in Keys3) banner.SetLight(k, ServerCard.StateColor(servers[k].State));

            // Database
            if (Net.IsLocal(settings.MySqlHost)) dbUp = ports.Any(settings.MySqlPort);
            else if (pollTick % 5 == 1)
            {
                string host = settings.MySqlHost;
                int port = settings.MySqlPort;
                Task.Run(() => Net.CanConnect(host, port, 800)).ContinueWith(t => { dbUp = t.Result; }, TaskScheduler.FromCurrentSynchronizationContext());
            }
            dbStatus.Text = "MySQL " + settings.MySqlHost + ":" + settings.MySqlPort + (dbUp ? "  up" : "  NOT reachable");
            dbStatus.ForeColor = dbUp ? Theme.Good : Theme.Bad;

            if (pollTick % 2 == 0) PollClient();
            if (pollTick % 5 == 1) RefreshMaintenance(false);
            if (pollTick % 3 == 0) CheckNewBuild();

            entriesStatus.Text = store.Entries.Count.ToString("N0") + " log entries in memory   " + DateTime.Now.ToString("HH:mm:ss");

            UpdateCommands();
            // NotifyIcon.Text throws above 63 characters, so cut the text before assigning it.
            string tip = "Zodiark Manager: " + String.Join(", ", Keys3.Select(k => k + " " + (servers[k].State == ServerState.Running ? "up" : ServerController.StateText(servers[k].State).ToLowerInvariant())).ToArray());
            tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        }

        private void UpdateCommands()
        {
            // Stop All also cancels the automatic restart of a crashed server.
            stopAllBtn.Enabled = !busy && servers.Values.Any(s => s.IsAlive || s.State == ServerState.Crashed);
            startAllBtn.Enabled = !busy;
            restartAllBtn.Enabled = !busy;
        }

        private void PollClient()
        {
            Process[] procs;
            try { procs = Process.GetProcessesByName(settings.GameClientProcess); }
            catch (Exception) { procs = new Process[0]; }

            HashSet<int> now = new HashSet<int>();
            foreach (Process p in procs)
            {
                now.Add(p.Id);
                if (!clientPids.ContainsKey(p.Id))
                {
                    DateTime st = DateTime.Now;
                    try { st = p.StartTime; } catch (Exception) { }
                    clientPids[p.Id] = st;
                    if (initialLoadDone && (DateTime.Now - st).TotalSeconds < 30)
                        store.AddPanel("Manager", LogLevel.Info, "Game client started (PID " + p.Id + ").", EntryKind.Panel);
                }
            }
            foreach (int pid in clientPids.Keys.ToList())
            {
                if (now.Contains(pid)) continue;
                clientPids.Remove(pid);
                DateTime since = DateTime.Now.AddMinutes(-2);
                int id = pid;
                // Windows writes the crash event a few seconds after the process ends.
                Task.Run(() =>
                {
                    System.Threading.Thread.Sleep(6000);
                    string crash = ClientCrashInfo.FindRecentCrash(settings.GameClientProcess, since, id);
                    if (crash == null) { System.Threading.Thread.Sleep(10000); crash = ClientCrashInfo.FindRecentCrash(settings.GameClientProcess, since, id); }
                    return crash;
                }).ContinueWith(t =>
                {
                    if (IsDisposed) return;
                    if (t.Result != null)
                    {
                        store.AddPanel("Manager", LogLevel.Error, "Game client (PID " + id + ") " + t.Result + ".", EntryKind.Panel);
                        AddActivity("Client crash", t.Result);
                        Balloon("Game client crashed", t.Result, ToolTipIcon.Error);
                    }
                    else
                        store.AddPanel("Manager", LogLevel.Info, "Game client closed (PID " + id + ").", EntryKind.Panel);
                }, TaskScheduler.FromCurrentSynchronizationContext());
            }

            if (clientPids.Count == 0) { clientStatus.Text = "Game client: not running"; clientStatus.ForeColor = Theme.Muted; }
            else
            {
                KeyValuePair<int, DateTime> first = clientPids.First();
                clientStatus.Text = "Game client: running (PID " + first.Key + ", since " + first.Value.ToString("HH:mm") + ")";
                clientStatus.ForeColor = Theme.Good;
            }
        }

        private void RefreshMaintenance(bool force)
        {
            foreach (string k in Keys3)
            {
                string lvl = NLogLevel.Read(settings.NLogConfigPath(k));
                Label l = logLevelLabels[k];
                Button b = logLevelButtons[k];
                if (lvl == null)
                {
                    l.Text = k + ": n/a";
                    l.ForeColor = Theme.Muted;
                    b.Enabled = false;
                    continue;
                }
                b.Enabled = true;
                l.Text = k + ": " + lvl;
                bool isDebug = NLogLevel.IsVerbose(lvl);
                l.ForeColor = (k == "Map" && !isDebug) ? Theme.Bad : (isDebug ? Theme.Good : Theme.Text);
                b.Text = isDebug ? "Set Info" : "Set Debug";
            }

            if (scriptCheckRunning && !force) return;
            scriptCheckRunning = true;
            string src = settings.ScriptsSourceDir(), dst = settings.ScriptsBuildDir();
            Settings snapshot = settings;
            Task.Run(() =>
            {
                ScriptSyncResult scripts = scriptSync.Compare(src, dst);
                Dictionary<string, bool> stale = new Dictionary<string, bool>();
                foreach (string k in Keys3) stale[k] = BuildCheck.IsStale(snapshot, k);
                return Tuple.Create(scripts, stale, BuildCheck.PublicAddressOnlyInBuild(snapshot));
            }).ContinueWith(t =>
            {
                scriptCheckRunning = false;
                if (IsDisposed || t.IsFaulted) return;
                lastScripts = t.Result.Item1;
                foreach (string k in Keys3) cards[k].BuildStale = t.Result.Item2[k];
                cards["Lobby"].PublicAddressAtRisk = t.Result.Item3;
                UpdateScriptsLabel();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void UpdateScriptsLabel()
        {
            if (lastScripts == null) return;
            string d = lastScripts.Describe();
            scriptsLabel.Text = d;
            scriptsLabel.ForeColor = lastScripts.InSync ? Theme.Good : Theme.Bad;
            scriptsStatus.Text = "Scripts: " + d;
            scriptsStatus.ForeColor = scriptsLabel.ForeColor;
            cards["Map"].ScriptsOutOfSync = !lastScripts.InSync && lastScripts.Error == null;
        }

        private void CheckNewBuild()
        {
            DateTime t;
            try { t = File.GetLastWriteTime(settings.ExePath("Map")); } catch (Exception) { return; }
            if (mapExeTime == DateTime.MinValue) { mapExeTime = t; return; }
            if (t <= mapExeTime) return;
            // Wait until the build has finished writing.
            if ((DateTime.Now - t).TotalSeconds < 3) return;
            mapExeTime = t;

            string lvl = NLogLevel.Read(settings.NLogConfigPath("Map")) ?? "?";
            ScriptSyncResult r = scriptSync.Compare(settings.ScriptsSourceDir(), settings.ScriptsBuildDir());
            StringBuilder msg = new StringBuilder("New Map Server build detected (" + t.ToString("HH:mm:ss") + "). File log level: " + lvl + ". Scripts: " + r.Describe() + ".");

            if (settings.AutoFixAfterBuild)
            {
                if (!NLogLevel.IsVerbose(lvl))
                {
                    string err;
                    msg.Append(NLogLevel.Write(settings.NLogConfigPath("Map"), "Debug", out err) ? " Log level set to Debug." : " Could not set Debug: " + err);
                }
                if (!r.InSync && r.Error == null)
                {
                    string err;
                    List<string> copied = scriptSync.Sync(settings.ScriptsSourceDir(), settings.ScriptsBuildDir(), true, out err);
                    msg.Append(" Synced " + copied.Count + " script(s)." + (err != null ? " Errors: " + err : ""));
                    if (r.NewerInBuild.Count > 0)
                        msg.Append(" Not copied, because the build folder has a newer version: " + ListOf(r.NewerInBuild, 10) + ".");
                }
            }
            else if (!NLogLevel.IsVerbose(lvl) || !r.InSync)
            {
                msg.Append(" Use the Maintenance box to fix (or turn on AutoFixAfterBuild in Settings).");
            }
            if (servers["Map"].IsAlive) msg.Append(" Restart the Map Server to load the new build.");
            store.AddPanel("Map", LogLevel.Warn, msg.ToString(), EntryKind.Panel);
            Balloon("New Map Server build", msg.ToString(), ToolTipIcon.Info);
            RefreshMaintenance(true);
        }

        // Watches every new log entry for things the panel reacts to.
        private void OnLogEntry(LogEntry e)
        {
            ServerController c;
            if (servers.TryGetValue(e.Source, out c) && c.StartTime != DateTime.MinValue && e.Time >= c.StartTime.AddSeconds(-1))
            {
                if (e.Level >= LogLevel.Error) c.ErrorsSinceStart++;
                // The Map Server's crash handler logs this, then keeps its console open until Enter is pressed.
                if (e.Level == LogLevel.Fatal && e.Message.StartsWith("Unhandled exception") && c.IsAlive && !c.CrashedWaiting)
                {
                    c.CrashedWaiting = true;
                    if (initialLoadDone)
                    {
                        store.AddPanel(e.Source, LogLevel.Error, e.Source + " Server crashed (see the FATAL entry above). Its console is waiting for Enter; use Restart or Stop.", EntryKind.Panel);
                        Balloon(e.Source + " Server crashed", "Unhandled exception. Its console is waiting for Enter. Use Restart in the manager.", ToolTipIcon.Error);
                    }
                }
                if (e.Message.StartsWith("Press any key to continue") && c.IsAlive)
                {
                    c.StartupFailedSeen = true;
                    if (initialLoadDone)
                    {
                        store.AddPanel(e.Source, LogLevel.Error, e.Source + " Server stopped at a startup error and is waiting for a key press. See the error above, fix it, then Stop and Start.", EntryKind.Panel);
                        Balloon(e.Source + " Server failed to start", "It is waiting for a key press. Check its log.", ToolTipIcon.Error);
                    }
                }
            }

            if (e.Source == "Map")
            {
                Match m = LoginRx.Match(e.Message);
                if (m.Success) AddActivity("Login", m.Groups[1].Value, e.Time);
            }
            else if (e.Source == "Lobby")
            {
                Match m = LobbyRx.Match(e.Message);
                if (m.Success)
                {
                    if (m.Groups[2].Success && m.Groups[2].Value.Length > 0)
                    {
                        string what = m.Groups[2].Value.Replace("Character ", "");
                        AddActivity(char.ToUpper(what[0]) + what.Substring(1), m.Groups[3].Value + " (user " + m.Groups[1].Value + ")", e.Time);
                    }
                    else
                        AddActivity("Select char", "character id " + m.Groups[5].Value + " (user " + m.Groups[4].Value + ")", e.Time);
                }
            }
        }

        private void AddActivity(string what, string detail)
        {
            AddActivity(what, detail, DateTime.Now);
        }

        private void AddActivity(string what, string detail, DateTime time)
        {
            ListViewItem it = new ListViewItem(new string[] { time.ToString("HH:mm:ss"), what, detail });
            if (what == "Login") it.ForeColor = Theme.Good;
            else if (what == "Deleted" || what == "Client crash") it.ForeColor = Theme.Bad;
            activity.Items.Insert(0, it);
            while (activity.Items.Count > 300) activity.Items.RemoveAt(activity.Items.Count - 1);
        }

        // ------------------------------------------------------------------ start / stop

        private void OnUnexpectedExit(ServerController c)
        {
            string how = c.State == ServerState.StartupFailed ? "failed to start" : "exited unexpectedly";
            store.AddPanel(c.Key, LogLevel.Error, c.Key + " Server " + how + " (exit code " + c.LastExitCode + ").", EntryKind.Panel);
            Balloon(c.Key + " Server " + how, "Exit code " + c.LastExitCode + " at " + c.LastExitTime.ToString("HH:mm:ss"), ToolTipIcon.Error);

            if (settings.AutoRestartCrashed && c.State == ServerState.Crashed)
            {
                if (c.AllowAutoRestart())
                {
                    store.AddPanel(c.Key, LogLevel.Warn, "Restarting " + c.Key + " Server automatically in 3 seconds.", EntryKind.Panel);
                    Timer t = new Timer();
                    t.Interval = 3000;
                    t.Tick += delegate
                    {
                        // During a start or stop sequence, look again a second later.
                        if (busy && !IsDisposed) { t.Interval = 1000; return; }
                        t.Stop();
                        t.Dispose();
                        // The user may have stopped everything or turned auto-restart off in the meantime.
                        if (IsDisposed || !settings.AutoRestartCrashed || c.State != ServerState.Crashed || c.IsAlive) return;
                        StartOne(c, false);
                    };
                    t.Start();
                }
                else
                    store.AddPanel(c.Key, LogLevel.Error, "Not restarting " + c.Key + " Server again: it crashed 3 times in 5 minutes.", EntryKind.Panel);
            }
        }

        private bool CheckDatabase()
        {
            bool up = Net.IsLocal(settings.MySqlHost) ? ListeningPorts.Now().Any(settings.MySqlPort) : Net.CanConnect(settings.MySqlHost, settings.MySqlPort, 1500);
            dbUp = up;
            if (up) return true;
            return MessageBox.Show(this,
                "MySQL is not reachable at " + settings.MySqlHost + ":" + settings.MySqlPort + ".\n\nStart WAMP (MySQL) first. The servers stop at startup without a database.\n\nStart anyway?",
                "Database not running", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        // Offers the two post-build fixes before the Map Server starts. Returns false to cancel.
        // Closing the manager from the tray while a question is open ends the question with "No": that cancels too.
        private bool PrepareMapStart()
        {
            if (!settings.CheckBeforeMapStart) return true;

            string cfg = settings.NLogConfigPath("Map");
            string lvl = NLogLevel.Read(cfg);
            if (lvl != null && !NLogLevel.IsVerbose(lvl))
            {
                DialogResult r = MessageBox.Show(this,
                    "The Map Server's file log level is " + lvl + " (a rebuild resets it).\n\nSet it to Debug before starting?",
                    "Map Server log level", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel || IsDisposed) return false;
                if (r == DialogResult.Yes) SetLogLevel("Map", "Debug");
                if (IsDisposed) return false;
            }

            ScriptSyncResult s = scriptSync.Compare(settings.ScriptsSourceDir(), settings.ScriptsBuildDir());
            lastScripts = s;
            UpdateScriptsLabel();
            if (s.Error == null && !s.InSync)
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("The Map Server's build folder has out-of-date scripts: " + s.Describe() + ".");
                sb.AppendLine();
                foreach (string f in s.Changed.Concat(s.Missing).Take(12)) sb.AppendLine("  " + f);
                if (s.Changed.Count + s.Missing.Count > 12) sb.AppendLine("  ...");
                sb.AppendLine();
                if (s.NewerInBuild.Count > 0)
                {
                    sb.AppendLine(NewerWarning(s));
                    sb.AppendLine();
                }
                if (BuildCheck.IsStale(settings, "Map"))
                {
                    sb.AppendLine("The Map Server build is older than its source code. Rebuild it first: newer scripts can call code that the old build does not have.");
                    sb.AppendLine();
                }
                sb.Append("Copy them from Data\\scripts before starting?");
                DialogResult r = MessageBox.Show(this, sb.ToString(), "Scripts out of sync", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel || IsDisposed) return false;
                if (r == DialogResult.Yes && !SyncScripts(false) &&
                    MessageBox.Show(this, "Not all scripts could be copied (see the log).\n\nStart the Map Server anyway?", "Scripts out of sync", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return false;
            }
            return !IsDisposed;
        }

        private static string ListOf(List<string> files, int max)
        {
            return String.Join(", ", files.Take(max).ToArray()) + (files.Count > max ? " and " + (files.Count - max) + " more" : "");
        }

        private static string NewerWarning(ScriptSyncResult r)
        {
            return "The build folder has a newer version of these, probably edited there. Copying replaces it with the older one from Data\\scripts: " + ListOf(r.NewerInBuild, 10);
        }

        public bool StartOne(ServerController c, bool interactive)
        {
            if (c.IsAlive) return true;
            if (c.InaccessiblePid != 0)
            {
                // Starting a second copy would fail on the port anyway.
                string why = c.Key + " Server is already running as administrator (PID " + c.InaccessiblePid + "). Close it first, or run the manager as administrator.";
                store.AddPanel(c.Key, LogLevel.Warn, "Not started: " + why, EntryKind.Panel);
                if (interactive) MessageBox.Show(this, why, "Start", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            try
            {
                c.Start();
                store.AddPanel(c.Key, LogLevel.Info, "Started " + c.Key + " Server (PID " + c.Proc.Id + ").", EntryKind.Panel);
                return true;
            }
            catch (Exception ex)
            {
                store.AddPanel(c.Key, LogLevel.Error, "Could not start " + c.Key + " Server: " + ex.Message, EntryKind.Panel);
                if (interactive) MessageBox.Show(this, "Could not start " + c.Key + " Server:\n\n" + ex.Message, "Start", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        // Only one start or stop sequence runs at a time. Its questions belong to it: the tray menu still works while a
        // message box is open. Returns false if another one is running.
        private bool Begin(string what)
        {
            if (busy)
            {
                store.AddPanel("Manager", LogLevel.Info, what + ": not done, because another start or stop is still running.", EntryKind.Panel);
                return false;
            }
            busy = true;
            UpdateCommands();
            return true;
        }

        private void End()
        {
            busy = false;
            if (!IsDisposed) UpdateCommands();
        }

        // Start button on a card.
        public async void StartSingle(ServerController c)
        {
            if (c.IsAlive || !Begin("Start " + c.Key)) return;
            try
            {
                if (!CheckDatabase()) return;
                if (c.Key == "Map" && !PrepareMapStart()) return;
                if (c.Key == "World" && !servers["Map"].PortListening)
                {
                    if (MessageBox.Show(this, "The World Server connects to the Map Server when it starts, and the Map Server is not listening yet.\n\nStart World anyway?",
                        "Start World Server", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                }
                if (IsDisposed) return; // closed from the tray while a question was open
                StartOne(c, true);
                await Task.Delay(300);
            }
            finally { End(); }
        }

        public async void StopSingle(ServerController c, bool confirm)
        {
            if (!c.IsAlive || !Begin("Stop " + c.Key)) return;
            try
            {
                if (confirm && !ConfirmStop(new[] { c }) || IsDisposed) return;
                await StopServers(new[] { c });
            }
            finally { End(); }
        }

        public async void RestartSingle(ServerController c)
        {
            if (!Begin("Restart " + c.Key)) return;
            try
            {
                if (c.IsAlive && !ConfirmStop(new[] { c })) return;
                if (!CheckDatabase()) return;
                if (c.Key == "Map" && !PrepareMapStart()) return;
                if (IsDisposed) return;
                await StopServers(new[] { c });
                if (c.IsAlive || IsDisposed) return; // left running
                await Task.Delay(500);
                StartOne(c, true);
            }
            finally { End(); }
        }

        private bool ConfirmStop(IEnumerable<ServerController> list)
        {
            if (smokeReport != null) return true;
            bool touchesGame = list.Any(s => s.Key != "Lobby" && s.IsAlive);
            if (clientPids.Count > 0 && touchesGame)
            {
                return MessageBox.Show(this, "The game client is running. Stopping " + String.Join(" and ", list.Where(s => s.IsAlive).Select(s => s.Key).ToArray()) +
                    " will disconnect it.\n\nContinue?", "Stop servers", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
            }
            return true;
        }

        private async Task StopServers(IEnumerable<ServerController> ordered)
        {
            foreach (ServerController c in ordered)
            {
                if (IsDisposed) return; // the manager was closed meanwhile: the other servers keep running
                if (!c.IsAlive) { CancelRestarts(new[] { c }); continue; }
                Process process = c.Proc;
                store.AddPanel(c.Key, LogLevel.Info, "Stopping " + c.Key + " Server...", EntryKind.Panel);
                cards[c.Key].UpdateView();
                ServerController cc = c;
                StopResult r = await Task.Run(() => cc.Stop(StopWaitMs));
                while (r == StopResult.StillRunning && !IsDisposed)
                {
                    cards[c.Key].UpdateView();
                    if (!Visible) RestoreFromTray();
                    DialogResult d = MessageBox.Show(this, c.Key + " Server was asked to close, but it is still running" +
                        (c.Key == "Map" ? ". It may still be saving its players." : ".") +
                        "\n\nYes: wait another " + StopWaitMs / 1000 + " seconds.\nNo: leave it running.\n\nIf somebody clicked into its window, it may be standing still (its title starts with \"Select\"): press Esc there first.\n\nTo end it by force, choose No and use Windows' Task Manager" +
                        (c.Key == "Map" ? "; what players did since they were last saved is then lost." : "."),
                        "Stop " + c.Key + " Server", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                    if (d != DialogResult.Yes || IsDisposed) break;
                    r = await Task.Run(() => cc.WaitForStop(StopWaitMs));
                }
                // The question can stay open for a long time: whatever happened to this process meanwhile counts.
                bool kill = r == StopResult.NotAsked && !IsDisposed && AskToKill(c);
                if (process.HasExited) { r = StopResult.Stopped; kill = false; } // closed while the question was open
                if (IsDisposed) return; // the manager was closed meanwhile: the other servers keep running
                if (kill && await Task.Run(() => cc.Kill(process)))
                {
                    r = StopResult.Stopped;
                    store.AddPanel(c.Key, LogLevel.Warn, c.Key + " Server was ended by force" + (c.Key == "Map" ? ", without saving its players." : "."), EntryKind.Panel);
                }
                else
                    store.AddPanel(c.Key, r == StopResult.Stopped ? LogLevel.Info : LogLevel.Warn, c.Key + (r == StopResult.Stopped ? " Server stopped." : " Server is still running."), EntryKind.Panel);
                if (r != StopResult.Stopped) c.LeaveRunning();
                cards[c.Key].UpdateView();
            }
        }

        // Windows itself ends a program about 5 seconds after its console window was closed, saved or not. The Map Server
        // stops waiting for its own saving well before that. A server that got Ctrl+Break may take as long as it needs.
        private const int StopWaitMs = 10000;

        // The request to close could not be delivered. Leaving the server alone is the default answer.
        private bool AskToKill(ServerController c)
        {
            if (!Visible) RestoreFromTray();
            string why = c.Key + " Server was started from another window, and the manager can't ask it to close.\n\nClose it there (the window's X, or Ctrl+C)" +
                (c.Key == "Map" ? " so that players are saved" : "") + ".\n\n";
            return MessageBox.Show(this, why + "End it by force instead?" + (c.Key == "Map" ? " What players did since they were last saved is then lost." : ""),
                "Stop " + c.Key + " Server", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        private async void StartAll()
        {
            if (!Begin("Start All")) return;
            try
            {
                if (!CheckDatabase()) return;
                if (!servers["Map"].IsAlive && !PrepareMapStart()) return;
                if (IsDisposed) return;
                await StartAllCore();
            }
            finally { End(); }
        }

        private async Task StartAllCore()
        {
            store.AddPanel("Manager", LogLevel.Info, "Start All: Lobby and Map, then World once the Map Server is listening.", EntryKind.Panel);
            StartOne(servers["Lobby"], true);
            if (!StartOne(servers["Map"], true)) return;

            ServerController map = servers["Map"];
            DateTime deadline = DateTime.Now.AddSeconds(Math.Max(5, settings.StartupTimeoutSeconds));
            bool listening = false;
            while (DateTime.Now < deadline && map.IsAlive && !map.StartupFailedSeen && !map.CrashedWaiting && !IsDisposed)
            {
                listening = ListeningPorts.Now().By(map.Port, map.Proc.Id);
                if (listening) break;
                await Task.Delay(500);
            }
            if (IsDisposed) return;
            if (!map.IsAlive)
            {
                store.AddPanel("Map", LogLevel.Error, "Map Server ended during startup; World Server not started.", EntryKind.Panel);
                return;
            }
            if (map.StartupFailedSeen || map.CrashedWaiting)
            {
                store.AddPanel("Map", LogLevel.Error, "Map Server has failed; World Server not started. Fix the error in its log, then use Restart on its card and Start All again.", EntryKind.Panel);
                return;
            }
            if (!listening)
            {
                if (!Visible) RestoreFromTray();
                if (MessageBox.Show(this, "The Map Server is not listening on port " + map.Port + " after " + settings.StartupTimeoutSeconds + " seconds.\n\nStart the World Server anyway?",
                    "Start All", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes || IsDisposed) return;
            }
            StartOne(servers["World"], true);
        }

        private async void StopAll(bool confirm)
        {
            List<ServerController> order = new List<ServerController> { servers["World"], servers["Map"], servers["Lobby"] };
            if (!order.Any(s => s.IsAlive || s.State == ServerState.Crashed)) return;
            if (!Begin("Stop All")) return;
            try
            {
                if (confirm && !ConfirmStop(order) || IsDisposed) return;
                CancelRestarts(order);
                await StopServers(order);
            }
            finally { End(); }
        }

        // A server that crashed a moment ago may be waiting for its automatic restart.
        private static void CancelRestarts(IEnumerable<ServerController> list)
        {
            foreach (ServerController c in list)
            {
                if (c.IsAlive) continue;
                c.StopRequested = true; // also if the end of the process hasn't been noticed yet
                c.State = ServerState.Stopped;
            }
        }

        private async void RestartAll()
        {
            if (!Begin("Restart All")) return;
            try
            {
                List<ServerController> order = new List<ServerController> { servers["World"], servers["Map"], servers["Lobby"] };
                if (!ConfirmStop(order)) return;
                if (!CheckDatabase()) return;
                if (!PrepareMapStart()) return;
                if (IsDisposed) return;
                CancelRestarts(order);
                await StopServers(order);
                if (IsDisposed) return;
                if (order.Any(s => s.IsAlive))
                {
                    store.AddPanel("Manager", LogLevel.Warn, "Restart All: nothing was started again, because a server is still running. Use Start All when it has closed.", EntryKind.Panel);
                    return;
                }
                await Task.Delay(1000);
                await StartAllCore();
            }
            finally { End(); }
        }

        // ------------------------------------------------------------------ maintenance actions

        private void ToggleLogLevel(string key)
        {
            string lvl = NLogLevel.Read(settings.NLogConfigPath(key));
            if (lvl == null) return;
            bool isDebug = NLogLevel.IsVerbose(lvl);
            SetLogLevel(key, isDebug ? "Info" : "Debug");
        }

        private void SetLogLevel(string key, string level)
        {
            string err;
            string path = settings.NLogConfigPath(key);
            if (NLogLevel.Write(path, level, out err))
            {
                string reload = NLogLevel.AutoReload(path) ? " (applied live)" : " (restart the server to apply)";
                store.AddPanel(key, LogLevel.Info, key + " Server file log level set to " + level + reload + ".", EntryKind.Panel);
            }
            else
            {
                store.AddPanel(key, LogLevel.Error, "Could not change " + key + " Server log level: " + err, EntryKind.Panel);
                MessageBox.Show(this, "Could not change the log level:\n\n" + err, "Log level", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            RefreshMaintenance(false);
        }

        // Returns false if not every script could be copied.
        private bool SyncScripts(bool confirm)
        {
            ScriptSyncResult r = scriptSync.Compare(settings.ScriptsSourceDir(), settings.ScriptsBuildDir());
            if (r.Error != null) { MessageBox.Show(this, r.Error, "Sync scripts", MessageBoxButtons.OK, MessageBoxIcon.Error); return false; }
            if (r.InSync)
            {
                if (confirm) MessageBox.Show(this, "Scripts are already in sync.", "Sync scripts", MessageBoxButtons.OK, MessageBoxIcon.Information);
                lastScripts = r;
                UpdateScriptsLabel();
                return true;
            }
            if (confirm)
            {
                if (MessageBox.Show(this, "Copy " + (r.Changed.Count + r.Missing.Count) + " script file(s) from Data\\scripts to the Map Server's build folder?\n\nFiles that exist only in the build folder are left alone." +
                    (r.NewerInBuild.Count > 0 ? "\n\n" + NewerWarning(r) : ""),
                    "Sync scripts", MessageBoxButtons.OKCancel, r.NewerInBuild.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Question) != DialogResult.OK) return true;
            }
            string err;
            List<string> copied = scriptSync.Sync(settings.ScriptsSourceDir(), settings.ScriptsBuildDir(), false, out err);
            string msg = "Synced " + copied.Count + " script(s) to the build folder" + (copied.Count > 0 && copied.Count <= 10 ? ": " + String.Join(", ", copied.ToArray()) : "") + ".";
            store.AddPanel("Map", err == null ? LogLevel.Info : LogLevel.Error, msg + (err != null ? " Errors: " + err : ""), EntryKind.Panel);
            if (confirm && err != null) MessageBox.Show(this, "Not all scripts could be copied:\n\n" + err, "Sync scripts", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            RefreshMaintenance(true);
            return err == null;
        }

        private void ShowScriptDetails()
        {
            ScriptSyncResult r = scriptSync.Compare(settings.ScriptsSourceDir(), settings.ScriptsBuildDir());
            lastScripts = r;
            UpdateScriptsLabel();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Source: " + settings.ScriptsSourceDir());
            sb.AppendLine("Build:  " + settings.ScriptsBuildDir());
            sb.AppendLine("Checked " + r.CheckedAt.ToString("HH:mm:ss") + ": " + r.Describe());
            sb.AppendLine();
            Section(sb, "Changed (source differs from build)", r.Changed);
            Section(sb, "Of these, newer in the build folder (edited there?)", r.NewerInBuild);
            Section(sb, "Missing in build", r.Missing);
            Section(sb, "Only in build (not touched by Sync)", r.ExtraInBuild);
            ShowText("Script sync details", sb.ToString());
        }

        private static void Section(StringBuilder sb, string title, List<string> items)
        {
            sb.AppendLine(title + ": " + items.Count);
            foreach (string s in items) sb.AppendLine("  " + s);
            sb.AppendLine();
        }

        private void ShowText(string title, string text)
        {
            using (Form f = new Form())
            using (Font mono = new Font("Consolas", 9f))
            {
                f.Text = title;
                f.Size = new Size(760, 520);
                f.StartPosition = FormStartPosition.CenterParent;
                f.Icon = Icon;
                Theme.ApplyToForm(f);
                f.Padding = new Padding(10);
                TextBox t = new TextBox();
                Theme.StyleTextBox(t, Theme.LogBack);
                t.Multiline = true;
                t.ReadOnly = true;
                t.ScrollBars = ScrollBars.Both;
                t.WordWrap = false;
                t.Dock = DockStyle.Fill;
                t.Font = mono;
                t.Text = text.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
                f.Controls.Add(t);
                f.ShowDialog(this);
            }
        }

        // ------------------------------------------------------------------ markers, misc

        private void AddMarker()
        {
            string text = markerBox.Text.Trim();
            if (text.Length == 0) text = "Marker";
            store.AddPanel("Note", LogLevel.Info, "=== " + text + " ===", EntryKind.Marker);
            markerBox.Text = "";
            try
            {
                string dir = settings.NotesDir();
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, Settings.DayName(DateTime.Now) + ".txt"), DateTime.Now.ToString("HH:mm:ss") + "  " + text + Environment.NewLine);
            }
            catch (Exception ex)
            {
                store.AddPanel("Manager", LogLevel.Error, "The note is only in this view; it could not be saved to the notes folder: " + ex.Message, EntryKind.Panel);
            }
        }

        private void CopyAllSinceMarker()
        {
            int start = -1;
            for (int i = store.Entries.Count - 1; i >= 0; i--)
                if (store.Entries[i].Kind == EntryKind.Marker) { start = i; break; }
            if (start < 0)
            {
                MessageBox.Show(this, "No marker yet. Type a note in the Marker box and press Enter first.", "Copy since marker", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            LogView all = views[0];
            StringBuilder sb = new StringBuilder();
            int n = 0;
            for (int i = start; i < store.Entries.Count; i++)
            {
                LogEntry e = store.Entries[i];
                if (!all.Matches(e)) continue;
                sb.AppendLine(e.FullText);
                n++;
            }
            if (n == 0)
            {
                MessageBox.Show(this, "Nothing to copy: the All tab was cleared after the last marker.", "Copy since marker", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try { Clipboard.SetText(sb.ToString()); } catch (Exception ex) { MessageBox.Show(this, ex.Message); return; }
            store.AddPanel("Manager", LogLevel.Info, "Copied " + n + " entries since the last marker (filters of the All tab).", EntryKind.Panel);
        }

        private void OpenNotes()
        {
            string dir = settings.NotesFolder;
            try { dir = settings.NotesDir(); Directory.CreateDirectory(dir); }
            catch (Exception ex) { MessageBox.Show(this, "Could not open the notes folder " + dir + ":\n\n" + ex.Message, "Notes", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            string file = Path.Combine(dir, Settings.DayName(DateTime.Now) + ".txt");
            OpenPath(File.Exists(file) ? file : dir);
        }

        public void OpenPath(string path)
        {
            try { Process.Start(path); }
            catch (Exception ex) { MessageBox.Show(this, "Could not open " + path + ":\n\n" + ex.Message, "Open", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        public void OpenLog(string key)
        {
            string path = settings.LogPath(key, DateTime.Now);
            if (File.Exists(path)) OpenPath(path);
            else OpenPath(Path.GetDirectoryName(Path.GetDirectoryName(path)));
        }

        public void ShowErrorsFor(string key)
        {
            tabs.SelectedTab = errorsTab;
        }

        private void Balloon(string title, string text, ToolTipIcon icon)
        {
            if (tray == null || smokeReport != null) return;
            try { tray.ShowBalloonTip(5000, title, text.Length > 250 ? text.Substring(0, 250) : text, icon); } catch (Exception) { }
        }

        // Saves the settings file. A failure is always logged; with showError it is also shown in a message box.
        private bool SaveSettings(bool showError)
        {
            string error = settings.Save(settingsPath);
            if (error == null) return true;
            store.AddPanel("Manager", LogLevel.Error, "Settings could not be saved to " + settingsPath + ": " + error, EntryKind.Panel);
            if (showError)
                MessageBox.Show(this, "Settings could not be saved.\n\n" + settingsPath + "\n" + error +
                    "\n\nIf the manager is in a protected folder such as Program Files, move it to a folder you can write to.",
                    "Zodiark Manager", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        private void ChangeServerFolder()
        {
            if (servers.Values.Any(s => s.IsAlive))
            {
                MessageBox.Show(this, "Stop the servers before changing the server folder.", "Change server folder", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string before = settings.ServerRoot;
            if (!Program.ChooseServerRoot(settings, false) || settings.ServerRoot == before) return;
            if (!SaveSettings(true))
            {
                // Closing now would reopen on the old folder; keep the panel open instead.
                settings.ServerRoot = before;
                return;
            }
            MessageBox.Show(this, "Server folder set to:\n\n" + settings.ServerRoot + "\n\nThe manager will close now. Open it again to load that folder's logs.",
                "Change server folder", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Close();
        }

        private void CreateShortcuts()
        {
            string exe = Application.ExecutablePath;
            try
            {
                List<string> made = Shortcuts.Create(exe);
                store.AddPanel("Manager", LogLevel.Info, "Created shortcuts: " + String.Join(", ", made.ToArray()), EntryKind.Panel);
                MessageBox.Show(this, "Created:\n\n" + String.Join("\n", made.ToArray()), "Shortcuts", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not create the shortcuts:\n\n" + ex.Message, "Shortcuts", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ShowSettings()
        {
            Settings copy = Clone(settings);
            using (Form f = new Form())
            {
                f.Text = "Settings";
                f.Size = new Size(620, 640);
                f.StartPosition = FormStartPosition.CenterParent;
                f.Icon = Icon;
                f.Font = Font;
                Theme.ApplyToForm(f);
                PropertyGrid grid = new PropertyGrid();
                grid.Dock = DockStyle.Fill;
                grid.SelectedObject = copy;
                grid.ToolbarVisible = false;
                Theme.StylePropertyGrid(grid);
                FlowLayoutPanel buttons = new FlowLayoutPanel();
                buttons.Dock = DockStyle.Bottom;
                buttons.FlowDirection = FlowDirection.RightToLeft;
                buttons.Height = 48;
                buttons.Padding = new Padding(8);
                buttons.BackColor = Theme.Footer;
                Button cancel = new RoundButton(); cancel.Text = "Cancel"; cancel.DialogResult = DialogResult.Cancel;
                Button ok = new RoundButton(); ok.Text = "Save"; ok.DialogResult = DialogResult.OK;
                foreach (Button b in new[] { cancel, ok }) { Theme.StyleButton(b); b.Size = new Size(88, 30); }
                ((RoundButton)ok).Accent = true;
                buttons.Controls.Add(cancel);
                buttons.Controls.Add(ok);
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                f.Controls.Add(grid);
                f.Controls.Add(buttons);
                while (true)
                {
                    if (f.ShowDialog(this) != DialogResult.OK) return;
                    copy.TrimPaths();
                    string bad = copy.InvalidPathField();
                    if (bad == null) break;
                    MessageBox.Show(this, bad + " contains a character that a path can't have. Correct it or press Cancel.", "Settings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            string mapExe = settings.ExePath("Map");
            CopyInto(copy, settings);
            // Another folder: its build isn't a new one.
            if (settings.ExePath("Map") != mapExe)
                try { mapExeTime = File.GetLastWriteTime(settings.ExePath("Map")); } catch (Exception) { }
            bool saved = SaveSettings(true);
            store.MaxEntries = Math.Max(10000, settings.MaxLogEntries);
            store.AddPanel("Manager", LogLevel.Info, (saved ? "Settings saved." : "Settings applied for this session only (not saved).") +
                " Path and port changes apply now; servers already running keep their consoles.", EntryKind.Panel);
            RefreshMaintenance(true);
        }

        private static Settings Clone(Settings s)
        {
            Settings c = new Settings();
            CopyInto(s, c);
            return c;
        }

        private static void CopyInto(Settings from, Settings to)
        {
            foreach (PropertyInfo p in typeof(Settings).GetProperties())
                if (p.CanRead && p.CanWrite) p.SetValue(to, p.GetValue(from, null), null);
        }

        private void WriteSmokeReport()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("smoke test finished " + DateTime.Now);
            sb.AppendLine("entries in memory: " + store.Entries.Count);
            foreach (LogTailer t in tailers) sb.AppendLine("tail " + t.Source + ": " + t.CurrentPath + (File.Exists(t.CurrentPath) ? "" : " (missing)"));
            foreach (ServerController c in servers.Values)
                sb.AppendLine("server " + c.Key + ": " + ServerController.StateText(c.State) + (c.IsAlive ? " pid " + c.Proc.Id : "") + ", port " + c.Port + (c.PortListening ? " listening" : " not listening") + ", errors since start " + c.ErrorsSinceStart);
            for (int i = 0; i < views.Count; i++) sb.AppendLine("view " + tabs.TabPages[i].Text + ": rows matching " + store.Entries.Count(e => views[i].Matches(e)));
            foreach (string k in Keys3) sb.AppendLine("log level " + k + ": " + logLevelLabels[k].Text);
            sb.AppendLine("scripts: " + scriptsLabel.Text);
            sb.AppendLine("activity rows: " + activity.Items.Count);
            sb.AppendLine(dbStatus.Text);
            sb.AppendLine(clientStatus.Text);
            try
            {
                using (Bitmap bmp = new Bitmap(Width, Height))
                {
                    DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                    bmp.Save(Path.ChangeExtension(smokeReport, ".png"), System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            catch (Exception ex) { sb.AppendLine("screenshot failed: " + ex.Message); }
            File.AppendAllText(smokeReport, sb.ToString());
        }
    }

    // One server's status card.
    public class ServerCard : Card
    {
        private readonly MainForm form;
        private readonly ServerController c;
        private readonly Label stateLabel, infoLabel, noticeLabel;
        private readonly LinkLabel errorsLink;
        private readonly Button startBtn, stopBtn, restartBtn;
        public bool ScriptsOutOfSync;
        public bool BuildStale;
        public bool PublicAddressAtRisk;

        public ServerCard(MainForm form, ServerController c)
        {
            this.form = form;
            this.c = c;
            Text = c.Key + " Server";
            Subtitle = "port " + c.Port;
            Dock = DockStyle.Fill;
            Font = new Font("Segoe UI", 9f);

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Top;
            t.AutoSize = true;
            t.ColumnCount = 1;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f)); // as wide as the card, so the buttons wrap in a narrow one
            t.RowCount = 6;
            for (int i = 0; i < 6; i++) t.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            stateLabel = new Label();
            stateLabel.AutoSize = true;
            stateLabel.Font = new Font("Segoe UI Semibold", 12.5f, FontStyle.Regular);
            stateLabel.Margin = new Padding(0, 2, 0, 4);
            t.Controls.Add(stateLabel, 0, 0);

            infoLabel = new Label();
            infoLabel.AutoSize = true;
            infoLabel.Font = new Font("Consolas", 9f);
            infoLabel.ForeColor = Theme.Caption;
            t.Controls.Add(infoLabel, 0, 1);

            errorsLink = new LinkLabel();
            errorsLink.AutoSize = true;
            errorsLink.Margin = new Padding(0, 4, 0, 0);
            errorsLink.LinkBehavior = LinkBehavior.HoverUnderline;
            errorsLink.ActiveLinkColor = Theme.LinkActive;
            errorsLink.LinkClicked += delegate { form.ShowErrorsFor(c.Key); };
            t.Controls.Add(errorsLink, 0, 2);

            noticeLabel = new Label();
            noticeLabel.AutoSize = true;
            noticeLabel.MaximumSize = new Size(320, 0);
            noticeLabel.ForeColor = Theme.Amber;
            noticeLabel.Margin = new Padding(0, 4, 0, 4);
            t.Controls.Add(noticeLabel, 0, 3);
            t.SizeChanged += delegate { noticeLabel.MaximumSize = new Size(Math.Max(100, Math.Min(320, t.ClientSize.Width - noticeLabel.Margin.Horizontal)), 0); };

            FlowLayoutPanel b1 = new FlowLayoutPanel();
            b1.AutoSize = true;
            b1.Dock = DockStyle.Fill;
            startBtn = Btn(b1, "Start", delegate { form.StartSingle(c); });
            stopBtn = Btn(b1, "Stop", delegate { form.StopSingle(c, true); });
            restartBtn = Btn(b1, "Restart", delegate { form.RestartSingle(c); });
            t.Controls.Add(b1, 0, 4);

            FlowLayoutPanel b2 = new FlowLayoutPanel();
            b2.AutoSize = true;
            b2.Dock = DockStyle.Top;
            Btn(b2, "Today's log", delegate { form.OpenLog(c.Key); });
            Btn(b2, "Folder", delegate { form.OpenPath(c.BinDir); });
            t.Controls.Add(b2, 0, 5);

            // A small card gets a scroll bar, so long notices never push the buttons out of reach.
            Panel scroll = new Panel();
            scroll.Dock = DockStyle.Fill;
            scroll.AutoScroll = true;
            Theme.UseDarkScrollBars(scroll);
            scroll.Controls.Add(t);
            Controls.Add(scroll);
            UpdateView();
        }

        private static Button Btn(FlowLayoutPanel p, string text, EventHandler click)
        {
            Button b = new RoundButton();
            b.Text = text;
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.Padding = new Padding(8, 1, 8, 1);
            b.MinimumSize = new Size(0, 28);
            b.Margin = new Padding(0, 3, 6, 3);
            Theme.StyleButton(b);
            b.Click += click;
            p.Controls.Add(b);
            return b;
        }

        public static Color StateColor(ServerState s)
        {
            switch (s)
            {
                case ServerState.Running: return Theme.Good;
                case ServerState.Starting: case ServerState.Stopping: return Theme.Link;
                case ServerState.NotListening: return Theme.Amber;
                case ServerState.Crashed: case ServerState.StartupFailed: return Theme.Bad;
                default: return Theme.Muted;
            }
        }

        public void UpdateView()
        {
            ServerState s = c.State;
            stateLabel.Text = "● " + ServerController.StateText(s);
            stateLabel.ForeColor = StateColor(s);

            bool alive = c.IsAlive;
            if (alive)
            {
                TimeSpan up = c.Uptime;
                infoLabel.Text =
                    "PID " + c.Proc.Id + "   up " + ((int)up.TotalHours).ToString("00") + ":" + up.Minutes.ToString("00") + ":" + up.Seconds.ToString("00") + "\n" +
                    "CPU " + c.CpuPercent.ToString("0.0").PadLeft(5) + " %   RAM " + (c.MemoryBytes / (1024 * 1024)) + " MB\n" +
                    "Port " + c.Port + ": " + (c.PortListening ? "listening" : "not listening");
            }
            else
            {
                infoLabel.Text = c.LastExitTime != DateTime.MinValue
                    ? "Last exit " + c.LastExitTime.ToString("HH:mm:ss") + ", code " + c.LastExitCode + "\n\nPort " + c.Port + ": " + (c.PortListening ? "in use by another process!" : "free")
                    : "\n\nPort " + c.Port + ": " + (c.PortListening ? "in use by another process!" : "free");
            }

            errorsLink.Text = "Errors since start: " + c.ErrorsSinceStart;
            errorsLink.LinkColor = c.ErrorsSinceStart > 0 ? Theme.Bad : Theme.Link;
            errorsLink.Visible = alive || c.ErrorsSinceStart > 0;

            List<string> notes = new List<string>();
            if (c.RestartNeeded) notes.Add("New build since this server started: restart to load it.");
            if (BuildStale) notes.Add("Source code is newer than this build: rebuild in Visual Studio.");
            if (PublicAddressAtRisk) notes.Add("public_address is set only in the build folder and a rebuild erases it: set it in the Data folder's lobby_config.ini.");
            if (alive && c.AttachedExternally) notes.Add("Started outside the manager (attached).");
            if (s == ServerState.StartupFailed) notes.Add("Stopped at a startup error, waiting for a key press. Check the log, then Stop and Start.");
            if (s == ServerState.Crashed) notes.Add(alive ? "Crashed: its console is waiting for Enter. Use Restart." : "Exited without being stopped from the manager.");
            if (!alive && c.InaccessiblePid != 0) notes.Add("Running as administrator (PID " + c.InaccessiblePid + "), so the manager can't watch or stop it. Close it, or run the manager as administrator.");
            if (c.Key == "Map" && ScriptsOutOfSync) notes.Add("Build scripts differ from Data\\scripts (see Maintenance).");
            noticeLabel.Text = String.Join("\n", notes.ToArray());

            startBtn.Enabled = !alive && c.InaccessiblePid == 0;
            stopBtn.Enabled = alive && s != ServerState.Stopping;
            restartBtn.Enabled = s != ServerState.Stopping;
        }
    }
}
