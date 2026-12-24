using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ZodiarkManager
{
    // Finds the installed FFXIV 1.0 client and borrows its icon. The icon is never shipped with the panel:
    // it is read from the user's own ffxivgame.exe at build time (build.bat) or at run time.
    public static class GameClient
    {
        public const string ExeName = "ffxivgame.exe";

        // Returns the path of ffxivgame.exe, or null. Checks the setting, a running client, the uninstall registry and the usual folders.
        public static string Find(Settings settings)
        {
            // Registry values and settings can hold malformed paths; never let the lookup take the panel down.
            try { return FindCore(settings); }
            catch (Exception) { return null; }
        }

        private static string FindCore(Settings settings)
        {
            if (!String.IsNullOrEmpty(settings.GameClientPath) && File.Exists(settings.GameClientPath)) return settings.GameClientPath;

            string running = FromRunningProcess(settings.GameClientProcess);
            if (running != null) return running;

            foreach (string dir in RegistryInstallDirs())
            {
                string p = Path.Combine(dir, ExeName);
                if (File.Exists(p)) return p;
            }

            List<string> roots = new List<string>();
            roots.Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
            roots.Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
            foreach (DriveInfo d in DriveInfo.GetDrives())
                if (d.DriveType == DriveType.Fixed && d.IsReady) roots.Add(d.RootDirectory.FullName);
            foreach (string root in roots)
            {
                if (String.IsNullOrEmpty(root)) continue;
                foreach (string rel in new[] { @"SquareEnix\FINAL FANTASY XIV", @"Square Enix\FINAL FANTASY XIV", @"FINAL FANTASY XIV" })
                {
                    string p = Path.Combine(Path.Combine(root, rel), ExeName);
                    if (File.Exists(p)) return p;
                }
            }
            return null;
        }

        public static string FromRunningProcess(string processName)
        {
            try
            {
                foreach (Process p in Process.GetProcessesByName(processName))
                {
                    try { return p.MainModule.FileName; } catch (Exception) { }
                }
            }
            catch (Exception) { }
            return null;
        }

        private static IEnumerable<string> RegistryInstallDirs()
        {
            List<string> dirs = new List<string>();
            string[] keys = { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" };
            foreach (RegistryKey hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
            {
                foreach (string k in keys)
                {
                    try
                    {
                        using (RegistryKey root = hive.OpenSubKey(k))
                        {
                            if (root == null) continue;
                            foreach (string name in root.GetSubKeyNames())
                            {
                                using (RegistryKey app = root.OpenSubKey(name))
                                {
                                    if (app == null) continue;
                                    string display = app.GetValue("DisplayName") as string;
                                    string loc = app.GetValue("InstallLocation") as string;
                                    if (loc != null) loc = loc.Trim().Trim('"');
                                    if (String.IsNullOrEmpty(loc) || loc.IndexOfAny(Path.GetInvalidPathChars()) >= 0) loc = null;
                                    if (display != null && loc != null && display.IndexOf("FINAL FANTASY XIV", StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        dirs.Add(loc);
                                        dirs.Add(Path.Combine(loc, "FINAL FANTASY XIV"));
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception) { }
                }
            }
            return dirs;
        }

        // ---------------------------------------------------------------- icon extraction

        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)] private static extern IntPtr LoadLibraryEx(string file, IntPtr h, uint flags);
        [DllImport("kernel32")] private static extern bool FreeLibrary(IntPtr h);
        [DllImport("kernel32")] private static extern IntPtr FindResource(IntPtr h, IntPtr name, IntPtr type);
        [DllImport("kernel32")] private static extern IntPtr LoadResource(IntPtr h, IntPtr res);
        [DllImport("kernel32")] private static extern IntPtr LockResource(IntPtr res);
        [DllImport("kernel32")] private static extern uint SizeofResource(IntPtr h, IntPtr res);
        private delegate bool EnumResNameProc(IntPtr h, IntPtr type, IntPtr name, IntPtr param);
        [DllImport("kernel32")] private static extern bool EnumResourceNames(IntPtr h, IntPtr type, EnumResNameProc cb, IntPtr param);

        private const int RT_ICON = 3, RT_GROUP_ICON = 14;

        private static byte[] ReadResource(IntPtr module, IntPtr name, int type)
        {
            IntPtr r = FindResource(module, name, (IntPtr)type);
            if (r == IntPtr.Zero) return null;
            uint size = SizeofResource(module, r);
            IntPtr data = LockResource(LoadResource(module, r));
            if (data == IntPtr.Zero) return null;
            byte[] b = new byte[size];
            Marshal.Copy(data, b, 0, (int)size);
            return b;
        }

        // Rebuilds the exe's first icon group, every size, as .ico file bytes. Returns null if it has none.
        public static byte[] ExtractIconFile(string exePath)
        {
            IntPtr h = LoadLibraryEx(exePath, IntPtr.Zero, 0x2 | 0x20); // LOAD_LIBRARY_AS_DATAFILE | LOAD_LIBRARY_AS_IMAGE_RESOURCE
            if (h == IntPtr.Zero) return null;
            try
            {
                IntPtr first = IntPtr.Zero;
                bool found = false;
                EnumResourceNames(h, (IntPtr)RT_GROUP_ICON, delegate(IntPtr m, IntPtr t, IntPtr n, IntPtr p) { first = n; found = true; return false; }, IntPtr.Zero);
                if (!found) return null;
                byte[] group = ReadResource(h, first, RT_GROUP_ICON);
                if (group == null || group.Length < 6) return null;
                int count = BitConverter.ToUInt16(group, 4);
                List<byte[]> images = new List<byte[]>();
                for (int i = 0; i < count; i++)
                {
                    byte[] img = ReadResource(h, (IntPtr)BitConverter.ToUInt16(group, 6 + i * 14 + 12), RT_ICON);
                    if (img == null) return null;
                    images.Add(img);
                }
                using (MemoryStream ms = new MemoryStream())
                using (BinaryWriter w = new BinaryWriter(ms))
                {
                    w.Write((ushort)0);
                    w.Write((ushort)1);
                    w.Write((ushort)count);
                    int offset = 6 + 16 * count;
                    for (int i = 0; i < count; i++)
                    {
                        w.Write(group, 6 + i * 14, 12);   // width, height, colours, reserved, planes, bit count, size
                        w.Write(offset);
                        offset += images[i].Length;
                    }
                    foreach (byte[] img in images) w.Write(img);
                    w.Flush();
                    return ms.ToArray();
                }
            }
            finally { FreeLibrary(h); }
        }

        // The icon built into the panel (when assets\icon.ico existed at build time), else the game client's, else null.
        public static Icon LoadPanelIcon(Settings settings)
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ZodiarkManager.app.ico"))
                    if (s != null) return new Icon(s);
            }
            catch (Exception) { }
            return LoadGameIcon(Find(settings));
        }

        public static Icon LoadGameIcon(string gameExe)
        {
            if (gameExe == null) return null;
            try
            {
                byte[] ico = ExtractIconFile(gameExe);
                if (ico != null) return new Icon(new MemoryStream(ico));
            }
            catch (Exception) { }
            return null;
        }

        public static bool PanelHasBuiltInIcon()
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceInfo("ZodiarkManager.app.ico") != null;
        }

        // ---------------------------------------------------------------- shortcuts

        // Not "Zodiark Manager": the installer's shortcuts have that name and may point at another copy.
        private const string ShortcutName = "Zodiark Manager (own copy).lnk";
        private const string OldShortcutName = "FFXIV Server Panel.lnk"; // until 1.1.1

        private static string[] ShortcutFolders()
        {
            return new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.Programs) };
        }

        // Explorer shows the exe's own icon if one was built in; otherwise a shortcut points at the game client's icon.
        public static string ShortcutIcon(string panelExe, Settings settings)
        {
            return PanelHasBuiltInIcon() ? panelExe : Find(settings) ?? panelExe;
        }

        // Creates shortcuts on the desktop and in the Start menu. Returns the paths created.
        public static List<string> CreateShortcuts(string panelExe, string iconSource)
        {
            return CreateShortcuts(panelExe, iconSource, ShortcutFolders());
        }

        // After an update over a version from before the rename: a shortcut that version made for this folder points at
        // ServerPanel.exe. If that file is gone, the shortcut is replaced by one to this program. Others are left alone.
        public static void ReplaceOldShortcuts(Settings settings)
        {
            try
            {
                string exe = System.Windows.Forms.Application.ExecutablePath;
                string oldExe = Path.Combine(Path.GetDirectoryName(exe), "ServerPanel.exe");
                if (File.Exists(oldExe)) return;
                foreach (string dir in ShortcutFolders())
                {
                    string old = Path.Combine(dir, OldShortcutName);
                    if (String.IsNullOrEmpty(dir) || !File.Exists(old)) continue;
                    if (!String.Equals(ShortcutTarget(old), oldExe, StringComparison.OrdinalIgnoreCase)) continue;
                    CreateShortcuts(exe, ShortcutIcon(exe, settings), new[] { dir });
                    File.Delete(old);
                }
            }
            catch (Exception) { } // a shortcut that can't be replaced must not stop the start
        }

        private static string ShortcutTarget(string lnk)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(shellType);
            try
            {
                object sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                try { return sc.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null) as string; }
                finally { Marshal.ReleaseComObject(sc); }
            }
            finally { Marshal.ReleaseComObject(shell); }
        }

        private static List<string> CreateShortcuts(string panelExe, string iconSource, string[] folders)
        {
            List<string> made = new List<string>();
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(shellType);
            try
            {
                foreach (string dir in folders)
                {
                    if (String.IsNullOrEmpty(dir)) continue;
                    string lnk = Path.Combine(dir, ShortcutName);
                    object sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                    Type t = sc.GetType();
                    t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { panelExe });
                    t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(panelExe) });
                    t.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { iconSource + ",0" });
                    t.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "Start, stop and monitor the FFXIV 1.0 Lobby, World and Map servers" });
                    t.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
                    Marshal.ReleaseComObject(sc);
                    made.Add(lnk);
                }
            }
            finally { Marshal.ReleaseComObject(shell); }
            return made;
        }
    }
}
