using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace ZodiarkManager
{
    // Asks a server to close when no window can take the request: it runs in the console of another program (a command
    // prompt, a .bat file) or in Windows Terminal. Windows can send Ctrl+Break to such a console, which the servers
    // treat like a click on their window's X, but only from a program that is attached to it, and to everything in it.
    // So a second, short-lived copy of the manager does it (ZodiarkManager.exe --closeconsole <pid>), and only if the
    // server is alone there, apart from the command prompt itself.
    internal static class ConsoleClose
    {
        private delegate bool CtrlHandler(int type);
        [DllImport("kernel32", SetLastError = true)] private static extern bool AttachConsole(int pid);
        [DllImport("kernel32")] private static extern bool FreeConsole();
        [DllImport("kernel32", SetLastError = true)] private static extern bool SetConsoleCtrlHandler(CtrlHandler handler, bool add);
        [DllImport("kernel32", SetLastError = true)] private static extern bool GenerateConsoleCtrlEvent(int type, int group);
        [DllImport("kernel32", SetLastError = true)] private static extern int GetConsoleProcessList(int[] pids, int count);
        private const int CTRL_BREAK_EVENT = 1;
        private static CtrlHandler ignore; // in a field, so it isn't collected while Windows holds it

        // The helper's exit codes
        public const int Sent = 0, Failed = 3, Shared = 4;

        // Runs the helper. Returns one of the codes above.
        public static int Ask(int pid)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(System.Reflection.Assembly.GetEntryAssembly().Location, "--closeconsole " + pid);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    if (p.WaitForExit(5000)) return p.ExitCode == Failed || p.ExitCode == Shared ? p.ExitCode : Sent;
                    try { p.Kill(); } catch (Exception) { }
                    return Sent; // unknown: it may have asked, so wait for the server and don't offer to end it
                }
            }
            catch (Exception) { return Failed; }
        }

        // The helper itself, in its own process.
        public static int RunHelper(int pid)
        {
            FreeConsole();
            if (!AttachConsole(pid)) return Failed;
            try
            {
                ignore = delegate { return true; }; // this process is in that console now, too
                if (!SetConsoleCtrlHandler(ignore, true)) return Failed;
                if (!OnlyServerAndPrompt(pid)) return Shared;
                if (!GenerateConsoleCtrlEvent(CTRL_BREAK_EVENT, 0)) return Failed;
                Thread.Sleep(300);
                return Sent;
            }
            finally { FreeConsole(); }
        }

        private static bool OnlyServerAndPrompt(int pid)
        {
            int[] pids = new int[256];
            int n = GetConsoleProcessList(pids, pids.Length);
            if (n <= 0 || n > pids.Length) return false;
            int self = Process.GetCurrentProcess().Id;
            for (int i = 0; i < n; i++)
            {
                if (pids[i] == pid || pids[i] == self) continue;
                string path = ProcessPath.Of(pids[i]);
                if (path == null || !Path.GetFileName(path).Equals("cmd.exe", StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }
    }

    // The path of a process's exe. Unlike Process.MainModule this also works for a program that runs as administrator
    // and for one that is just starting.
    internal static class ProcessPath
    {
        [DllImport("kernel32", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32")] private static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder name, ref int size);
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        // Null if Windows doesn't tell.
        public static string Of(int pid)
        {
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                StringBuilder sb = new StringBuilder(2048);
                int size = sb.Capacity;
                return QueryFullProcessImageName(h, 0, sb, ref size) ? sb.ToString() : null;
            }
            finally { CloseHandle(h); }
        }

        public static bool Same(string a, string b)
        {
            try { return String.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }
    }

    // Which TCP ports are being listened on, and by which process.
    public class ListeningPorts
    {
        private readonly HashSet<int> ports = new HashSet<int>();
        private readonly HashSet<long> owned = new HashSet<long>();
        private bool ownersKnown = true;

        [DllImport("iphlpapi")] private static extern int GetExtendedTcpTable(IntPtr table, ref int size, bool sort, int family, int tableClass, int reserved);

        // Somebody listens on this port, at whatever address.
        public bool Any(int port) { return ports.Contains(port); }

        // This process listens on this port. Other server copies can use the same number at another address.
        public bool By(int port, int pid) { return ownersKnown ? owned.Contains(((long)pid << 16) | (uint)port) : ports.Contains(port); }

        public static ListeningPorts Now()
        {
            ListeningPorts p = new ListeningPorts();
            if (p.Read(2, 24, 8, 20) && p.Read(23, 56, 20, 52)) return p; // IPv4, IPv6
            p.ownersKnown = false;
            try
            {
                foreach (System.Net.IPEndPoint ep in System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners())
                    p.ports.Add(ep.Port);
            }
            catch (Exception) { }
            return p;
        }

        // The rows of a TCP_TABLE_OWNER_PID_LISTENER table: size of a row, and where its local port and its PID are.
        private bool Read(int family, int row, int portAt, int pidAt)
        {
            int size = 16 * 1024;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                IntPtr t = Marshal.AllocHGlobal(size);
                try
                {
                    int r = GetExtendedTcpTable(t, ref size, false, family, 3, 0);
                    if (r == 122) continue; // the table has grown: size is the new one
                    if (r != 0) return false;
                    int n = Marshal.ReadInt32(t);
                    for (int i = 0; i < n; i++)
                    {
                        int raw = Marshal.ReadInt32(t, 4 + i * row + portAt); // in network byte order
                        int port = ((raw & 0xFF) << 8) | ((raw >> 8) & 0xFF);
                        ports.Add(port);
                        owned.Add(((long)Marshal.ReadInt32(t, 4 + i * row + pidAt) << 16) | (uint)port);
                    }
                    return true;
                }
                catch (Exception) { return false; }
                finally { Marshal.FreeHGlobal(t); }
            }
            return false;
        }
    }
}
