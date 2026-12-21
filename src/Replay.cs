using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using Row = System.Collections.Generic.Dictionary<string, object>;

internal static class Replay
{
    internal static readonly string Base = AppDomain.CurrentDomain.BaseDirectory;
    internal static readonly JavaScriptSerializer Json = new JavaScriptSerializer
    {
        MaxJsonLength = 32000000
    };
    internal static string Clean(object value) => Regex.Replace(Convert.ToString(value) ?? "", @"\s+", " ").Trim();
    internal static IEnumerable<Row> Items(object list) => ((object[])list ?? Array.Empty<object>()).OfType<Row>();
    static int Count(object value) => Convert.ToInt32(value);
    internal sealed class FileInfo
    {
        internal string File, Account, Arena, Stamp, Mode, Build;
        internal DateTime Played;
    }

    internal static readonly string[] Modes =
    {
        "clan",
        "pvp",
        "ranked",
        "brawl",
        "pve",
        "event"
    };
    internal static FileInfo Header(string path)
    {
        using (var f = new BinaryReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
        {
            if (f.ReadUInt32() != 0x11343212 || f.ReadUInt32() != 3)
                return null;
            byte[] Block()
            {
                var size = f.ReadInt32();
                if (size < 0 || size > 1048576)
                    throw new InvalidDataException();
                return f.ReadBytes(size);
            }

            var info = Json.Deserialize<Row>(Encoding.UTF8.GetString(Block()));
            var mode = (string)info["matchGroup"];
            var build = Clean(info["clientVersionFromExe"]).Split(',').Last().Trim();
            if (!Regex.IsMatch(build, "^[0-9]{1,10}$"))
                return null;
            if (!Modes.Contains(mode))
                return null;
            Block();
            var ids = Encoding.ASCII.GetString(Block()).Split('.');
            if (ids.Length != 2 || ids.Any(id => !Regex.IsMatch(id, "^[0-9]{1,20}$")))
                throw new InvalidDataException();
            var local = DateTime.ParseExact((string)info["dateTime"], "dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None);
            return new FileInfo
            {
                File = path,
                Build = build,
                Mode = mode,
                Account = ids[0],
                Arena = ids[1],
                Stamp = local.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
                Played = local.ToUniversalTime()
            };
        }
    }

    static object Player(Row p)
    {
        bool bot = true.Equals(p["is_bot"]);
        if ((!bot && (string)p["realm"] != "NA") || p["server_results"] == null)
            throw new InvalidDataException();
        var s = (Row)p["server_results"];
        var b = p["build"] as Row;
        string[] List(string key) => Items(b?[key]).Select(x => Clean(x["name"])).ToArray();
        return new
        {
            bot,
            id = Clean(p["db_id"]),
            side = p["team_id"],
            name = Clean(p["name"]),
            clan = Clean(p["clan"]),
            ship = Clean(p["ship_name"]) == "" && bot ? "Scenario unit" : Clean(p["ship_name"]),
            damage = s["damage"],
            kills = s["kills"],
            xp = s["raw_xp"],
            spotting = s["spotting_damage"],
            taken = s["received_damage"],
            potential = s["potential_damage"],
            fires = s["fires_dealt"],
            floods = s["floods_dealt"],
            citadels = s["citadels_dealt"],
            critical = s["crits_dealt"],
            hits = s["hits"],
            torpedoes = s["torpedoes_spotted"],
            planes = ((Row)s["planes_killed"]).Values.Sum(Count),
            survived = p["survived"],
            seconds = Count(p["time_lived_secs"]),
            points = ((Row)p["skill_info"])["skill_points"],
            skills = Items(b?["captain_skills"]).SelectMany(t => Items(t["skills"])).Where(k => true.Equals(k["learned"])).Select(k => Clean(k["name"])).ToArray(),
            upgrades = ((object[])b?["modernization_slots"] ?? Array.Empty<object>()).Select(x => x == null ? "Empty" : Clean(((Row)x)["name"])).ToArray(),
            signals = List("signals"),
            modules = List("loadout"),
            consumables = Items(p["consumables"]).Select(c => Clean(c["display_name"]) + " × " + Clean(c["charges_used"])).ToArray()
        };
    }

    internal static string Payload(FileInfo file, Row match)
    {
        var meta = (Row)match["metadata"];
        var players = Items(match["players"]).ToList();
        if (players.Select(p => Count(p["team_id"])).Distinct().Count() != 2)
            throw new InvalidDataException("Missing team roster.");
        if ((string)meta["match_group"] != file.Mode || !Clean(meta["timestamp"]).StartsWith(file.Stamp, StringComparison.Ordinal) || Clean(players.Single(p => true.Equals(p["is_self"]))["db_id"]) != file.Account)
            throw new InvalidDataException();
        var result = meta["results_battle_result"] as Row;
        if (result == null || !new[]
        {
            "Win",
            "Loss"
        }.Contains(result["type"]))
            throw new InvalidDataException("No final result.");
        return Json.Serialize(new { arena = file.Arena, mode = file.Mode, started = file.Played.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture), map = Clean(meta["map"]), duration = Count(meta["played_duration"]), winner = result["team_id"], players = players.Select(Player).ToArray() });
    }

    static string Quote(string arg)
    {
        if (arg.Contains("\""))
            throw new InvalidDataException();
        return "\"" + arg.TrimEnd('\\') + "\"";
    }

    static readonly System.Net.Http.HttpClient Data = new System.Net.Http.HttpClient(new System.Net.Http.HttpClientHandler { AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate })
    {
        MaxResponseContentBufferSize = 8000000,
        Timeout = TimeSpan.FromSeconds(90)
    };
    static string Constants(string build, System.Threading.CancellationToken stop)
    {
        var folder = Path.Combine(Base, "Data", "versions");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, build + ".json");
        if (File.Exists(file))
            return file;
        System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;
        var uri = "https://raw.githubusercontent.com/padtrack/wows-constants/main/data/versions/" + build + ".json?build=" + build;
        using (var res = Data.GetAsync(uri, stop).GetAwaiter().GetResult())
        {
            if (res.StatusCode == System.Net.HttpStatusCode.NotFound)
                return null;
            res.EnsureSuccessStatusCode();
            var bytes = res.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
            if (!(Json.DeserializeObject(Encoding.UTF8.GetString(bytes)) is Row))
                throw new IOException("Invalid game version data.");
            var tmp = file + "." + Guid.NewGuid();
            File.WriteAllBytes(tmp, bytes);
            File.Move(tmp, file);
            return file;
        }
    }

