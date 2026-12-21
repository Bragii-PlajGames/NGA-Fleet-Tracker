using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Row = System.Collections.Generic.Dictionary<string, object>;

internal sealed class Tracker : Form
{
#if OFFLINE_TEST
 static readonly string Dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-"+Guid.NewGuid());
#else
    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NGA Fleet Tracker", "Data");
#endif
    const string SiteUrl = "https://nga.plajgames.com";
    static readonly string Offline = Path.Combine(Dir, "offline.flag");
    static readonly string Config = Path.Combine(Dir, "settings.dat");
    static readonly string History = Path.Combine(Dir, "imported.txt");
    // Direct compiler builds can inherit the legacy .NET Framework SSL3/TLS 1.0 defaults.
    static Tracker()
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
    }

    static readonly HttpClient Http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(45)
    };
    readonly HashSet<string> incomplete = new HashSet<string>();
    readonly HashSet<string> done = new HashSet<string>();
    readonly TextBox root = new TextBox(), key = new TextBox(), log = new TextBox();
    readonly Label status = new Label();
    readonly Button connect = new Button(), scan = new Button(), browse = new Button(), forget = new Button();
    readonly CheckBox watch = new CheckBox();
    readonly NotifyIcon tray = new NotifyIcon();
    readonly Timer timer = new Timer
    {
        Interval = 45000
    };
    string secret = "", account = "", name = "";
    readonly List<CheckBox> types = new List<CheckBox>();
    string[] Selected() => types.Where(c => c.Checked).Select(c => (string)c.Tag).ToArray();
    long since = DateTime.UtcNow.Ticks;
    readonly System.Threading.CancellationTokenSource stop = new System.Threading.CancellationTokenSource();
    bool working, closing, loading;
    DateTime retry = DateTime.MinValue;
#if OFFLINE_TEST
 [STAThread]static void Main(string[] args){
 Application.EnableVisualStyles();
 Application.SetCompatibleTextRenderingDefault(false);
 Directory.CreateDirectory(Dir);
 using(var f=new Tracker()){
 f.root.Text=args[0];f.account=args[1];f.name="Test account";f.secret="test";f.since=0;
 if(!f.Selected().SequenceEqual(new[]{"clan"}))throw new Exception("Unexpected defaults");
 foreach(var box in f.types)box.Checked=true;
 if(args.Length>2 && args[2]=="offline")f.watch.Checked=true;
 f.Save();
 if(args.Length>2 && args[2]=="offline"){
   File.WriteAllText(Offline,"Offline");
   using(var copy=new Tracker()){
     if(copy.secret!=""||copy.watch.Checked)throw new Exception("Offline mode failed");
   }
   return;
 }
 f.Opacity=0;f.ShowInTaskbar=false;
 f.Shown+=async(s,e)=>{
 using(var image=new Bitmap(f.Width,f.Height)){
 f.DrawToBitmap(image,new Rectangle(0,0,f.Width,f.Height));image.Save(Path.Combine(Replay.Base,"preview.png"));
 }
 f.Hide();
 try{
 if(args.Length>2){
   if(args[2]=="tray"){
    f.WindowState=FormWindowState.Minimized;
    f.tray.ContextMenuStrip.Items[1].PerformClick();
   }else if(args[2]=="busy"){
    var work=f.Run(()=>f.Import(true));
    await Task.Delay(900);
    f.Close();
    await work;
    if(!f.closing||f.working)throw new Exception("Close failed");
   }
   return;
 }
 await f.Import(true);
 Console.WriteLine("First scan: "+f.done.Count);
 var count=f.done.Count;
 await f.Import(false);
 if(f.done.Count!=count||count==0||requests!=count)throw new InvalidOperationException("Import check failed");
 using(var restored=new Tracker()){
 if(restored.Selected().Length!=6||restored.secret!="test"||restored.done.Count!=count)throw new InvalidOperationException("Restart check failed");
 }
 Console.WriteLine("Duplicate scan and settings restore passed");
 }catch(Exception ex){Console.Error.WriteLine(ex);Environment.ExitCode=1;}
 finally{if(!f.closing&&!f.IsDisposed)f.Close();}
 };
 Application.Run(f);
 }
 }
 static int requests;
