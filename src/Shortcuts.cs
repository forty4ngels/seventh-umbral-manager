using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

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
                    // Only one (own copy) shortcut fits in a folder: one that points at another copy stays, and so does the old one.
                    string own = Path.Combine(dir, Name);
                    if (!File.Exists(own)) Create(exe, new[] { dir });
                    else if (!String.Equals(Target(own), exe, StringComparison.OrdinalIgnoreCase)) continue;
                    File.Delete(old);
                }
            }
            catch (Exception) { } // a shortcut that can't be replaced must not stop the start
        }

        // The shell's own interface, not WScript.Shell: that one fails for paths with characters outside the Windows code page.
        private static string Target(string lnk)
        {
            IShellLinkW link = (IShellLinkW)new ShellLink();
            try
            {
                ((IPersistFile)link).Load(lnk, 0);
                StringBuilder path = new StringBuilder(1024);
                link.GetPath(path, path.Capacity, IntPtr.Zero, 0);
                return path.ToString();
            }
            finally { Marshal.ReleaseComObject(link); }
        }

        private static List<string> Create(string panelExe, string[] folders)
        {
            List<string> made = new List<string>();
            foreach (string dir in folders)
            {
                if (String.IsNullOrEmpty(dir)) continue;
                string lnk = Path.Combine(dir, Name);
                IShellLinkW link = (IShellLinkW)new ShellLink();
                try
                {
                    link.SetPath(panelExe);
                    link.SetWorkingDirectory(Path.GetDirectoryName(panelExe));
                    link.SetIconLocation(panelExe, 0);
                    link.SetDescription("Start, stop and monitor the FFXIV 1.0 Lobby, World and Map servers");
                    ((IPersistFile)link).Save(lnk, true);
                }
                finally { Marshal.ReleaseComObject(link); }
                made.Add(lnk);
            }
            return made;
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLink { }

        // Every method up to the last one used has to be here, in this order.
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int max, IntPtr findData, uint flags);
            void GetIDList(out IntPtr idList);
            void SetIDList(IntPtr idList);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int max);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int max);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int max);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int cmd);
            void SetShowCmd(int cmd);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int max, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
            void Resolve(IntPtr window, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
        }
    }
}
