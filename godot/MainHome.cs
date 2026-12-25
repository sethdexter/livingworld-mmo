using Godot;
using LivingWorld.Sim;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// A bed and a hearth on a floor of the player's own. The rules are in RealmHome.
public partial class RealmMain
{
    /// <summary>The bed or hearth the player stands at, or what one would take here.</summary>
    void HomeRows(List<TownRow> rows, Settler me)
    {
        var at = MyPoint; var bed = _realm.BedOf(me, at); var hearth = _realm.HearthOf(me, at);
        if (bed != null)
        {
            int need = _realm.LogsANight(bed), have = _realm.LogsInReach(bed); double walled = _realm.Walled(me, bed.At); bool fire = _realm.HearthBy(bed) != null;
            string room = walled > 0.99 ? "The room is walled in on every side." : walled >= 0.6 ? "Walls stand round it, with a way in." : walled > 0.2 ? "There is a wall or two by it, no more." : "Nothing stands round it.";
            rows.Add(new($"Your bed. Sleeping here costs you nothing, and mends you like any bed. {room} A winter night takes [color=#e3a857]{(need == 1 ? "one log" : $"{need} logs")}[/color] {(fire ? "on the hearth" : "on an open fire")}; you have {have} within reach.{(fire ? "" : " A hearth in the room would spare some.")}\n[color=#998c75]You sleep here when night finds you within {Realm.HomeWithin:0} m of it.{(me.Bed >= 0 ? " The bed you pay for stands empty those nights." : "")}[/color]{(me.SleptHomeOn >= _realm.Day - 1 && me.NightWord != "" ? $"\n[color=#c9a227]{me.NightWord}[/color]" : "")}", ("folk:bedbreak", "Take it apart", true)));
        }
        if (hearth != null) rows.Add(new($"Your hearth.{(hearth.LitOn >= _realm.Day - 1 ? " The ashes are still warm." : " It is cold.")} A fire in it keeps its heat in the room.", ("folk:hearthbreak", "Take it down", true)));
        if (bed != null || hearth != null || _realm.ChestOf(me, at) != null) return;
        string? noBed = _realm.WhyNoBed(me, at), noHearth = _realm.WhyNoHearth(me, at); if (noBed != null && noBed.StartsWith("A bed wants") || noBed == "Something stands here already.") return;
        rows.Add(new($"A bed on this floor: {Realm.PlanksForABed} planks, a length of cloth, a tool and a quarter of the day. A hearth: {Realm.BlocksForAHearth} dressed blocks and a plank.{(noBed != null ? $"\n[color=#998c75]{noBed}[/color]" : "")}{(noHearth != null ? $"\n[color=#998c75]{noHearth}[/color]" : "")}", ("folk:bedmake", "Make a bed", noBed == null), ("folk:hearthmake", "Lay a hearth", noHearth == null)));
    }
    /// <summary>What a button for that does. Null if it is none of these.</summary>
    string? HomeDo(string what, Point at)
    {
        var me = _self!;
        switch (what)
        {
            case "bedmake": return _realm.MakeBed(me, at) != null ? "It is made. Night will find you in it if you are near." : _realm.WhyNoBed(me, at) ?? "";
            case "bedbreak": return _realm.BreakUpBed(me, at) ? "You take it apart and keep the planks and the tick." : "";
            case "hearthmake": return _realm.MakeHearth(me, at) != null ? "The hearth is laid." : _realm.WhyNoHearth(me, at) ?? "";
            case "hearthbreak": return _realm.BreakUpHearth(me, at) ? "You take it down and keep the blocks." : "";
        }
        return null;
    }

    readonly Dictionary<string, KitBatch> _homeShown = new(); double _homeAt = -9;
    /// <summary>Beds and hearths stand where they were made.</summary>
    void DrawHome()
    {
        if (_time < _homeAt + 1) return; _homeAt = _time; List<(string, Point)>? all = null;
        Ask(() => all = _realm.OwnBeds.Select(b => ("bed", b.At)).Concat(_realm.Hearths.Select(h => ("fireplace_stone", h.At))).ToList(), wait: false); if (all == null || all.Count == 0 && _homeShown.Count == 0) return;
        foreach (var batch in _homeShown.Values) batch.Clear();
        foreach (var (name, at) in all)
        {
            if (!_homeShown.TryGetValue(name, out var batch)) { int piece = _houses.Kit.Pieces.FindIndex(p => p.Name == name); if (piece < 0) continue; _homeShown[name] = batch = new KitBatch(this, _houses.Kit.Pieces[piece].Mesh); }
            batch.Put(new Transform3D(Basis.Identity, Main.V(at)), 0.5f, 1, Kit.AllBuilt, 1);
        }
        foreach (var batch in _homeShown.Values) batch.Upload();
    }
}