#else
    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var guard = new System.Threading.Mutex(true, @"Local\NGA.FleetTracker", out bool first))
        {
            if (!first)
            {
                MessageBox.Show("Fleet Tracker is already running. Open it from your system tray.");
                return;
            }

            try
            {
                Directory.CreateDirectory(Dir);
                Application.Run(new Tracker());
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "NGA Fleet Tracker");
            }
        }
    }

#endif
    void Add(Control c, int x, int y, int w, int h, string text)
    {
        c.SetBounds(x, y, w, h);
        c.Text = text;
        Controls.Add(c);
        if (c is Button b)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Color.FromArgb(32, 59, 82);
            b.FlatAppearance.BorderSize = 0;
            b.Cursor = Cursors.Hand;
        }

        if (c is TextBox)
        {
            c.BackColor = Color.FromArgb(21, 42, 61);
            c.ForeColor = ForeColor;
        }
    }

    void Say(string s)
    {
        if (!IsDisposed)
        {
            if (log.TextLength > 18000)
                log.Clear();
            log.AppendText(DateTime.Now.ToString("HH:mm:ss") + "   " + s + Environment.NewLine);
        }
    }

    Tracker()
    {
        Text = "NGA Fleet Tracker · 2.0.2";
        ClientSize = new Size(680, 644);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = Color.FromArgb(10, 24, 39);
        ForeColor = Color.WhiteSmoke;
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        using (var stream = typeof(Tracker).Assembly.GetManifestResourceStream("anchor.ico"))
        using (var image = new Icon(stream, 64, 64))
        {
            var logo = new PictureBox
            {
                Image = image.ToBitmap(),
                SizeMode = PictureBoxSizeMode.Zoom
            };
            Add(logo, 22, 20, 64, 64, "");
            logo.Disposed += (s, e) => logo.Image.Dispose();
        }

        Add(new Label { ForeColor = Color.FromArgb(89, 215, 196), Font = new Font("Segoe UI", 10, FontStyle.Bold) }, 96, 19, 370, 25, "NGA   /   FLEET COMMAND      •      NA");
        Add(new Label { Font = new Font("Segoe UI", 20, FontStyle.Bold) }, 94, 43, 370, 50, "Fleet Tracker");
        var link = new Button();
        Add(link, 486, 32, 170, 37, "Open Fleet Command");
        link.Click += (s, e) => Process.Start(new ProcessStartInfo(SiteUrl) { UseShellExecute = true });
        Add(new Label(), 24, 100, 620, 24, "World of Warships installation folder");
        Add(root, 24, 127, 511, 30, "");
        root.ReadOnly = true;
        Add(browse, 544, 122, 112, 36, "Browse…");
        browse.Click += (s, e) =>
        {
            using (var f = new FolderBrowserDialog
            {
                Description = "Select the folder containing bin and replays",
                SelectedPath = root.Text,
                ShowNewFolderButton = false
            }

            )
            {
                if (f.ShowDialog() != DialogResult.OK)
                    return;
                if (!Valid(f.SelectedPath))
                {
                    Say("Choose the main game folder containing bin and replays.");
                    return;
                }

                root.Text = f.SelectedPath;
                Save();
            }
        };
        Add(new Label(), 24, 168, 640, 30, "Private upload key   ·   Fleet Command → Battle history → Create upload key");
        key.UseSystemPasswordChar = true;
        Add(key, 24, 201, 394, 28, "");
        Add(connect, 427, 196, 108, 36, "Connect");
        Add(forget, 544, 196, 112, 36, "Forget key");
        connect.Click += async (s, e) => await Run(async () =>
        {
            var entered = key.Text.Trim();
            if (!Regex.IsMatch(entered, "^[a-f0-9]{64}$"))
            {
                Say("Paste the 64-character key from Battle history.");
                return;
            }

            if (File.Exists(Offline) && MessageBox.Show("Enable connections to nga.plajgames.com and GitHub for version data and selected uploads? See PRIVACY.md in your installation folder.", "Enable transfers", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            var user = await Post(entered, "{\"connect\":true}");
            File.Delete(Offline);
            account = (string)user["id"];
            name = (string)user["name"];
            secret = entered;
            key.Clear();
            retry = DateTime.MinValue;
            Save();
            Say("Connected. Choose Import history or enable automatic uploads.");
        });
        forget.Click += (s, e) =>
        {
            watch.Checked = false;
            secret = account = name = "";
            key.Clear();
            Save();
            Say("Key removed here. Use Disconnect on the site to revoke it.");
        };
        Add(status, 24, 244, 632, 26, "Not connected");
        status.ForeColor = Color.FromArgb(255, 200, 100);
        Add(new Label { ForeColor = Color.FromArgb(89, 215, 196), Font = new Font("Segoe UI", 10, FontStyle.Bold) }, 24, 278, 625, 24, "BATTLE TYPES   /   History and automatic uploads");
        var labels = new[]
        {
            "Clan Battles",
            "Random Battles",
            "Ranked",
            "Brawls",
            "Co-op",
            "Special Events"
        };
        for (int i = 0; i < Replay.Modes.Length; i++)
        {
            var box = new CheckBox
            {
                Tag = Replay.Modes[i],
                Checked = i == 0
            };
            Add(box, 24 + i % 3 * 212, 305 + i / 3 * 31, 206, 29, labels[i]);
            types.Add(box);
        }

        Add(watch, 24, 374, 402, 35, "Automatically upload new selected battles");
        Add(scan, 439, 370, 217, 39, "Import history");
        scan.BackColor = Color.FromArgb(255, 195, 103);
        scan.ForeColor = BackColor;
        Add(new Label(), 24, 421, 635, 68, "Both teams’ names, builds and stats are uploaded. Only Clan Battles are shared. Other reports are private to you. Matching events can show attendance and battle counts. Replay files and chat stay on this PC.");
        log.Multiline = true;
        log.ScrollBars = ScrollBars.Vertical;
        log.ReadOnly = true;
        Add(log, 24, 496, 632, 126, "");
        tray.Icon = Icon;
        tray.Text = Text;
        tray.DoubleClick += (s, e) => RestoreWindow();
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open Fleet Tracker", null, (s, e) => RestoreWindow());
        menu.Items.Add("Exit", null, (s, e) => Close());
        tray.ContextMenuStrip = menu;
        Resize += (s, e) =>
        {
            if (WindowState == FormWindowState.Minimized)
            {
                tray.Visible = true;
                Hide();
            }
        };
        FormClosing += (s, e) =>
        {
            closing = true;
            timer.Stop();
            tray.Visible = false;
            stop.Cancel();
            if (working && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Enabled = false;
                status.Text = "Closing Fleet Tracker…";
            }
        };
        Disposed += (s, e) =>
        {
            timer.Dispose();
            tray.Dispose();
            menu.Dispose();
            stop.Dispose();
        };
        loading = true;
        if (File.Exists(History))
            done.UnionWith(File.ReadAllLines(History));
        try
        {
            if (File.Exists(Config))
            {
                var settings = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(Config), null, DataProtectionScope.CurrentUser)).Split('\n');
                root.Text = settings[0];
                account = settings[1];
                name = settings[2];
                secret = settings[3];
                since = long.Parse(settings[4]);
                watch.Checked = settings[5] == "1";
                if (settings.Length > 6)
                    foreach (var box in types)
                        box.Checked = settings[6].Split(',').Contains((string)box.Tag);
            }
        }
        catch
        {
            secret = "";
            watch.Checked = false;
            Say("Saved connection unavailable. Reconnect with a new key.");
        }

        if (!Valid(root.Text))
        {
            var paths = new[]
            {
                "C:\\Games\\World_of_Warships",
                "D:\\Games\\World_of_Warships",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam", "steamapps", "common", "World of Warships")
            };
            root.Text = paths.FirstOrDefault(Valid) ?? "";
        }

        if (File.Exists(Offline))
        {
            watch.Checked = false;
            secret = account = name = "";
        }

        loading = false;
        UpdateButtons();
        foreach (var box in types)
            box.CheckedChanged += (s, e) =>
            {
                if (Selected().Length == 0)
                    watch.Checked = false;
                Save();
            };
        watch.CheckedChanged += (s, e) =>
        {
            if (!loading)
            {
                if (watch.Checked)
                    since = DateTime.UtcNow.Ticks;
                Save();
                Say(watch.Checked ? "Watching for completed battles every 45 seconds." : "Automatic uploads paused.");
            }
        };
        scan.Click += async (s, e) =>
        {
            if (MessageBox.Show("Upload completed reports for the selected battle types for " + name + " from this folder and its version folders?", "Import history", MessageBoxButtons.YesNo) == DialogResult.Yes)
                await Run(() => Import(true));
        };
        timer.Tick += async (s, e) =>
        {
            if (!working && watch.Checked && secret != "" && DateTime.UtcNow >= retry)
                await Run(() => Import(false));
        };
        timer.Start();
        Say("Ready. Only use trusted replays from your own game.");
    }

    void RestoreWindow()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
        tray.Visible = false;
    }

    static bool Valid(string path) => path != "" && Directory.Exists(Path.Combine(path, "replays")) && Directory.Exists(Path.Combine(path, "bin"));
    void UpdateButtons()
    {
        connect.Enabled = browse.Enabled = key.Enabled = !working;
        forget.Enabled = !working && secret != "";
        foreach (var box in types)
            box.Enabled = !working;
        scan.Enabled = watch.Enabled = Selected().Length > 0 && !working && secret != "" && Valid(root.Text);
        status.Text = working ? "Working…" : secret == "" ? "Not connected" : "Connected as " + name + "   ·   " + done.Count(x => x.StartsWith(account + ".")) + " battles recorded on this PC";
    }

    void Save()
    {
        try
        {
            var plain = Encoding.UTF8.GetBytes(string.Join("\n", root.Text, account, name, secret, since.ToString(), watch.Checked ? "1" : "0", string.Join(",", Selected())));
            File.WriteAllBytes(Config, ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser));
        }
        catch
        {
            Say("Could not save settings for this Windows user.");
        }

        UpdateButtons();
    }

    async Task Run(Func<Task> act)
    {
        if (working || closing)
            return;
        working = true;
        UpdateButtons();
        try
        {
            await act();
        }
        catch (OperationCanceledException)when (closing)
        {
        }
        catch (UnauthorizedAccessException)
        {
            Say("Connection expired or denied. Create a new key in Battle history.");
            watch.Checked = false;
            secret = "";
            Save();
        }
        catch (HttpRequestException ex)
        {
            retry = DateTime.UtcNow.AddMinutes(3);
            Say("Connection failed. " + ex.GetBaseException().Message + " Pending reports can be retried.");
        }
        catch (TaskCanceledException)
        {
            retry = DateTime.UtcNow.AddMinutes(3);
            Say("Request timed out. Pending reports can be retried.");
        }
        catch (Exception ex)
        {
            retry = DateTime.UtcNow.AddMinutes(3);
            Say("Could not finish. " + ex.Message + " Pending reports can be retried.");
        }
        finally
        {
            working = false;
            if (closing)
            {
                if (!IsDisposed)
                    BeginInvoke(new Action(Close));
            }
            else
                UpdateButtons();
        }
    }

    async Task<Row> Post(string auth, string json, bool retryLimit = true)
    {
#if OFFLINE_TEST
 await Task.Yield();
 requests++;
 return new Row{{"arena",Replay.Json.Deserialize<Row>(json)["arena"]},{"status","imported"}};
#else
        using (var msg = new HttpRequestMessage(HttpMethod.Post, SiteUrl + "/api/replays"))
        {
            msg.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth);
            msg.Content = new StringContent(json, Encoding.UTF8, "application/json");
            using (var res = await Http.SendAsync(msg, stop.Token))
            {
                if (res.StatusCode == HttpStatusCode.Unauthorized || res.StatusCode == HttpStatusCode.Forbidden)
                    throw new UnauthorizedAccessException();
                if ((int)res.StatusCode == 429 && retryLimit)
                {
                    var wait = res.Headers.RetryAfter?.Delta?.TotalSeconds ?? 60;
                    await Task.Delay(TimeSpan.FromSeconds(Math.Min(120, Math.Max(1, wait + 1))), stop.Token);
                    return await Post(auth, json, false);
                }

                if ((int)res.StatusCode == 400 || (int)res.StatusCode == 413 || (int)res.StatusCode == 409)
                    throw new InvalidDataException("Report rejected (" + (int)res.StatusCode + ").");
                if (!res.IsSuccessStatusCode)
                    throw new HttpRequestException("Server returned " + (int)res.StatusCode + ".");
                return Replay.Json.Deserialize<Row>(await res.Content.ReadAsStringAsync());
            }
        }
