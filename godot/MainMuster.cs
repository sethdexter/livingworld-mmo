using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// Going out against trolls: what people say about it, the coin that is put up, and going along. The rules are in RealmMuster.
public partial class RealmMain
{
    static string Hours(int h) => $"{h}:00";

    bool MusterPage(List<TownRow> rows, out string title, out string note)
    {
        title = note = ""; if (_realm.PlaceAt(MyPoint) is not { } s) return false; var me = _self!; title = $"Trolls near {s.Name}"; note = "Nobody is sent. People go when the coin and what they fear outweigh the risk. Each gets what they asked for, and all who were there share what is over and what they find in a camp." + Word(s, me);
        foreach (var (clan, road, _, at) in _realm.Threats(s.Id))
        {
            var m = _realm.MusterFor(s.Id, clan, road); var c = _realm.Clans[clan]; string key = $"{clan}:{(road ? 1 : 0)}", what = $"{(road ? $"{c.Name}'s trolls are watching a road" : $"{c.Name}'s camp")}, {Map.Distance(at, s.Centre) / 1000:0.0} km off.";
            if (m == null) { rows.Add(new(what, ($"folk:callout:{key}:0", "Ask who would go", true), ($"folk:callout:{key}:500", "Put up 500", me.Coins >= 500))); continue; }
            long mine = m.Gifts.Where(g => g.Who == me).Sum(g => g.Coins); bool going = m.With.Contains(me); var row = new List<(string, string, bool)>();
            string state = m.Out >= 0 ? $"{m.Party.Count} {(m.Party.Count == 1 ? "goes" : "go")} {(m.Out > _realm.Day - 1 ? "in the morning" : "today")}. They mean to be there at {Hours(m.Hour)}."
                : m.Asks < 0 ? $"It wants about {m.Wants} people, and there are not that many here who would go for any money." : m.Asks == 0 ? "Enough people would go for nothing, to be rid of them." : $"{(m.Willing == 0 ? "Nobody" : m.Willing)} would go for that. It wants about {m.Wants}, and they would come for [color=#e3a857]{m.Asks:N0}[/color] in all.";
            if (m.Out < 0) { long lacks = Math.Max(0, m.Asks - m.Purse); if (lacks > 0) row.Add(($"folk:callout:{key}:{lacks}", $"Put up the {lacks:N0} it lacks", me.Coins >= lacks)); row.Add(($"folk:callout:{key}:500", "Put up 500", me.Coins >= 500)); if (mine > 0) row.Add(($"folk:takeback:{key}", $"Take back your {mine:N0}", true)); }
            row.Add(($"folk:goalong:{key}", going ? _realm.OnTheRoad(m) ? "Stay behind and break your word" : "Stay behind after all" : "Go with them", true));
            rows.Add(new($"{what} There are said to be {_realm.SaidToBe(m)} of them. [color=#e3a857]{m.Purse:N0}[/color] coins lie ready. {state}{(going ? " You have said you will be there." : "")}", row.ToArray()));
        }
        if (rows.Count == 0) rows.Add(new("Nobody has seen any trolls within a day's walk."));
        return true;
    }
    /// <summary>What a button on that page does. Null if it is none of these.</summary>
    string? MusterDo(string what, Func<int, int> N, Point at)
    {
        if (what is not ("callout" or "takeback" or "goalong")) return null; var me = _self!; if (_realm.PlaceAt(at) is not { } s) return ""; var m = _realm.MusterFor(s.Id, N(2), N(3) == 1);
        switch (what)
        {
            case "callout": return _realm.CallOut(me, at, N(2), N(3) == 1, N(4)) == null ? "Nobody will hear of it." : N(4) > 0 ? $"{N(4):N0} coins are put up. People will sleep on it." : "The word goes round.";
            case "takeback": return m != null && _realm.TakeBack(me, m) ? "You have your coin back." : "It is too late for that.";
            default: if (m == null) return "It has come to nothing."; bool goes = !m.With.Contains(me), road = _realm.OnTheRoad(m); _realm.GoAlong(me, m, goes);
                return goes ? _realm.WordCounts(s, me) < 0.99 ? "They have not forgotten, and count on you for less than on another. The arrow shows the way on the day." : "They count on you. The arrow shows the way on the day." : road ? "They are on the road and were counting on you. It will be remembered." : "They will do without you.";
        }
    }

    /// <summary>What a place remembers of somebody's word, in a line for the page.</summary>
    string Word(Settlement s, Settler me)
    {
        int kept = _realm.WordKept(s, me), broke = _realm.WordBroken(s, me); if (broke == 0) return "";
        return $" {s.Name} remembers that you said you would be there and stayed away {(broke == 1 ? "once" : $"{broke} times")}{(kept > 0 ? $", and came {(kept == 1 ? "once" : $"{kept} times")}" : "")}. Your word counts for {_realm.WordCounts(s, me):P0} of a hand here.";
    }

    double _stoodAt = -9;
    /// <summary>Tells the land where the player stands, for whoever counts on them.</summary>
    void GoesWith()
    {
        if (!_afoot || _self is not { } me || _realm.Musters.Count == 0) return; if (_time >= _stoodAt + 0.5) { var here = MyPoint; if (Ask(() => _realm.Stands(me, here), wait: false)) _stoodAt = _time; }
    }
    /// <summary>Shows the way to a fight they have said they would be at.</summary>
    void PointToFight()
    {
        if (_self is not { } me || _toLand != null || _realm.Musters.FirstOrDefault(m => m.With.Contains(me) && m.Out >= 0) is not { } go) return;
        var fight = _realm.Clans[go.Clan] is { } c && go.Road ? c.Lurk?.At : _realm.Clans[go.Clan].Camp; if (fight is not { } at) return; var to = Main.V(at) - _me.Feet; to.Y = 0; float yaw = _rig.Yaw, far = to.Length();
        _hud.SetWay($"{(far < 1000 ? $"{far:0} m" : $"{far / 1000:0.0} km")}  ·  the trolls, at {Hours(go.Hour)}", Mathf.Atan2(to.X * Mathf.Cos(yaw) - to.Z * Mathf.Sin(yaw), -to.X * Mathf.Sin(yaw) - to.Z * Mathf.Cos(yaw)));
    }
}
