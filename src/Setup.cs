using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;
using System.Diagnostics;
using System.Linq;
using System.Text;

internal static class Setup
{
    [STAThread]
    static int Main(string[] args)
    {
        bool verify = args.Length == 1 && args[0] == "--verify";
        Application.EnableVisualStyles();
        try
        {
            var target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NGA Fleet Tracker");
            const string title = "NGA Fleet Tracker 2.1.0 · Windows x64";
            if (!verify)
            {
                if (!Environment.Is64BitOperatingSystem)
                    throw new Exception("64-bit Windows is required.");
                if (System.Threading.Mutex.TryOpenExisting(@"Local\NGA.FleetTracker", out var active))
                {
                    active.Dispose();
                    throw new Exception("Exit Fleet Tracker before installing.");
                }

                using (var dialog = new Form
                {
                    Text = title,
                    ClientSize = new System.Drawing.Size(660, 490),
                    StartPosition = FormStartPosition.CenterScreen,
                    FormBorderStyle = FormBorderStyle.FixedDialog,
                    MaximizeBox = false
                }

                )
                using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("privacy")))
                {
                    var policy = new TextBox
                    {
                        Multiline = true,
                        ReadOnly = true,
                        ScrollBars = ScrollBars.Vertical,
                        Text = reader.ReadToEnd().Replace("\r", "").Replace("\n", "\r\n"),
                        TabStop = true
                    };
                    policy.SetBounds(16, 76, 628, 305);
                    var info = new Label
                    {
                        Text = "Install Fleet Tracker and ReplayShark here and add a Start menu shortcut?\n" + target + "\nReview the privacy policy below. Leaving transfers off clears the saved connection."
                    };
                    info.SetBounds(16, 12, 628, 60);
                    var allow = new CheckBox
                    {
                        Text = "Allow online connections and uploads, including any saved automatic uploads"
                    };
                    allow.SetBounds(16, 388, 628, 36);
                    var install = new Button
                    {
                        Text = "Install",
                        DialogResult = DialogResult.OK
                    };
                    install.SetBounds(422, 438, 105, 34);
                    var cancel = new Button
                    {
                        Text = "Cancel",
                        DialogResult = DialogResult.Cancel
                    };
                    cancel.SetBounds(539, 438, 105, 34);
                    dialog.Controls.AddRange(new Control[] { info, policy, allow, install, cancel });
                    dialog.CancelButton = cancel;
                    if (dialog.ShowDialog() != DialogResult.OK)
                        return 0;
                    var data = Path.Combine(target, "Data");
                    Directory.CreateDirectory(data);
                    var flag = Path.Combine(data, "offline.flag");
                    if (!allow.Checked)
                    {
                        File.WriteAllText(flag, "Offline");
                        File.Delete(Path.Combine(data, "settings.dat"));
                    }
                    else
                        File.Delete(flag);
                }
            }

            using (var payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("tracker.zip"))
            using (var zip = new ZipArchive(payload, ZipArchiveMode.Read))
            {
                foreach (string file in new[]
                {
                    "NGA-Fleet-Tracker.exe",
                    "replayshark.exe",
                    "game_versions.toml",
                    "LICENSE",
                    "THIRD_PARTY_NOTICES.txt",
                    "Readme.txt",
                    "PRIVACY.md",
                    "Lucide.txt",
                    "ReplayShark-LICENSE.txt"
                }

                )
                {
                    var item = zip.GetEntry(file);
                    if (item == null || item.Length == 0)
                        throw new InvalidDataException("Incomplete installer.");
                    using (var source = item.Open())
                    {
                        if (verify)
                        {
                            source.CopyTo(Stream.Null);
                            continue;
                        }

                        var path = Path.Combine(target, file);
                        using (var dest = File.Create(path))
                            source.CopyTo(dest);
                    }
                }
            }

            if (verify)
                return 0;
            var exe = Path.Combine(target, "NGA-Fleet-Tracker.exe");
            var shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "NGA Fleet Tracker.lnk");
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link = shell.CreateShortcut(shortcut);
            link.TargetPath = exe;
            link.IconLocation = exe + ",0";
            link.WorkingDirectory = target;
            link.Save();
            if (MessageBox.Show("Installation complete. Open Fleet Tracker now?", title, MessageBoxButtons.YesNo) == DialogResult.Yes)
                Process.Start(exe);
            return 0;
        }
        catch (Exception e)
        {
            if (!verify)
                MessageBox.Show(e.Message, "Installation failed");
            return 1;
        }
    }
}