#endif
    }

    async Task Import(bool history)
    {
        var path = root.Text;
        var cutoff = history ? 0 : since;
        var selected = Selected();
        if (!Valid(path))
        {
            Say("Choose your game installation first.");
            return;
        }

        var files = await Task.Run(() => Directory.EnumerateFiles(Path.Combine(path, "replays"), "*.wowsreplay", SearchOption.AllDirectories).TakeWhile(f => !stop.IsCancellationRequested).Where(f => File.GetLastWriteTimeUtc(f).Ticks >= cutoff && File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddSeconds(-15)).Select(f =>
        {
            try
            {
                return Replay.Header(f);
            }
            catch
            {
                return null;
            }
        }).Where(f => f != null && selected.Contains(f.Mode) && (history || !incomplete.Contains(f.File + "." + File.GetLastWriteTimeUtc(f.File).Ticks)) && f.Account == account && !done.Contains(account + "." + f.Arena)).GroupBy(f => f.Arena).Select(g => g.First()).OrderByDescending(f => f.Played).ToList());
        if (!history && files.Count == 0)
            return;
        Say(files.Count + " pending battles.");
        int uploaded = 0, duplicates = 0, skipped = 0;
        foreach (var batch in Enumerable.Range(0, (files.Count + 9) / 10).Select(i => files.Skip(i * 10).Take(10).ToList()))
        {
            if (closing)
                return;
            var reports = await Task.Run(() => ReadBatch(path, batch));
            foreach (var f in batch)
            {
                if (closing)
                    return;
                if (!reports.TryGetValue(f.Arena, out var payload))
                {
                    skipped++;
                    incomplete.Add(f.File + "." + File.GetLastWriteTimeUtc(f.File).Ticks);
                    Say("No readable final results for " + Path.GetFileName(f.File));
                    continue;
                }

                Row response;
                try
                {
                    response = await Post(secret, payload);
                }
                catch (InvalidDataException ex)
                {
                    skipped++;
                    Say(ex.Message + " " + Path.GetFileName(f.File));
                    continue;
                }

                if (Replay.Clean(response["arena"]) != f.Arena)
                    throw new InvalidDataException("Unexpected response.");
                if ((string)response["status"] == "imported")
                    uploaded++;
                else if ((string)response["status"] == "duplicate")
                    duplicates++;
                else
                    throw new InvalidDataException();
                var marker = account + "." + f.Arena;
                File.AppendAllText(History, marker + Environment.NewLine);
                done.Add(marker);
                Say(response["status"] + " · " + Path.GetFileName(f.File));
#if !OFFLINE_TEST
                await Task.Delay(450, stop.Token);
#endif
            }
        }

        Say("Imported " + uploaded + "   ·   Already online " + duplicates + "   ·   Unreadable " + skipped);
        if (skipped > 0)
            Say("Use Import history to retry skipped reports.");
    }

    Dictionary<string, string> ReadBatch(string root, List<Replay.FileInfo> files)
    {
        var result = new Dictionary<string, string>();
        try
        {
            var matches = Replay.Parse(root, files, stop.Token);
            foreach (var f in files)
            {
                try
                {
                    var match = matches.Single(r => Replay.Clean(((Row)r["metadata"])["timestamp"]).StartsWith(f.Stamp, StringComparison.Ordinal));
                    result[f.Arena] = Replay.Payload(f, match);
                }
                catch (InvalidOperationException)
                {
                }
                catch (InvalidDataException)
                {
                }
                catch (KeyNotFoundException)
                {
                }
                catch (InvalidCastException)
                {
                }
                catch (NullReferenceException)
                {
                }
                catch (OverflowException)
                {
                }
            }
        }
        catch (InvalidDataException)
        {
            if (files.Count > 1)
                foreach (var file in files)
                    foreach (var r in ReadBatch(root, new List<Replay.FileInfo> { file }))
                        result[r.Key] = r.Value;
        }

        return result;
    }
}
