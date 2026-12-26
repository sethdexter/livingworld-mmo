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
    /// <summary>An hour of the day to the quarter, as people say when they mean to leave.</summary>
    static string About(double h) => $"{(int)h}:{(int)(h * 4) % 4 * 15:00}";

    bool MusterPage(List<TownRow> rows, out string title, out string note)
    {
        title = note = ""; if (_realm.PlaceAt(MyPoint) is not { } s) return false; var me = _self!; title = $"Trolls near {s.Name}"; note = "Nobody is sent. People go when the coin and what they fear outweigh the risk. Each gets what they asked for, and all who were there share what is over and what they find in a camp." + Word(s, me);
        if (_realm.RaidOn(s.Id) is { } on) rows.Add(new(Onset(s, on, me)));
        foreach (var (clan, road, _, at) in _realm.Threats(s.Id))
        {
            var m = _realm.MusterFor(s.Id, clan, road); var c = _realm.Clans[clan]; string key = $"{clan}:{(road ? 1 : 0)}", what = $"{(road ? $"{c.Name}'s trolls are watching a road" : $"{c.Name}'s camp")}, {Map.Distance(at, s.Centre) / 1000:0.0} km off.";
            if (m == null) { rows.Add(new(what)); continue; }
            bool going = m.With.Contains(me); var row = new List<(string, string, bool)>();
            string state = m.Out >= 0 ? $"{m.Party.Count} {(m.Party.Count == 1 ? "goes" : "go")} {(m.Out > _realm.Day - 1 ? "in the morning" : "today")}. They set out from here about {About(_realm.LeavesAt(m))} and mean to be there at {Hours(m.Hour)}."
                : m.Asks < 0 ? $"It wants about {m.Wants} people, and there are not that many here who would go for any money." : m.Asks == 0 ? "Enough people would go for nothing, to be rid of them." : $"{(m.Willing == 0 ? "Nobody" : m.Willing)} would go for that. It wants about {m.Wants}, and they would come for [color=#e3a857]{m.Asks:N0}[/color] in all.";
            if (going) row.Add(($"folk:goalong:{key}", _realm.OnTheRoad(m) ? "Stay behind and break your word" : "Stay behind after all", true));
            rows.Add(new($"{what} There are said to be {_realm.SaidToBe(m)} of them. [color=#e3a857]{m.Purse:N0}[/color] coins lie ready. {state}{(going ? " You have said you will be there." : "")}", row.ToArray()));
        }
        if (rows.Count == 0) rows.Add(new("Nobody has seen any trolls within a day's walk."));
        return true;
    }
    /// <summary>What a button on that page does. Null if it is none of these.</summary>
    string? MusterDo(string what, Func<int, int> N, Point at)
    {
        // Putting up coin, taking it back and giving one's word are agreed to in the trade box. Only going back on it is left here.
        if (what != "goalong") return null; var me = _self!; if (_realm.PlaceAt(at) is not { } s) return ""; var m = _realm.MusterFor(s.Id, N(2), N(3) == 1);
        if (m == null) return "It has come to nothing."; if (!m.With.Contains(me)) return ""; bool road = _realm.OnTheRoad(m); _realm.GoAlong(me, m, false);
        return road ? "They are on the road and were counting on you. It will be remembered." : "They will do without you.";
    }

    /// <summary>What a place remembers of somebody's word, in a line for the page.</summary>
    string Word(Settlement s, Settler me)
    {
        int kept = _realm.WordKept(s, me), broke = _realm.WordBroken(s, me); if (broke == 0) return "";
        return $" {s.Name} knows that you said you would be there and stayed away {(broke == 1 ? "once" : $"{broke} times")}{(kept > 0 ? $", and came {(kept == 1 ? "once" : $"{kept} times")}" : "")}. Your word counts for {_realm.WordCounts(s, me):P0} of a hand here.";
    }

    /// <summary>What a place knows on the morning trolls are coming for it, and what it means to do.</summary>
    string Onset(Settlement s, Realm.Onset on, Settler me)
    {
        string they = $"[color=#e0744a]{on.Trolls} trolls of {_realm.Clans[on.Clan].Name} are coming for {s.Name}[/color] and will be here {Realm.ByWhen(on.Hour)}.";
        string we = on.Stand > 0 ? $"{on.Stand} of {s.Name} stand against them." : on.TurnedOut == 0 ? "Nobody has turned out. People will keep out of their way." : $"{on.TurnedOut} have turned out, and reckon they would be the first to give way. As it is nobody stands: people will keep out of their way.";
        return $"{they} {we}{(_realm.StandsWith(me, s.Id) ? " You have said you will stand with them." : "")}";
    }

    double _alarmAt = -9; int _alarmed = -1;
    /// <summary>The bell: whoever is in a place on the day trolls come for it hears of it once, and again if what the place means to do changes.</summary>
    void Alarmed()
    {
        if (!_afoot || _self is not { } me || _time < _alarmAt + 1) return; _alarmAt = _time; if (!_realm.RaidsAfoot || _realm.PlaceAt(MyPoint, 250) is not { } s || _realm.RaidOn(s.Id) is not { } on) return;
        int key = (_frame.Day * 1000 + s.Id) * 2 + (on.Stand > 0 ? 1 : 0); if (key == _alarmed) return; _alarmed = key; _sounds.Play(Noise.Bell, 0.8f);
        _hud.Flash($"The bell rings. {System.Text.RegularExpressions.Regex.Replace(Onset(s, on, me), @"\[/?color[^\]]*\]", "")}{(on.Stand == 0 && on.TurnedOut > 0 && !_realm.StandsWith(me, s.Id) ? " Ask in the village what people mean to do." : "")}");
    }

    double _stoodAt = -9;
    /// <summary>Tells the land where the player stands, for whoever counts on them.</summary>
    void GoesWith()
    {
        if (!_afoot || _self is not { } me || _realm.Musters.Count == 0 && !_realm.RaidsAfoot) return; if (_time >= _stoodAt + 0.5) { var here = MyPoint; if (Ask(() => _realm.Stands(me, here), wait: false)) _stoodAt = _time; }
    }
    (Muster Go, int Out, double At) _leaves; int _earlyOn = -1;
    /// <summary>When those who go on a march leave the village. The walk is found once for each day they mean to go.</summary>
    double Leaves(Muster go) { if (_leaves.Go != go || _leaves.Out != go.Out) { double at = -1; Ask(() => at = _realm.LeavesAt(go), wait: true); _leaves = (go, go.Out, at); } return _leaves.At; }
    /// <summary>
    /// Shows the way to a fight they have said they would be at: to the village until the others set out, so that they go together, and to the
    /// trolls after. Whoever comes near the trolls before the others are there is told to keep off.
    /// </summary>
    void PointToFight()
    {
        if (_self is not { } me || _toLand != null || _realm.Musters.FirstOrDefault(m => m.With.Contains(me) && m.Out >= 0) is not { } go) return;
        var fight = _realm.Clans[go.Clan] is { } c && go.Road ? c.Lurk?.At : _realm.Clans[go.Clan].Camp; if (fight is not { } at) return; var s = _realm.Places[go.Place];
        bool today = _realm.OnTheRoad(go); double now = _frame.Hour + Part, leaves = Leaves(go); bool gone = today && now >= leaves; var goal = gone ? at : s.Centre;
        var to = Main.V(goal) - _me.Feet; to.Y = 0; float yaw = _rig.Yaw, far = to.Length(); string how = far < 1000 ? $"{far:0} m" : $"{far / 1000:0.0} km";
        string says = gone ? $"{how}  ·  the trolls, at {Hours(go.Hour)}. Keep with the others" : far < s.Streets.Reach + 60 ? today ? $"They set out from here about {About(leaves)}. Go with them" : "They go from here in the morning. Be here" : $"{how}  ·  {s.Name}: {(today ? $"they set out about {About(leaves)}" : "they go in the morning")}";
        _hud.SetWay(says, Mathf.Atan2(to.X * Mathf.Cos(yaw) - to.Z * Mathf.Sin(yaw), -to.X * Mathf.Sin(yaw) - to.Z * Mathf.Cos(yaw)));
        if (today && now < go.Hour - 0.3 && _earlyOn != _frame.Day && Map.Distance(MyPoint, at) < 350) { _earlyOn = _frame.Day; _hud.Flash($"The others are not here yet. They mean to be here at {Hours(go.Hour)}: keep off until they come."); }
    }
}
