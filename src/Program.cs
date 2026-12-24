using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace ZodiarkManager
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            ToolStripManager.Renderer = Theme.Renderer;

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string settingsPath = Path.Combine(baseDir, "ZodiarkManager.settings.xml");
            // Until version 1.1.1 the program was called FFXIV 1.0 Server Panel and kept its settings in this file.
            string oldSettingsPath = Path.Combine(baseDir, "ServerPanel.settings.xml");

            string mode = args.Length > 0 ? args[0] : "";
            int target;
            if (mode == "--closeconsole")
                return args.Length > 1 && int.TryParse(args[1], out target) ? ConsoleClose.RunHelper(target) : ConsoleClose.Failed;
            if (mode == "--selftest")
                return SelfTest.Run(LoadSettings(settingsPath, oldSettingsPath), args.Length > 1 ? args[1] : Path.Combine(baseDir, "selftest.txt"));
            if (mode == "--makeart" && args.Length > 1)
            {
                // Used by build.bat: the installer's icon and pictures are drawn by the panel itself,
                // so no image file is kept in the repository and no game file goes into the installer.
                Art.WriteBuildArt(args[1]);
                return 0;
            }
            if (mode == "--makebanner" && args.Length > 1)
            {
                // Draws the README's two banners into a folder (docs).
                Art.WriteReadmeBanners(args[1]);
                return 0;
            }

            bool smoke = mode == "--smoke";
            string smokeReport = args.Length > 1 ? args[1] : Path.Combine(baseDir, "smoketest.txt");

            int result = 0;
            bool createdNew;
            // The name is the one from before the rename, so an older version and this one can't run at the same time.
            using (Mutex mutex = new Mutex(true, "FFXIV_Meteor_ServerPanel", out createdNew))
            {
                if (!createdNew && !smoke)
                {
                    MessageBox.Show("Zodiark Manager is already open (or its older version, FFXIV 1.0 Server Panel).", "Zodiark Manager", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 1;
                }

                string usedPath = File.Exists(settingsPath) || !File.Exists(oldSettingsPath) ? settingsPath : oldSettingsPath;
                string loadError;
                bool locked;
                Settings settings = Settings.Load(usedPath, out loadError, out locked);
                if (loadError != null && !smoke && !SettingsUnreadable(usedPath, loadError, locked)) return 1;
                if (!smoke && !Settings.IsServerRoot(settings.ServerRoot))
                {
                    if (!ChooseServerRoot(settings, true)) return 1;
                    string saveError = settings.Save(settingsPath);
                    if (saveError != null)
                        MessageBox.Show("The server folder could not be saved, so the manager will ask for it again next time.\n\n" +
                            settingsPath + "\n" + saveError, "Zodiark Manager setup", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }

                if (!smoke)
                {
                    // Only now, when this start goes through: until then the older version may still change its settings.
                    if (loadError == null && !File.Exists(settingsPath) && File.Exists(oldSettingsPath))
                    {
                        try { File.Copy(oldSettingsPath, settingsPath, false); }
                        catch (Exception) { } // the settings are loaded, and are saved when the window closes
                    }
                    Shortcuts.ReplaceOld();
                }

                if (smoke)
                {
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                    Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
                    {
                        result = 2;
                        File.AppendAllText(smokeReport, "EXCEPTION: " + e.Exception + Environment.NewLine);
                        Application.Exit();
                    };
                    File.WriteAllText(smokeReport, "smoke test started " + DateTime.Now + Environment.NewLine);
                }

                using (MainForm form = new MainForm(settings, settingsPath, smoke ? smokeReport : null))
                    Application.Run(form);
            }
            return result;
        }

        // Reads the older version's settings as long as there are none of this one's in the folder.
        private static Settings LoadSettings(string settingsPath, string oldSettingsPath)
        {
            return Settings.Load(File.Exists(settingsPath) || !File.Exists(oldSettingsPath) ? settingsPath : oldSettingsPath);
        }

        // The settings file is there but can't be used. Going on would replace it with defaults at the next save, so a
        // file that is only locked ends the start, and a damaged one is kept as a copy. Returns false to end the start.
        private static bool SettingsUnreadable(string path, string error, bool locked)
        {
            if (locked)
            {
                MessageBox.Show("The settings file can't be opened, probably because another program is using it. Nothing was changed. Try again in a moment.\n\n" +
                    path + "\n" + error, "Zodiark Manager", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            string kept = path + ".unreadable";
            try { File.Copy(path, kept, true); }
            catch (Exception ex)
            {
                MessageBox.Show("The settings file is damaged and could not be copied, so the manager won't replace it.\n\n" +
                    path + "\n" + error + "\n" + ex.Message, "Zodiark Manager", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            MessageBox.Show("The settings file is damaged, so the manager starts with default settings. The old file is kept as:\n\n" +
                kept + "\n\n" + error, "Zodiark Manager", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return true;
        }

        // First run (or the saved folder has gone): use a server checkout found near the panel, or ask for one.
        // Returns false if the user cancels.
        public static bool ChooseServerRoot(Settings settings, bool firstRun)
        {
            if (firstRun)
            {
                int count;
                string found = Settings.DetectServerRoot(out count);
                if (found != null)
                {
                    string head = count > 1
                        ? "Found " + count + " Project Meteor server checkouts. The most recently built one is:"
                        : "Found a Project Meteor server checkout at:";
                    DialogResult r = MessageBox.Show(head + "\n\n" + found + "\n\nUse this folder? Choose No to pick a different one.",
                        "Zodiark Manager setup", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                    if (r == DialogResult.Cancel) return false;
                    if (r == DialogResult.Yes) { settings.ServerRoot = found; return true; }
                }
                else
                {
                    string why = String.IsNullOrEmpty(settings.ServerRoot)
                        ? "Choose the server checkout folder: the one that contains 'Lobby Server', 'World Server', 'Map Server' and 'Data'."
                        : "The server folder\n\n" + settings.ServerRoot + "\n\nno longer contains the server projects. Choose the server checkout folder.";
                    if (MessageBox.Show(why, "Zodiark Manager setup", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return false;
                }
            }

            while (true)
            {
                using (FolderBrowserDialog d = new FolderBrowserDialog())
                {
                    d.Description = "Select the server checkout folder (contains 'Lobby Server', 'World Server', 'Map Server' and 'Data').";
                    d.ShowNewFolderButton = false;
                    if (Directory.Exists(settings.ServerRoot)) d.SelectedPath = settings.ServerRoot;
                    if (d.ShowDialog() != DialogResult.OK) return false;
                    if (Settings.IsServerRoot(d.SelectedPath)) { settings.ServerRoot = d.SelectedPath; return true; }
                    if (MessageBox.Show("That folder doesn't contain 'Lobby Server', 'World Server' and 'Map Server'.\n\nChoose again?",
                        "Zodiark Manager setup", MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning) != DialogResult.Retry) return false;
                }
            }
        }
    }
}