    internal static List<Row> Parse(string root, IList<FileInfo> files, System.Threading.CancellationToken stop = default)
    {
        stop.ThrowIfCancellationRequested();
        if (files.Any(f => f.Build != files[0].Build))
            return files.GroupBy(f => f.Build).SelectMany(g => Parse(root, g.ToList(), stop)).ToList();
        var constants = Constants(files[0].Build, stop);
        var exe = Path.Combine(Base, "replayshark.exe");
        using (var sha = SHA256.Create())
        using (var stream = File.OpenRead(exe))
            if (BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "") != "C5C0EBFBD99647CDF01B246A1ACEA23E4A14128915E7CF418858097C4249F292")
                throw new InvalidDataException("Please reinstall the replay reader.");
        var output = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var args = "-g " + Quote(root) + (constants == null ? "" : " -c " + Quote(constants)) + " battle-results --out-file " + Quote(output) + " " + string.Join(" ", files.Select(f => Quote(f.File)));
            using (var p = Process.Start(new ProcessStartInfo(exe, args) { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Base }))
            {
                var elapsed = Stopwatch.StartNew();
                while (!p.WaitForExit(100))
                {
                    if (!stop.IsCancellationRequested && elapsed.Elapsed.TotalSeconds < 120)
                        continue;
                    try
                    {
                        p.Kill();
                    }
                    catch (InvalidOperationException)
                    {
                    }

                    p.WaitForExit(2000);
                    stop.ThrowIfCancellationRequested();
                    throw new TimeoutException();
                }

                stop.ThrowIfCancellationRequested();
                if (p.ExitCode != 0 || !File.Exists(output))
                    throw new InvalidDataException("Cannot read final results.");
            }

            var obj = Json.DeserializeObject(File.ReadAllText(output));
            return obj is Row one ? new List<Row>
            {
                one
            }

            : Items(obj).ToList();
        }
        finally
        {
            if (File.Exists(output))
                File.Delete(output);
        }
    }
}
