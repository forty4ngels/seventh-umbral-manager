using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace ZodiarkManager
{
    // The shortcuts made from the More menu.
    public static class Shortcuts
    {
        // Not "Zodiark Manager": the installer's shortcuts have that name and may point at another copy.
        private const string Name = "Zodiark Manager (own copy).lnk";
        private const string OldName = "FFXIV Server Panel.lnk"; // until 1.1.1

        private static string[] Folders()
        {
            return new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.Programs) };
        }

        // Creates shortcuts on the desktop and in the Start menu. Returns the paths created.
        public static List<string> Create(string panelExe)
        {
            return Create(panelExe, Folders());
        }

        // After an update over a version from before the rename: a shortcut that version made for this folder points at
        // ServerPanel.exe. If that file is gone, the shortcut is replaced by one to this program. Others are left alone.
        public static void ReplaceOld()
        {
            try
            {
                string exe = System.Windows.Forms.Application.ExecutablePath;
                string oldExe = Path.Combine(Path.GetDirectoryName(exe), "ServerPanel.exe");
                if (File.Exists(oldExe)) return;
                foreach (string dir in Folders())
                {
                    string old = Path.Combine(dir, OldName);
                    if (String.IsNullOrEmpty(dir) || !File.Exists(old)) continue;
                    if (!String.Equals(Target(old), oldExe, StringComparison.OrdinalIgnoreCase)) continue;
                    Create(exe, new[] { dir });
                    File.Delete(old);
                }
            }
            catch (Exception) { } // a shortcut that can't be replaced must not stop the start
        }

        private static string Target(string lnk)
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

        private static List<string> Create(string panelExe, string[] folders)
        {
            List<string> made = new List<string>();
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(shellType);
            try
            {
                foreach (string dir in folders)
                {
                    if (String.IsNullOrEmpty(dir)) continue;
                    string lnk = Path.Combine(dir, Name);
                    object sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                    Type t = sc.GetType();
                    t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { panelExe });
                    t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(panelExe) });
                    t.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { panelExe + ",0" });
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
