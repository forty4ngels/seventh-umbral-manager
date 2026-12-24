using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace ZodiarkManager
{
    // Finds a process's console window, including a hidden one, and asks it to close.
    internal static class ConsoleWindow
    {
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32")] private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);
        [DllImport("user32")] private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        private const uint WM_CLOSE = 0x0010;

        // Returns true if a console window was found and WM_CLOSE was posted to it.
        public static bool Close(int processId)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows(delegate(IntPtr h, IntPtr p)
            {
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid != (uint)processId) return true;
                StringBuilder cls = new StringBuilder(64);
                GetClassName(h, cls, cls.Capacity);
                if (cls.ToString() != "ConsoleWindowClass") return true;
                found = h;
                return false;
            }, IntPtr.Zero);
            return found != IntPtr.Zero && PostMessage(found, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        }
    }

    // Starts a console program in its own console window without activating that window, so a server
    // started in the background doesn't take the focus from the game or anything else in front.
    // ProcessStartInfo can't ask for this: its Minimized and Normal both activate the new window.
    internal static class QuietStart
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFO
        {
            public int cb;
            public string lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION
        {
            public IntPtr hProcess, hThread;
            public int dwProcessId, dwThreadId;
        }

        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CreateProcess(string app, StringBuilder cmdLine, IntPtr procAttrs, IntPtr threadAttrs,
            bool inheritHandles, uint flags, IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
        [DllImport("kernel32")] private static extern bool CloseHandle(IntPtr h);

        private const int STARTF_USESHOWWINDOW = 0x1;
        private const uint CREATE_NEW_CONSOLE = 0x10;
        public const short SW_HIDE = 0, SW_SHOWNOACTIVATE = 4, SW_SHOWMINNOACTIVE = 7;

        // Returns the started process, or throws Win32Exception.
        public static Process Start(string exe, string dir, short showWindow)
        {
            STARTUPINFO si = new STARTUPINFO();
            si.cb = Marshal.SizeOf(typeof(STARTUPINFO));
            si.dwFlags = STARTF_USESHOWWINDOW;
            si.wShowWindow = showWindow;
            PROCESS_INFORMATION pi;
            if (!CreateProcess(exe, new StringBuilder("\"" + exe + "\""), IntPtr.Zero, IntPtr.Zero, false,
                    CREATE_NEW_CONSOLE, IntPtr.Zero, dir, ref si, out pi))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                // Our own handle is still open here, so the id can't have been reused yet. Opening the Process
                // object's handle now keeps HasExited and ExitCode working after ours is closed.
                Process p = Process.GetProcessById(pi.dwProcessId);
                IntPtr h = p.Handle;
                return p;
            }
            finally
            {
                CloseHandle(pi.hThread);
                CloseHandle(pi.hProcess);
            }
        }
    }

    // How a stop ended. NotAsked: the request to close could not be delivered. StillRunning: it was, but the server
    // hasn't closed yet. In both cases the server is left running, because ending it would lose what it hasn't saved.
    public enum StopResult { Stopped, NotAsked, StillRunning }

    public enum ServerState { Stopped, Starting, Running, NotListening, Stopping, Crashed, StartupFailed }

    // Starts, stops and watches one server process. Processes started outside the panel are found and attached.
    public class ServerController
    {
        public readonly string Key;   // "Lobby", "World", "Map"
        private readonly Settings settings;

        public Process Proc;
        public DateTime StartTime = DateTime.MinValue;
        public volatile bool StopRequested;
        public DateTime ExitExpectedUntil;  // left running after a stop: an exit until then is no crash
        public ServerState State = ServerState.Stopped;
        public bool PortListening;
        public double CpuPercent;
        public long MemoryBytes;
        public int ErrorsSinceStart;
        public int LastExitCode;
        public DateTime LastExitTime;
        public bool StartupFailedSeen;   // "Press any key to continue" after a startup error
        public bool CrashedWaiting;      // logged an unhandled exception; its console waits for Enter
        public bool AttachedExternally;
        public int InaccessiblePid;      // running elevated: the panel can't watch or stop it

        private TimeSpan lastCpu;
        private DateTime lastCpuSample;
        private readonly List<DateTime> autoRestarts = new List<DateTime>();

        // Raised (on the polling thread) when the process exits without a stop from the panel.
        public event Action<ServerController> UnexpectedExit;

        public ServerController(string key, Settings settings)
        {
            Key = key;
            this.settings = settings;
        }

        public string ExePath { get { return settings.ExePath(Key); } }
        public string BinDir { get { return settings.BinDir(Key); } }
        public int Port { get { return settings.Port(Key); } }

        public bool IsAlive
        {
            get
            {
                try { return Proc != null && !Proc.HasExited; }
                catch (Exception) { return false; }
            }
        }

        public TimeSpan Uptime
        {
            get { return IsAlive ? DateTime.Now - StartTime : TimeSpan.Zero; }
        }

        // A newer exe than the one running means a rebuild happened since start.
        public bool RestartNeeded
        {
            get
            {
                if (!IsAlive) return false;
                try { return File.GetLastWriteTime(ExePath) > StartTime.AddSeconds(2); }
                catch (Exception) { return false; }
            }
        }

        public bool TryAttach()
        {
            if (IsAlive) return true;
            string name = Path.GetFileNameWithoutExtension(ExePath);
            Process[] found;
            try { found = Process.GetProcessesByName(name); }
            catch (Exception) { return false; }

            int inaccessible = 0;
            foreach (Process p in found)
            {
                // Another copy's server has the same name, so the path decides. MainModule gives the path as the program was
                // started, which is the one that fits if the server folder is reached through a link.
                string path = ProcessPath.Of(p.Id);
                bool ours = path != null && ProcessPath.Same(path, ExePath);
                if (!ours && path != null)
                {
                    try { ours = ProcessPath.Same(p.MainModule.FileName, ExePath); }
                    catch (Exception) { }
                    if (!ours) { p.Dispose(); continue; }
                }

                // Opening the handle now keeps it for the life of the Process object, so HasExited and ExitCode
                // keep working and the PID can't be reused under us. It fails for a server started elevated
                // (for example from Visual Studio run as administrator) when the panel isn't.
                try { IntPtr h = p.Handle; }
                catch (Exception) { inaccessible = p.Id; continue; }

                if (ours) // if the path isn't known yet, the next look will tell
                {
                    InaccessiblePid = 0;
                    Proc = p;
                    try { StartTime = p.StartTime; } catch (Exception) { StartTime = DateTime.Now; }
                    StopRequested = false;
                    ExitExpectedUntil = DateTime.MinValue;
                    StartupFailedSeen = false;
                    CrashedWaiting = false;
                    ErrorsSinceStart = 0;
                    AttachedExternally = true;
                    ResetCpu();
                    State = ServerState.Starting;
                    return true;
                }
            }
            InaccessiblePid = inaccessible;
            return false;
        }

        public void Start()
        {
            if (IsAlive) return;
            if (!File.Exists(ExePath))
                throw new FileNotFoundException("Server executable not found. Build the solution first.", ExePath);

            StopRequested = false;
            ExitExpectedUntil = DateTime.MinValue;
            StartupFailedSeen = false;
            CrashedWaiting = false;
            AttachedExternally = false;
            ErrorsSinceStart = 0;
            // The console opens without taking the focus, in every mode.
            short show;
            switch (settings.ConsoleWindow)
            {
                case ConsoleWindowMode.Hidden: show = QuietStart.SW_HIDE; break;
                case ConsoleWindowMode.Normal: show = QuietStart.SW_SHOWNOACTIVATE; break;
                default: show = QuietStart.SW_SHOWMINNOACTIVE; break;
            }
            try { Proc = QuietStart.Start(ExePath, BinDir, show); }
            catch (Exception)
            {
                // For example an exe marked to run as administrator, which CreateProcess refuses: start it
                // through the shell as before (the window may then take the focus).
                ProcessStartInfo psi = new ProcessStartInfo(ExePath);
                psi.WorkingDirectory = BinDir;
                psi.UseShellExecute = true;
                psi.WindowStyle = settings.ConsoleWindow == ConsoleWindowMode.Hidden ? ProcessWindowStyle.Hidden
                    : settings.ConsoleWindow == ConsoleWindowMode.Normal ? ProcessWindowStyle.Normal : ProcessWindowStyle.Minimized;
                Proc = Process.Start(psi);
            }
            try { StartTime = Proc.StartTime; } catch (Exception) { StartTime = DateTime.Now; }
            ResetCpu();
            State = ServerState.Starting;
        }

        // Blocking: run it off the UI thread. Asks the server to close, the same as a click on its window's X, and waits
        // for it. Never ends a server by force: see Kill. But after a click on the X Windows itself ends it about 5 seconds
        // later, saved or not, and that can't be told from a server that closed by itself.
        public StopResult Stop(int waitMs)
        {
            StopRequested = true; // also if it has just ended by itself: a stopped server isn't restarted
            if (!IsAlive) { State = ServerState.Stopped; return StopResult.Stopped; }
            ServerState before = State;
            State = ServerState.Stopping;
            bool asked = false;
            try
            {
                Proc.Refresh();
                int pid = Proc.Id;
                // A window can belong to several servers, and closing it closes them all. A server that the manager started is
                // alone in its window; for any other one the helper looks who else is there.
                int helper = AttachedExternally ? ConsoleClose.Ask(pid) : ConsoleClose.Failed;
                asked = helper == ConsoleClose.Sent;
                if (helper == ConsoleClose.Failed)
                {
                    asked = ConsoleWindow.Close(pid);
                    if (!asked && !AttachedExternally) asked = ConsoleClose.Ask(pid) == ConsoleClose.Sent;
                }
            }
            catch (Exception) { }
            return Wait(asked, waitMs, before);
        }

        // Waits longer for a server that was asked to close.
        public StopResult WaitForStop(int waitMs)
        {
            ServerState before = State;
            if (IsAlive) State = ServerState.Stopping;
            return Wait(true, waitMs, before);
        }

        private StopResult Wait(bool asked, int waitMs, ServerState before)
        {
            try { if (Proc.WaitForExit(asked ? waitMs : 0)) { State = ServerState.Stopped; return StopResult.Stopped; } }
            catch (Exception) { if (!IsAlive) { State = ServerState.Stopped; return StopResult.Stopped; } }
            State = before;
            return asked ? StopResult.StillRunning : StopResult.NotAsked;
        }

        // The user leaves it running. It may still close in a moment (it was asked, or the user closes its window), which
        // is no crash; a crash later on is.
        public void LeaveRunning()
        {
            ExitExpectedUntil = DateTime.Now.AddMinutes(2);
            StopRequested = false;
        }

        // Ends the server at once. The Map Server doesn't save its players then, so only after the user chose it.
        // Takes the process the question was about: by now Proc can be another one. Returns false if it still runs.
        public bool Kill(Process p)
        {
            StopRequested = true;
            try { p.Kill(); } catch (Exception) { }
            try { if (p.WaitForExit(5000)) { if (!IsAlive) State = ServerState.Stopped; return true; } } catch (Exception) { }
            return false;
        }

        private void ResetCpu()
        {
            try { lastCpu = Proc.TotalProcessorTime; } catch (Exception) { lastCpu = TimeSpan.Zero; }
            lastCpuSample = DateTime.UtcNow;
            CpuPercent = 0;
        }

        // Called about once a second from the UI timer.
        // Call TryAttach before, so that a server started outside the manager is found.
        public void Poll(ListeningPorts ports)
        {
            Process proc = Proc;
            if (proc == null)
            {
                // Here the port tells whether another program uses it.
                PortListening = ports.Any(Port);
                if (State != ServerState.Crashed && State != ServerState.StartupFailed) State = ServerState.Stopped;
                return;
            }
            PortListening = ports.By(Port, proc.Id);

            bool exited;
            try { exited = Proc.HasExited; } catch (Exception) { exited = true; }

            if (exited)
            {
                try { LastExitCode = Proc.ExitCode; } catch (Exception) { LastExitCode = 0; }
                LastExitTime = DateTime.Now;
                bool unexpected = !StopRequested && DateTime.Now > ExitExpectedUntil;
                Proc = null;
                CpuPercent = 0;
                MemoryBytes = 0;
                State = unexpected ? (StartupFailedSeen ? ServerState.StartupFailed : ServerState.Crashed) : ServerState.Stopped;
                if (unexpected && UnexpectedExit != null) UnexpectedExit(this);
                return;
            }

            try
            {
                Proc.Refresh();
                MemoryBytes = Proc.WorkingSet64;
                TimeSpan cpu = Proc.TotalProcessorTime;
                DateTime now = DateTime.UtcNow;
                double wall = (now - lastCpuSample).TotalMilliseconds;
                if (wall > 0)
                    CpuPercent = (cpu - lastCpu).TotalMilliseconds / (wall * Environment.ProcessorCount) * 100.0;
                lastCpu = cpu;
                lastCpuSample = now;
            }
            catch (Exception) { }

            if (State == ServerState.Stopping) return;
            if (StartupFailedSeen) { State = ServerState.StartupFailed; return; }
            if (CrashedWaiting) { State = ServerState.Crashed; return; }
            if (PortListening) State = ServerState.Running;
            else if ((DateTime.Now - StartTime).TotalSeconds < settings.StartupTimeoutSeconds) State = ServerState.Starting;
            else State = ServerState.NotListening;
        }

        // Limits automatic restarts to 3 in 5 minutes so a server that cannot start does not loop forever.
        public bool AllowAutoRestart()
        {
            DateTime cutoff = DateTime.Now.AddMinutes(-5);
            autoRestarts.RemoveAll(t => t < cutoff);
            if (autoRestarts.Count >= 3) return false;
            autoRestarts.Add(DateTime.Now);
            return true;
        }

        public static string StateText(ServerState s)
        {
            switch (s)
            {
                case ServerState.Stopped: return "Stopped";
                case ServerState.Starting: return "Starting...";
                case ServerState.Running: return "Running";
                case ServerState.NotListening: return "Running, port not listening";
                case ServerState.Stopping: return "Stopping...";
                case ServerState.Crashed: return "Crashed";
                case ServerState.StartupFailed: return "Startup failed";
            }
            return s.ToString();
        }
    }
}
