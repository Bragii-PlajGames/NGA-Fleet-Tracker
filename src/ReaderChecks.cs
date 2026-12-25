using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Row = System.Collections.Generic.Dictionary<string,object>;

// Synthetic inputs only. No game installation, replay files or credentials.
internal static class ReaderChecks
{
    static readonly Replay.FileInfo file = new Replay.FileInfo {
        Build = "13699633", Arena = "101", Account = "10", Mode = "clan",
        Stamp = "2026-01-01T00:00:00", Played = new DateTime(2026,1,1)
    };

    static Row Player(int team)
    {
        return new Row {
            ["db_id"] = 10 + team, ["name"] = "Example" + team, ["clan"] = "",
            ["team_id"] = team, ["is_self"] = team == 0, ["is_bot"] = false,
            ["realm"] = "NA", ["ship_id"] = 42, ["ship_name"] = "Example ship",
            ["ship_class"] = team == 0 ? "Cruiser" : "AirCarrier",
            ["build"] = null, ["survived"] = true, ["time_lived_secs"] = 100,
            ["skill_info"] = new Row { ["skill_points"] = 10 }, ["consumables"] = null
        };
    }

    static object[] Stats(int team)
    {
        var v = Enumerable.Repeat<object>(0,550).ToArray();
        v[1] = "Example" + team; v[3] = ""; v[6] = team; v[7] = 42;
        v[68] = 11; v[70] = 3; v[91] = 5; v[96] = 4;
        v[415] = 333; v[438] = 45000; v[206] = 100; v[227] = 23;
        v[428] = 1200; v[430] = 300; v[478] = 4; v[482] = 2;
        return v;
    }

    static string Parse(Action<Row,object[]> alter)
    {
        var report = new Row {
            ["metadata"] = new Row { ["version"] = new Row { ["build"] = 14000000 },
                ["battle_result"] = new Row { ["type"] = "Win", ["team_id"] = 0 }, ["timestamp"] = file.Stamp, ["match_group"] = file.Mode,
                ["map"] = "Example", ["played_duration"] = 100 },
            ["players"] = new object[] {Player(0),Player(1)}
        };
        var common = new object[18]; common[3] = 0;
        var v = Stats(0);
        var raw = new Row { ["arenaUniqueID"] = file.Arena, ["accountDBID"] = file.Account,
            ["commonList"] = common, ["playersPublicInfo"] = new Row { ["10"] = v, ["11"] = Stats(1) } };
        alter(raw,v);
        return RawReader.Payload(file,report,raw);
    }

    static void Reject(Action<Row,object[]> alter)
    {
        try { Parse(alter); }
        catch (InvalidDataException) { return; }
        throw new Exception("Unexpected acceptance");
    }

    static void Main()
    {
        var payload = (Row)Replay.Json.DeserializeObject(Parse((r,v)=>{}));
        var players = Replay.Items(payload["players"]).ToArray();
        var a = players[0];
        if ((int)a["hits"] != 14 || (int)players[1]["hits"] != 9 || (int)a["planes"] != 6 ||
            (int)a["potential"] != 1500 || (int)a["taken"] != 123 || (int)a["xp"] != 333 ||
            (int)a["damage"] != 45000 || (int)payload["winner"] != 0) throw new Exception("Unexpected statistics");
        Reject((r,v)=>r["accountDBID"]="11");
        Reject((r,v)=>r["arenaUniqueID"]="102");
        Reject((r,v)=>r["commonList"]=new object[17]);
        Reject((r,v)=>v[7]=43);
        Reject((r,v)=>v[498]=1);
        Reject((r,v)=>v[438]=-1);
        Reject((r,v)=>v[415]=5.5m);
        file.Build = "14000000";
        if (Parse((r,v)=>{}).Length == 0) throw new Exception("Compatible update rejected");
        Reject((r,v)=>((object[])r["commonList"])[3]=1);
        Reject((r,v)=>v[275]=1);
        Reject((r,v)=>v[415]=0m);
        Reject((r,v)=>((Row)r["playersPublicInfo"])["10"]=new object[551]);
        Reject((r,v)=>file.Build="14000001");
        Reject((r,v)=>file.Build="13533378");
        Reject((r,v)=>file.Build="unknown");
        Console.WriteLine("Synthetic reader checks passed.");
    }
}
