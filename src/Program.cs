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
            bool carriedOver;
            Settings settings = LoadSettings(baseDir, settingsPath, out carriedOver);

            string mode = args.Length > 0 ? args[0] : "";
            if (mode == "--selftest")
                return SelfTest.Run(settings, args.Length > 1 ? args[1] : Path.Combine(baseDir, "selftest.txt"));
            if (mode == "--extract-icon")
                return ExtractIcon(settings, args);
            if (mode == "--makeart" && args.Length > 1)
            {
                // Used by build.bat: the installer's icon and pictures are drawn by the panel itself,
                // so no image file is kept in the repository and no game file goes into the installer.
                Art.WriteBuildArt(args[1]);
                return 0;
            }
            if (mode == "--makebanner" && args.Length > 1)
            {
                // Draws the README's banner (docs\banner.png) with the panel's own artwork.
                Art.WriteReadmeBanner(args[1]);
                return 0;
            }

            bool smoke = mode == "--smoke";
            string smokeReport = args.Length > 1 ? args[1] : Path.Combine(baseDir, "smoketest.txt");

            bool createdNew;
            // The name is the one from before the rename, so an older version and this one can't run at the same time.
            using (Mutex mutex = new Mutex(true, "FFXIV_Meteor_ServerPanel", out createdNew))
            {
                if (!createdNew && !smoke)
                {
                    MessageBox.Show("Zodiark Manager is already open (or its older version, FFXIV 1.0 Server Panel).", "Zodiark Manager", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 1;
                }

                if (!smoke && !Settings.IsServerRoot(settings.ServerRoot))
                {
                    if (!ChooseServerRoot(settings, true)) return 1;
                    string saveError = settings.Save(settingsPath);
                    if (saveError != null)
                        MessageBox.Show("The server folder could not be saved, so the panel will ask for it again next time.\n\n" +
                            settingsPath + "\n" + saveError, "Zodiark Manager setup", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }

                if (carriedOver && !smoke) GameClient.ReplaceOldShortcuts(settings);

                if (smoke)
                {
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                    Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
                    {
                        File.AppendAllText(smokeReport, "EXCEPTION: " + e.Exception + Environment.NewLine);
                        Application.Exit();
                    };
                    File.WriteAllText(smokeReport, "smoke test started " + DateTime.Now + Environment.NewLine);
                }

                using (MainForm form = new MainForm(settings, settingsPath, smoke ? smokeReport : null))
                    Application.Run(form);
            }
            return 0;
        }

        // Until version 1.1.1 the program was called FFXIV 1.0 Server Panel and kept its settings in ServerPanel.settings.xml.
        // The first start of a newer version in the same folder copies them; the old file is left alone.
        private static Settings LoadSettings(string baseDir, string settingsPath, out bool carriedOver)
        {
            carriedOver = false;
            string old = Path.Combine(baseDir, "ServerPanel.settings.xml");
            if (File.Exists(settingsPath) || !File.Exists(old)) return Settings.Load(settingsPath);
            try
            {
                File.Copy(old, settingsPath, false);
                carriedOver = true;
            }
            catch (Exception) { }
            return Settings.Load(old);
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

        // ZodiarkManager.exe --extract-icon <out.ico> [path\to\ffxivgame.exe]
        // Used by build.bat. Exit code 0 = written, 3 = game client not found, 4 = no icon in it.
        private static int ExtractIcon(Settings settings, string[] args)
        {
            if (args.Length < 2) return 2;
            string game = args.Length > 2 ? args[2] : GameClient.Find(settings);
            if (game == null || !File.Exists(game)) return 3;
            byte[] ico = GameClient.ExtractIconFile(game);
            if (ico == null) return 4;
            string dir = Path.GetDirectoryName(Path.GetFullPath(args[1]));
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(args[1], ico);
            return 0;
        }
    }
}
