using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ZodiarkManager
{
    // Starting, stopping and watching, with copies of this program as stand-ins for the servers. The copies are called
    // "ZmTest ... Server.exe", so nothing here can touch a real server. Everything runs on a Windows desktop of its
    // own, which nobody sees and which takes no focus.
    internal static partial class Tests
    {
        private const string Prefix = "ZmTest ";
        private static readonly string[] Three = { "Lobby", "World", "Map" };
        private static Settings set;
        private static TcpListener database;

        // ------------------------------------------------------------------ the stand-in server

        private delegate bool CtrlHandler(int type);
        [DllImport("kernel32")] private static extern bool SetConsoleCtrlHandler(CtrlHandler h, bool add);
        private static CtrlHandler standInHandler;
        private static string standInLog;

        // mode.txt beside the exe: mode, port, address, milliseconds that saving takes
        private static int StandIn(string exe)
        {
            string folder = Path.GetDirectoryName(exe);
            string key = Path.GetFileNameWithoutExtension(exe).Replace(" Server", "").ToLowerInvariant();
            standInLog = Path.Combine(folder, "logs", Settings.DayName(DateTime.Now), key + ".log");
            Directory.CreateDirectory(Path.GetDirectoryName(standInLog));
            string[] mode = File.ReadAllText(Path.Combine(folder, "mode.txt")).Split(' ');
            new Thread(delegate() { Thread.Sleep(120000); Environment.Exit(99); }) { IsBackground = true }.Start(); // never outlives the tests
            Say("INFO", "started " + Process.GetCurrentProcess().Id);
            if (mode[0] == "exit") { Thread.Sleep(1500); return 5; }
            if (mode[0] == "fail")
            {
                Say("ERROR", "Could not connect to MySQL");
                Say("INFO", "Press any key to continue...");
                Thread.Sleep(Timeout.Infinite);
            }
            TcpListener t = new TcpListener(IPAddress.Parse(mode[2]), int.Parse(mode[1]));
            t.Start();
            standInHandler = delegate(int type)
            {
                Say("INFO", "saving after signal " + type);
                Thread.Sleep(int.Parse(mode[3]));
                Say("INFO", "SAVED");
                return false;
            };
            if (mode[0] == "deaf") standInHandler = delegate { return true; };
            SetConsoleCtrlHandler(standInHandler, true);
            Say("INFO", "ready");
            if (mode[0] == "crash") Say("FATAL", "Unhandled exception (terminating=True): test");
            Thread.Sleep(Timeout.Infinite);
            return 0;
        }

        private static void Say(string level, string text)
        {
            File.AppendAllText(standInLog, "[" + DateTime.Now.ToString("dd MMM yyyy HH:mm:ss.fff", CultureInfo.InvariantCulture) + "] [" + level + "] " + text + "\r\n");
        }

        // ------------------------------------------------------------------ a desktop of its own

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFOEX
        {
            public int cb;
            public string lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError, lpAttributeList;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESSINFO { public IntPtr hProcess, hThread; public int pid, tid; }
        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CreateProcess(string app, StringBuilder cmd, IntPtr a, IntPtr b, bool inherit, uint flags, IntPtr env, string dir, ref STARTUPINFOEX si, out PROCESSINFO pi);
        [DllImport("user32", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);
        [DllImport("kernel32")] private static extern int WaitForSingleObject(IntPtr h, int ms);
        [DllImport("kernel32")] private static extern bool GetExitCodeProcess(IntPtr h, out int code);
        [DllImport("kernel32")] private static extern uint ResumeThread(IntPtr h);
        [DllImport("kernel32")] private static extern IntPtr GetStdHandle(int which);

        private static int RunOnOwnDesktop(string exe)
        {
            if (CreateDesktop("ZmTests", IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero) == IntPtr.Zero) throw new Win32Exception();
            STARTUPINFOEX si = new STARTUPINFOEX();
            si.cb = Marshal.SizeOf(typeof(STARTUPINFOEX)) - IntPtr.Size;
            si.lpDesktop = "ZmTests";
            si.dwFlags = 0x100; // the same output
            si.hStdInput = GetStdHandle(-10);
            si.hStdOutput = GetStdHandle(-11);
            si.hStdError = GetStdHandle(-12);
            PROCESSINFO pi;
            if (!CreateProcess(exe, new StringBuilder("\"" + exe + "\" --inner"), IntPtr.Zero, IntPtr.Zero, true, 0, IntPtr.Zero, null, ref si, out pi)) throw new Win32Exception();
            if (WaitForSingleObject(pi.hProcess, 10 * 60 * 1000) != 0)
            {
                Console.WriteLine("The tests hang, so they were ended. FAILED");
                Process.GetProcessById(pi.pid).Kill();
                return 1;
            }
            int code;
            GetExitCodeProcess(pi.hProcess, out code);
            return code;
        }

        // ------------------------------------------------------------------ helpers

        private static string Key(string k) { return Prefix + k; }

        private static void Mode(string root, string k, string mode, int saveMs = 100, string address = "127.0.0.9")
        {
            set.ServerRoot = root;
            string exe = set.ExePath(Key(k));
            Directory.CreateDirectory(Path.GetDirectoryName(exe));
            if (!File.Exists(exe)) File.Copy(Assembly.GetExecutingAssembly().Location, exe);
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(exe), "mode.txt"), mode + " " + set.Port(k) + " " + address + " " + saveMs);
            string log = set.LogPath(Key(k), DateTime.Now);
            logStart[log] = File.Exists(log) ? new FileInfo(log).Length : 0; // it stays, as an open window may be following it
        }

        private static readonly Dictionary<string, long> logStart = new Dictionary<string, long>();

        // The server's log since the last Mode
        private static string Log(string k)
        {
            string p = set.LogPath(Key(k), DateTime.Now);
            if (!File.Exists(p)) return "";
            using (FileStream f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                long start;
                if (logStart.TryGetValue(p, out start)) f.Position = start;
                return new StreamReader(f).ReadToEnd();
            }
        }

        private static bool Until(Func<bool> done, int ms)
        {
            Stopwatch w = Stopwatch.StartNew();
            while (!done()) { if (w.ElapsedMilliseconds > ms) return false; Application.DoEvents(); Thread.Sleep(20); }
            return true;
        }

        private static void KillStandIns()
        {
            foreach (Process p in Process.GetProcesses())
                if (p.ProcessName.StartsWith(Prefix) && (ProcessPath.Of(p.Id) ?? "").StartsWith(dir, StringComparison.OrdinalIgnoreCase))
                    try { p.Kill(); p.WaitForExit(3000); } catch (Exception) { }
        }

        private static ServerController Attach(string k)
        {
            ServerController c = new ServerController(Key(k), set);
            Until(() => Log(k).Contains("ready") && c.TryAttach(), 10000);
            return c;
        }

        private static Process Cmd(string arguments)
        {
            ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", arguments);
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            return Process.Start(psi);
        }

        // ------------------------------------------------------------------ stopping one server

        private static void StopTests()
        {
            string root = Path.Combine(dir, "servers");
            set = new Settings();
            set.LobbyPort = 45991; set.WorldPort = 45990; set.MapPort = 45989;

            foreach (ConsoleWindowMode w in new[] { ConsoleWindowMode.Hidden, ConsoleWindowMode.Minimized, ConsoleWindowMode.Normal })
            {
                Mode(root, "Map", "normal", 1500);
                set.ConsoleWindow = w;
                ServerController own = new ServerController(Key("Map"), set);
                own.Start();
                Until(() => Log("Map").Contains("ready"), 10000);
                StopResult r = own.Stop(10000);
                Check("started by the manager, " + w + ": closes and saves", r == StopResult.Stopped && Log("Map").Contains("SAVED") && own.State == ServerState.Stopped);
            }

            Mode(root, "Map", "normal", 4000);
            string exe = set.ExePath(Key("Map"));
            Process cmd = Cmd("/k \"\"" + exe + "\"\"");
            ServerController c = Attach("Map");
            Check("started from a command prompt: found", c.IsAlive);
            StopResult s = c.Stop(10000);
            Check("started from a command prompt: closes and saves, even if saving takes 4 seconds", s == StopResult.Stopped && Log("Map").Contains("SAVED"));
            Check("the command prompt itself stays open", !cmd.HasExited);
            cmd.Kill();

            Mode(root, "Map", "normal", 2500);
            cmd = Cmd("/c \"\"" + exe + "\"\"");
            c = Attach("Map");
            s = c.Stop(500);
            Check("needs longer than the wait: is left running", s == StopResult.StillRunning && c.IsAlive);
            s = c.WaitForStop(10000);
            Check("... and closes and saves in the next wait", s == StopResult.Stopped && Log("Map").Contains("SAVED"));

            Mode(root, "Map", "normal");
            Mode(root, "World", "normal");
            string bat = Write("both.bat", "@echo off\r\nstart /b \"\" \"" + exe + "\"\r\nstart /b \"\" \"" + set.ExePath(Key("World")) + "\"\r\npause\r\n");
            cmd = Cmd("/c \"" + bat + "\"");
            c = Attach("Map");
            ServerController world = Attach("World");
            ServerState before = c.State;
            s = c.Stop(10000);
            Check("two servers in one window: asked neither, both keep running", s == StopResult.NotAsked && c.IsAlive && world.IsAlive && !Log("World").Contains("saving"));
            Check("... and the state is as before", c.State == before);
            Check("ending by force works when it was chosen", c.Kill(c.Proc) && !c.IsAlive && c.State == ServerState.Stopped && world.IsAlive);
            KillStandIns();
            if (!cmd.HasExited) cmd.Kill();

            // The .bat file has ended, so the window belongs to one of the two servers.
            Mode(root, "Map", "normal");
            Mode(root, "World", "normal");
            bat = Write("two.bat", "@echo off\r\nstart /b \"\" \"" + set.ExePath(Key("World")) + "\"\r\nping -n 2 127.0.0.1 >nul\r\nstart /b \"\" \"" + exe + "\"\r\n");
            cmd = Cmd("/c \"" + bat + "\"");
            c = Attach("Map");
            world = Attach("World");
            Until(() => cmd.HasExited, 10000);
            StopResult one = c.Stop(10000), two = world.Stop(10000);
            Check("two servers in a window that is one of theirs: neither closes the other", one == StopResult.NotAsked && two == StopResult.NotAsked && c.IsAlive && world.IsAlive);
            KillStandIns();

            // Left running after a stop, then a crash
            Mode(root, "Map", "deaf");
            Cmd("/c \"\"" + exe + "\"\"");
            c = Attach("Map");
            int crashes = 0;
            c.UnexpectedExit += delegate { crashes++; };
            s = c.Stop(500);
            c.LeaveRunning();
            c.ExitExpectedUntil = DateTime.Now; // the two minutes are over
            KillStandIns();
            c.Poll(ListeningPorts.Now());
            Check("a crash long after an unfinished stop is noticed", s == StopResult.StillRunning && crashes == 1 && c.State == ServerState.Crashed);
            KilledWithoutRights(root);

            PseudoConsoleTest(root, exe);

            // Other copies on this PC
            Mode(root, "Map", "normal", 100, "127.0.0.8");
            string other = Path.Combine(dir, "other");
            Mode(other, "Map", "normal");
            Process p = Process.Start(new ProcessStartInfo(set.ExePath(Key("Map"))) { WindowStyle = ProcessWindowStyle.Hidden });
            Until(() => Log("Map").Contains("ready"), 10000);
            set.ServerRoot = root;
            c = new ServerController(Key("Map"), set);
            Check("a copy in another folder is not taken for ours", !c.TryAttach());
            ListeningPorts ports = ListeningPorts.Now();
            c.Poll(ports);
            Check("... but its port counts as in use", c.PortListening && ports.By(set.MapPort, p.Id) && !ports.By(set.MapPort, Process.GetCurrentProcess().Id));
            Mode(root, "Map", "fail"); // runs, but never listens
            set.ConsoleWindow = ConsoleWindowMode.Hidden;
            c.Start();
            Until(() => Log("Map").Contains("Press any key"), 10000);
            c.Poll(ListeningPorts.Now());
            Check("... and doesn't make a server of ours that isn't listening look ready", c.IsAlive && !c.PortListening);
            set.ServerRoot = root.Replace('\\', '/');
            Check("forward slashes in the server folder: still found", new ServerController(Key("Map"), set).TryAttach());
            set.ServerRoot = root;
            KillStandIns();

            STARTUPINFOEX si = new STARTUPINFOEX();
            si.cb = Marshal.SizeOf(typeof(STARTUPINFOEX)) - IntPtr.Size;
            si.dwFlags = 1; // hidden
            PROCESSINFO pi;
            string foreign = Path.Combine(other, exe.Substring(root.Length + 1));
            if (!CreateProcess(foreign, new StringBuilder("\"" + foreign + "\""), IntPtr.Zero, IntPtr.Zero, false, 0x10 | 0x4, IntPtr.Zero, null, ref si, out pi)) throw new Win32Exception();
            Check("a foreign copy that is just starting is not taken for ours", !new ServerController(Key("Map"), set).TryAttach());
            KillStandIns();
        }

        [DllImport("kernel32")] private static extern bool DuplicateHandle(IntPtr from, IntPtr h, IntPtr to, out IntPtr result, uint access, bool inherit, uint options);

        private static void KilledWithoutRights(string root)
        {
            Mode(root, "Map", "normal");
            set.ConsoleWindow = ConsoleWindowMode.Hidden;
            ServerController c = new ServerController(Key("Map"), set);
            c.Start();
            Until(() => Log("Map").Contains("ready"), 10000);
            // The same process through a handle that only allows waiting and asking
            Process limited = new Process();
            IntPtr h, self = Process.GetCurrentProcess().Handle;
            DuplicateHandle(self, c.Proc.Handle, self, out h, 0x101000, false, 0);
            typeof(Process).GetMethod("SetProcessId", Any).Invoke(limited, new object[] { c.Proc.Id });
            typeof(Process).GetMethod("SetProcessHandle", Any).Invoke(limited, new[] { Activator.CreateInstance(typeof(Microsoft.Win32.SafeHandles.SafeProcessHandle), h, true) });
            c.Proc = limited;
            Check("ending by force that Windows refuses is not reported as done", !c.Kill(limited) && c.IsAlive && c.State != ServerState.Stopped);
            KillStandIns();
        }

        // ------------------------------------------------------------------ a console without a window, as in Windows Terminal

        [StructLayout(LayoutKind.Sequential)] private struct COORD { public short X, Y; }
        [DllImport("kernel32")] private static extern bool CreatePipe(out IntPtr read, out IntPtr write, IntPtr a, int size);
        [DllImport("kernel32")] private static extern int CreatePseudoConsole(COORD size, IntPtr input, IntPtr output, uint flags, out IntPtr console);
        [DllImport("kernel32")] private static extern void ClosePseudoConsole(IntPtr console);
        [DllImport("kernel32")] private static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr size);
        [DllImport("kernel32")] private static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, IntPtr attribute, IntPtr value, IntPtr size, IntPtr a, IntPtr b);
        [DllImport("kernel32")] private static extern bool ReadFile(IntPtr h, byte[] buffer, int size, out int read, IntPtr o);

        private static void PseudoConsoleTest(string root, string exe)
        {
            Mode(root, "Map", "normal", 1500);
            IntPtr inRead, inWrite, outRead, outWrite, console, size = IntPtr.Zero;
            CreatePipe(out inRead, out inWrite, IntPtr.Zero, 0);
            CreatePipe(out outRead, out outWrite, IntPtr.Zero, 0);
            COORD c = new COORD(); c.X = 80; c.Y = 25;
            try { if (CreatePseudoConsole(c, inRead, outWrite, 0, out console) != 0) throw new Win32Exception(); }
            catch (EntryPointNotFoundException) { Console.WriteLine("  skipped this Windows has no pseudoconsole"); return; }
            new Thread(delegate() { byte[] b = new byte[4096]; int n; while (ReadFile(outRead, b, b.Length, out n, IntPtr.Zero) && n > 0) { } }) { IsBackground = true }.Start();
            InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref size);
            STARTUPINFOEX si = new STARTUPINFOEX();
            si.cb = Marshal.SizeOf(typeof(STARTUPINFOEX));
            si.dwFlags = 0x100; // no handles from this program
            si.lpAttributeList = Marshal.AllocHGlobal(size);
            InitializeProcThreadAttributeList(si.lpAttributeList, 1, 0, ref size);
            UpdateProcThreadAttribute(si.lpAttributeList, 0, (IntPtr)0x20016, console, (IntPtr)IntPtr.Size, IntPtr.Zero, IntPtr.Zero);
            PROCESSINFO pi;
            if (!CreateProcess(exe, new StringBuilder("\"" + exe + "\""), IntPtr.Zero, IntPtr.Zero, false, 0x80000, IntPtr.Zero, null, ref si, out pi)) throw new Win32Exception();
            ServerController s = Attach("Map");
            StopResult r = s.Stop(10000);
            Check("in a console without a window of its own, as in Windows Terminal: closes and saves (" + r + ")", r == StopResult.Stopped && Log("Map").Contains("SAVED"));
            KillStandIns();
            ClosePseudoConsole(console);
        }

        // ------------------------------------------------------------------ the whole window

        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static object Get(object o, string name) { return typeof(MainForm).GetField(name, Any).GetValue(o); }
        private static void Call(object o, string name, params object[] args) { typeof(MainForm).GetMethod(name, Any).Invoke(o, args); }
        private static bool Busy(MainForm f) { return (bool)Get(f, "busy"); }

        private static Dictionary<string, ServerController> sv;

        // The real window, with stand-ins in place of the three servers
        private static MainForm Open()
        {
            MainForm f = new MainForm(set, Path.Combine(dir, "form.xml"), null);
            sv = (Dictionary<string, ServerController>)Get(f, "servers");
            Dictionary<string, ServerCard> cards = (Dictionary<string, ServerCard>)Get(f, "cards");
            List<LogTailer> tailers = (List<LogTailer>)Get(f, "tailers");
            tailers.Clear();
            foreach (string k in Three)
            {
                string key = k;
                sv[k] = new ServerController(Key(k), set);
                sv[k].UnexpectedExit += (Action<ServerController>)Delegate.CreateDelegate(typeof(Action<ServerController>), f, typeof(MainForm).GetMethod("OnUnexpectedExit", Any));
                cards[Key(k)] = cards[k];
                tailers.Add(new LogTailer(k, day => set.LogPath(Key(key), day)));
            }
            f.Show();
            Until(() => ((System.Windows.Forms.Timer)Get(f, "pollTimer")).Enabled, 10000);
            return f;
        }

        private static string Messages(MainForm f)
        {
            return String.Join("\n", ((LogStore)Get(f, "store")).Entries.Where(e => e.Kind == EntryKind.Panel).Select(e => e.Message).ToArray());
        }

        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder text, int max);
        [DllImport("user32")] private static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32")] private static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        private const int Yes = 6, No = 7;
        private static string question;

        // Answers the next message box with this title, and runs an action while it is still open.
        private static void Answer(string title, int button, Action first = null)
        {
            question = null;
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
            t.Interval = 100;
            int ticks = 0;
            t.Tick += delegate
            {
                IntPtr box = FindWindow("#32770", title);
                if (box == IntPtr.Zero && ++ticks < 300) return;
                t.Dispose();
                if (box == IntPtr.Zero) return;
                StringBuilder sb = new StringBuilder(2000);
                IntPtr text = IntPtr.Zero;
                while ((text = FindWindowEx(box, text, "Static", null)) != IntPtr.Zero && sb.Length == 0) GetWindowText(text, sb, sb.Capacity);
                question = sb.ToString();
                if (first != null) first();
                PostMessage(box, 0x111, (IntPtr)button, IntPtr.Zero);
            };
            t.Start();
        }

        private static void FormTests()
        {
            string root = Path.Combine(dir, "servers");
            database = new TcpListener(IPAddress.Loopback, 0);
            database.Start();
            set.MySqlHost = "127.0.0.1";
            set.MySqlPort = ((IPEndPoint)database.LocalEndpoint).Port;
            set.ConsoleWindow = ConsoleWindowMode.Hidden;
            set.CheckBeforeMapStart = false;
            set.GameClientProcess = "ZmTest none";
            set.StartupTimeoutSeconds = 20;
            set.MinimizeToTray = false;
            foreach (string k in Three) Mode(root, k, "normal");
            MainForm f = Open();

            Call(f, "StartAll");
            Check("Start All starts all three", Until(() => !Busy(f) && Three.All(k => sv[k].IsAlive), 20000));
            Until(() => Three.All(k => Log(k).Contains("ready")), 10000);
            Call(f, "StopAll", true);
            Check("Stop All stops all three, and all have saved", Until(() => !Busy(f), 20000) && Three.All(k => !sv[k].IsAlive && Log(k).Contains("SAVED")));

            // A Map Server that fails
            Mode(root, "World", "normal");
            Mode(root, "Map", "fail");
            Stopwatch w = Stopwatch.StartNew();
            Call(f, "StartAll");
            Until(() => !Busy(f), 40000);
            Check("Start All ends soon when the Map Server fails, and doesn't start World", w.Elapsed.TotalSeconds < 10 && sv["Map"].IsAlive && !sv["World"].IsAlive && Messages(f).Contains("Map Server has failed"));
            KillStandIns();
            Until(() => !sv["Map"].IsAlive, 5000);
            f.Close();

            // Servers that failed or crashed before the manager was opened
            Until(() => false, 1500); // log lines up to a second older than a server still count as its own
            Mode(root, "Map", "crash");
            Mode(root, "World", "fail");
            Process.Start(new ProcessStartInfo(set.ExePath(Key("Map"))) { WindowStyle = ProcessWindowStyle.Hidden });
            Process.Start(new ProcessStartInfo(set.ExePath(Key("World"))) { WindowStyle = ProcessWindowStyle.Hidden });
            Until(() => Log("Map").Contains("FATAL") && Log("World").Contains("Press any key"), 10000);
            f = Open();
            Until(() => false, 1500);
            Check("a Map Server that had crashed before is shown as crashed, with its error (" + sv["Map"].State + ", " + sv["Map"].ErrorsSinceStart + ")", sv["Map"].State == ServerState.Crashed && sv["Map"].ErrorsSinceStart > 0);
            Check("a server that had failed to start is shown so (" + sv["World"].State + ")", sv["World"].State == ServerState.StartupFailed);
            KillStandIns();
            Until(() => !sv["Map"].IsAlive, 5000);
            f.Close();

            // Automatic restart
            set.AutoRestartCrashed = true;
            Mode(root, "World", "normal");
            Mode(root, "Map", "normal");
            f = Open();
            Call(f, "StartAll");
            Until(() => !Busy(f) && sv["World"].IsAlive && Log("Map").Contains("ready"), 20000);
            int old = sv["Map"].Proc.Id;
            sv["Map"].Proc.Kill();
            Check("a server that ends is restarted when that is on", Until(() => sv["Map"].IsAlive && sv["Map"].Proc.Id != old, 15000));
            Until(() => Log("Map").Contains("ready"), 5000);
            sv["Map"].Proc.Kill();
            Until(() => sv["Map"].State == ServerState.Crashed, 5000);
            Call(f, "StopAll", true);
            Check("Stop All cancels a restart that is due", Until(() => !Busy(f), 10000) && !Until(() => sv["Map"].IsAlive, 6000));

            Mode(root, "Map", "normal");
            Call(f, "StartSingle", sv["Map"]);
            Until(() => !Busy(f) && Log("Map").Contains("ready"), 10000);
            typeof(MainForm).GetField("busy", Any).SetValue(f, true);
            sv["Map"].Proc.Kill();
            bool tooEarly = Until(() => sv["Map"].IsAlive, 6000);
            typeof(MainForm).GetField("busy", Any).SetValue(f, false);
            Check("a restart that comes due during another start or stop waits for its end", !tooEarly && Until(() => sv["Map"].IsAlive, 5000));
            set.AutoRestartCrashed = false;
            KillStandIns();
            Until(() => !sv["Map"].IsAlive, 5000);

            // A server that can't be asked
            Mode(root, "Map", "normal");
            Mode(root, "World", "normal");
            Process cmd = Cmd("/c \"" + Path.Combine(dir, "both.bat") + "\"");
            Until(() => sv["Map"].IsAlive && sv["World"].IsAlive && Log("Map").Contains("ready"), 10000);
            string title = "Stop " + Key("Map") + " Server";
            Answer(title, No);
            Call(f, "StopSingle", sv["Map"], true);
            Until(() => !Busy(f), 15000);
            Check("can't be asked: the manager says so and leaves it running", (question ?? "").Contains("Close it there") && sv["Map"].IsAlive);
            Answer(title, No);
            Call(f, "RestartSingle", sv["Map"]);
            old = sv["Map"].Proc.Id;
            Until(() => !Busy(f), 15000);
            Check("... also with Restart, which then starts nothing", question != null && sv["Map"].IsAlive && sv["Map"].Proc.Id == old);
            bool second = false;
            Answer(title, Yes, delegate { Call(f, "StartAll"); second = Messages(f).Contains("another start or stop is still running"); });
            Call(f, "StopSingle", sv["Map"], true);
            Until(() => !Busy(f), 15000);
            Check("... and ends it only after a yes", !sv["Map"].IsAlive && Messages(f).Contains("ended by force"));
            Check("a second start or stop can't begin while a question is open", second);
            KillStandIns();
            if (!cmd.HasExited) cmd.Kill();
            Until(() => !sv["Map"].IsAlive && !sv["World"].IsAlive, 5000);

            // The user follows the advice and closes the window while the question is open.
            set.AutoRestartCrashed = true;
            foreach (int button in new[] { No, Yes })
            {
                foreach (bool startsAgain in new[] { false, true })
                {
                    Mode(root, "Map", "normal", 500);
                    Mode(root, "World", "normal");
                    cmd = Cmd("/c \"" + Path.Combine(dir, "both.bat") + "\"");
                    Until(() => sv["Map"].IsAlive && sv["World"].IsAlive && Log("Map").Contains("ready") && Log("World").Contains("ready"), 10000);
                    int length = Messages(f).Length;
                    bool again = startsAgain;
                    old = sv["Map"].Proc.Id;
                    Answer(title, button, delegate
                    {
                        PostMessage(FindWindow("ConsoleWindowClass", null), 0x10, IntPtr.Zero, IntPtr.Zero);
                        Until(() => sv["Map"].Proc == null, 8000);
                        if (!again) return;
                        Process.Start(new ProcessStartInfo(set.ExePath(Key("Map"))) { WindowStyle = ProcessWindowStyle.Hidden });
                        Until(() => sv["Map"].IsAlive, 8000);
                    });
                    Call(f, "StopSingle", sv["Map"], true);
                    Until(() => !Busy(f), 30000);
                    Until(() => false, 5000);
                    string said = Messages(f).Substring(length);
                    Check("closed by the user while the question was open" + (again ? " and started again" : "") + ", then " + (button == No ? "No" : "Yes") + ": " + (again ? "the new one is left alone" : "stays stopped"),
                        Log("Map").Contains("SAVED") && sv["Map"].IsAlive == again && (!again || sv["Map"].Proc.Id != old) && !said.Contains(Key("Map") + " Server was ended") && !said.Contains(Key("Map") + " Server is still running"));
                    KillStandIns();
                    Until(() => false, 1500);
                    foreach (string k in Three) sv[k].State = ServerState.Stopped; // no restart of what the test ended itself
                }
            }

            // A crash of one server while another one is being stopped
            Mode(root, "World", "normal", 3000);
            Mode(root, "Map", "normal");
            Mode(root, "Lobby", "normal");
            Call(f, "StartAll");
            Until(() => !Busy(f) && Three.All(k => Log(k).Contains("ready")), 20000);
            Call(f, "StopAll", true);
            Until(() => Log("World").Contains("saving"), 5000);
            sv["Map"].Proc.Kill();
            Until(() => !Busy(f), 20000);
            Check("a Map Server that crashes during Stop All stays stopped", !Until(() => sv["Map"].IsAlive, 6000));
            set.AutoRestartCrashed = false;

            // Restart All while the Map Server needs longer than the wait
            Mode(root, "Map", "normal", 14000);
            Mode(root, "World", "normal");
            Mode(root, "Lobby", "normal");
            Cmd("/c \"\"" + set.ExePath(Key("Map")) + "\"\"");
            Until(() => sv["Map"].IsAlive && Log("Map").Contains("ready"), 10000);
            f.Hide();
            bool shown = false;
            Answer(title, No, delegate { shown = f.Visible; });
            Call(f, "RestartAll");
            Until(() => !Busy(f), 40000);
            Check("Restart All starts nothing when a server was left running", !sv["World"].IsAlive && !sv["Lobby"].IsAlive && Messages(f).Contains("nothing was started again"));
            Check("a question brings the window back from the tray", shown);
            Until(() => !sv["Map"].IsAlive, 10000);
            Check("... and the server saved in its own time", Log("Map").Contains("SAVED"));
            KillStandIns();

            // A shutdown of Windows that is cancelled
            SendMessage(f.Handle, 0x11, IntPtr.Zero, IntPtr.Zero);
            SendMessage(f.Handle, 0x16, IntPtr.Zero, IntPtr.Zero);
            Until(() => false, 300);
            Check("a cancelled Windows shutdown leaves the manager working", !f.IsDisposed && ((System.Windows.Forms.Timer)Get(f, "pollTimer")).Enabled && ((System.Windows.Forms.Timer)Get(f, "uiTimer")).Enabled && ((NotifyIcon)Get(f, "tray")).Visible);
            f.Close();
            Check("closing the window ends it", f.IsDisposed && !((System.Windows.Forms.Timer)Get(f, "pollTimer")).Enabled);

            // Closing the manager while Stop All asks about the first server
            Mode(root, "World", "deaf");
            Mode(root, "Map", "normal");
            f = Open();
            Cmd("/c \"\"" + set.ExePath(Key("World")) + "\"\"");
            Cmd("/c \"\"" + set.ExePath(Key("Map")) + "\"\"");
            Until(() => sv["World"].IsAlive && sv["Map"].IsAlive && Log("World").Contains("ready") && Log("Map").Contains("ready"), 10000);
            MainForm closing = f;
            Answer("Stop " + Key("World") + " Server", No, delegate { Answer("Zodiark Manager", Yes); closing.Close(); });
            Call(f, "StopAll", true);
            Application.Run(f); // as in Program.cs: closing the window ends this loop, and with it the question's
            Until(() => false, 3000);
            Check("closing the manager during Stop All leaves the other servers running", f.IsDisposed && !Busy(f) && sv["Map"].IsAlive && !Log("Map").Contains("saving"));
            KillStandIns();
            database.Stop();
        }

        // ------------------------------------------------------------------ shortcuts

        private static void ShortcutTests()
        {
            MethodInfo create = typeof(Shortcuts).GetMethod("Create", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(string), typeof(string[]) }, null);
            MethodInfo target = typeof(Shortcuts).GetMethod("Target", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (string name in new[] { "plain", "\u0141\u00F3d\u017A", "\u65E5\u672C" })
            {
                string folder = Path.Combine(dir, name);
                Directory.CreateDirectory(folder);
                string exe = Path.Combine(folder, "a.exe");
                File.WriteAllText(exe, "");
                List<string> made = (List<string>)create.Invoke(null, new object[] { exe, new[] { folder } });
                Check("a shortcut in and to a folder with other letters points at the right file", made.Count == 1 && File.Exists(made[0]) && (string)target.Invoke(null, new object[] { made[0] }) == exe);
            }
        }
    }
}
