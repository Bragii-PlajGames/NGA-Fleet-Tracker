using System;
using System.IO;
using System.Linq;
using Row = System.Collections.Generic.Dictionary<string, object>;

// Pair raw and empty-config normalized outputs from the same replay.
internal static class RawReader
{
    internal const int Baseline = 13699633;
    internal static bool CanTry(string build) =>
        int.TryParse(build, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int n) && n >= Baseline;

    static void Require(bool ok, string field)
    {
        if (!ok) throw new InvalidDataException(field);
    }

    static int Number(object value)
    {
        Require(value is int || value is long || value is decimal || value is double, "number");
        decimal n = Convert.ToDecimal(value);
        Require(n >= 0 && n <= int.MaxValue, "range");
        return (int)n;
    }

    static Row Statistics(object[] v, bool carrier)
    {
        int Sum(params int[] indices) => indices.Sum(i => v[i] == null ? 0 : Number(v[i]));
        // Multiple slots agreed across the corpus. Reject divergence until disambiguated.
        Require(Equals(v[32], v[498]) && Equals(v[87], v[499]) && Equals(v[88], v[500]), "counter disagreement");
        Require(v[415] is int || (v[415] is decimal && (decimal)v[415] == 0), "xp type");
        return new Row {
            ["raw_xp"] = v[415] is int ? v[415] : null,
            ["damage"] = Number(v[438]), ["kills"] = Number(v[32]),
            ["spotting_damage"] = Number(v[424]), ["torpedoes_spotted"] = Number(v[423]),
            ["fires_dealt"] = Number(v[87]), ["floods_dealt"] = Number(v[88]),
            ["citadels_dealt"] = Number(v[501]), ["crits_dealt"] = Number(v[273]),
            ["potential_damage"] = Sum(428,429,430,431),
            ["received_damage"] = Sum(206,207,208,209,210,211,213,214,215,217,218,
                                      220,221,222,223,226,227,228,235,237,239,240,243,247),
            ["hits"] = carrier ? Sum(91,92,93,95,96,97) : Sum(68,69,70),
            ["planes_killed"] = new Row { ["total"] = Sum(478,479,480,481,482,483) }
        };
    }

    internal static string Payload(Replay.FileInfo file, Row report, Row raw)
    {
        Require(CanTry(file.Build), "unsupported build");
        var meta = (Row)report["metadata"];
        bool newer = file.Build != Baseline.ToString();
        Require(Replay.Clean(raw["arenaUniqueID"]) == file.Arena &&
                Replay.Clean(raw["accountDBID"]) == file.Account, "identity");
        var common = (object[])raw["commonList"];
        Require(common.Length == 18, "common layout");
        int winner = Number(common[3]);
        Require(winner <= 1, "winner");
        // On later builds require independent evidence from the replay controller.
        if (newer)
        {
            Require(meta.TryGetValue("version", out var version) && version is Row ver &&
                Replay.Clean(ver["build"]) == file.Build, "version mismatch");
            Require(meta.TryGetValue("battle_result", out var result) && result is Row outcome &&
                Number(outcome["team_id"]) == winner, "winner mismatch");
        }
        var players = Replay.Items(report["players"]).ToArray();
        var rows = (Row)raw["playersPublicInfo"];
        Require(players.Length == rows.Count && players.Length > 0, "roster");
        var used = new System.Collections.Generic.HashSet<string>();
        foreach (var player in players)
        {
            string id = Replay.Clean(player["db_id"]);
            Require(used.Add(id) && rows.ContainsKey(id), "player");
            var v = (object[])rows[id];
            Require(v.Length == 550 && Replay.Clean(v[1]) == Replay.Clean(player["name"]) &&
                    Replay.Clean(v[3]) == Replay.Clean(player["clan"]) &&
                    Number(v[6]) == Number(player["team_id"]) &&
                    Replay.Clean(v[7]) == Replay.Clean(player["ship_id"]), "player layout");
            var stats = Statistics(v, (string)player["ship_class"] == "AirCarrier");
            if (newer)
            {
                Require(Number(v[6]) <= 1 && Number(stats["kills"]) < players.Length, "invalid counters");
                Require(stats["raw_xp"] != null || true.Equals(player["is_bot"]), "missing XP");
                Require(Equals(v[87], v[275]) && Equals(v[88], v[276]), "effect mismatch");
            }
            player["server_results"] = stats;
        }
        var self = players.Single(p => true.Equals(p["is_self"]));
        if (newer)
        {
            var controller = (Row)meta["battle_result"];
            Require(Replay.Clean(controller["type"]) == (Number(self["team_id"]) == winner ? "Win" : "Loss"), "result mismatch");
        }
        meta["results_battle_result"] = new Row {
            ["type"] = Number(self["team_id"]) == winner ? "Win" : "Loss", ["team_id"] = winner
        };
        return Replay.Payload(file, report);
    }
}
