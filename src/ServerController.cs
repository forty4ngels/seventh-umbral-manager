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

    public enum ServerState { Stopped, Starting, Running, NotListening, Stopping, Crashed, StartupFailed }

    // Starts, stops and watches one server process. Processes started outside the panel are found and attached.
    public class ServerController
    {
        public readonly string Key;   // "Lobby", "World", "Map"
        private readonly Settings settings;

        public Process Proc;
        public DateTime StartTime = DateTime.MinValue;
        public volatile bool StopRequested;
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
                // Opening the handle now keeps it for the life of the Process object, so HasExited and ExitCode
                // keep working and the PID can't be reused under us. It fails for a server started elevated
                // (for example from Visual Studio run as administrator) when the panel isn't.
                try { IntPtr h = p.Handle; }
                catch (Exception) { inaccessible = p.Id; continue; }

                bool match = true;
                try { match = String.Equals(p.MainModule.FileName, ExePath, StringComparison.OrdinalIgnoreCase); }
                catch (Exception) { /* 32/64-bit mismatch: accept by name */ }
                if (match)
                {
                    InaccessiblePid = 0;
                    Proc = p;
                    try { StartTime = p.StartTime; } catch (Exception) { StartTime = DateTime.Now; }
                    StopRequested = false;
                    StartupFailedSeen = false;
                    CrashedWaiting = false;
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

        // Blocking: run it off the UI thread.
        public void Stop(int graceMs)
        {
            if (!IsAlive) { State = ServerState.Stopped; return; }
            StopRequested = true;
            State = ServerState.Stopping;
            try
            {
                Proc.Refresh();
                // Close the console window: the server exits as if its window was closed. MainWindowHandle
                // skips hidden windows, so with ConsoleWindow = Hidden look the console window up directly.
                if (Proc.MainWindowHandle != IntPtr.Zero)
                    Proc.CloseMainWindow();
                else
                    ConsoleWindow.Close(Proc.Id);
                if (!Proc.WaitForExit(graceMs))
                {
                    Proc.Kill();
                    Proc.WaitForExit(5000);
                }
            }
            catch (Exception)
            {
                try { if (!Proc.HasExited) Proc.Kill(); } catch (Exception) { }
            }
            State = ServerState.Stopped;
        }

        private void ResetCpu()
        {
            try { lastCpu = Proc.TotalProcessorTime; } catch (Exception) { lastCpu = TimeSpan.Zero; }
            lastCpuSample = DateTime.UtcNow;
            CpuPercent = 0;
        }

        // Called about once a second from the UI timer.
        public void Poll(HashSet<int> listeningPorts)
        {
            PortListening = listeningPorts.Contains(Port);

            if (Proc == null)
            {
                if (State != ServerState.Crashed && State != ServerState.StartupFailed) State = ServerState.Stopped;
                TryAttach();
                return;
            }

            bool exited;
            try { exited = Proc.HasExited; } catch (Exception) { exited = true; }

            if (exited)
            {
                try { LastExitCode = Proc.ExitCode; } catch (Exception) { LastExitCode = 0; }
                LastExitTime = DateTime.Now;
                bool unexpected = !StopRequested;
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
