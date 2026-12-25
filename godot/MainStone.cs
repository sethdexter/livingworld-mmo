using LivingWorld.Sim;
using System.Collections.Generic;
namespace LivingWorld.View;

// Rough stone into dressed blocks for building: by the player's own hand, or a neighbour's for pay. The rules are in RealmBuilt.
public partial class RealmMain
{
    void StoneRows(List<TownRow> rows)
    {
        var me = _self!; GroundRows(rows, me); WearRows(rows, me, false); WayRows(rows, me); int rough = me.Has(Stuff.Stone); if (rough < 1) return; bool tool = me.Has(Ware.Tool) > 0; double left = me.DayLeft(_realm.Day);
        rows.Add(new($"You carry {rough} rough stone. Dressed into blocks it builds walls and chimneys (B). {(tool ? "A whole day dresses about ten." : "[color=#998c75]You need a tool for that.[/color]")}", ("folk:dress", "Dress stone for a while", tool && left >= 0.01)));
        if (_realm.DressingOffer(me, MyPoint) is { } o) { var p = _realm.Souls[o.Who]; rows.Add(new($"{p.Name} would leave other work today and dress {o.Blocks} of them for [color=#e3a857]{o.Price:N0}[/color].", ("folk:havedressed", "Have it done", me.Coins >= o.Price))); }
    }
    /// <summary>What the ground under the player's own building costs, and what it would cost where they stand.</summary>
    void GroundRows(List<TownRow> rows, Settler me)
    {
        if (_realm.SteadOf(me) is { } st && (st.Rent > 0 || st.Owes >= 1))
            rows.Add(new($"What you have built stands on {st.Cells.Count} squares. {(st.Rent > 0 ? $"The village wants [color=#e3a857]{(st.Rent < 10 ? $"{st.Rent:0.#}" : $"{st.Rent:N0}")}[/color] a day for the ground, since whoever would have built there now walks further." : "No village wants anything for the ground.")}{(st.Owes >= 1 ? $" You owe [color=#c9a227]{st.Owes:N0}[/color]." : "")}{(st.Word.Length > 0 ? $"\n[color=#c9a227]{st.Word}[/color]" : "")}"));
        double here = _realm.GroundRent(MyPoint) * 10; if (here > 0) rows.Add(new($"[color=#998c75]Building here would cost about {(here < 10 ? $"{here:0.#}" : $"{here:N0}")} a day in ground rent for every ten squares. Beyond the last house ground is free.[/color]"));
    }
    /// <summary>How the timber of what they built is weathering, and a button to see to it where they stand on it. At the head of the page once something wants doing, with the rest about the ground otherwise.</summary>
    void WearRows(List<TownRow> rows, Settler me, bool first)
    {
        if (first && me.HomeFellOn >= 0 && _realm.Day - me.HomeFellOn < 30) rows.Add(new($"[color=#c9a227]What you built has fallen in{(_realm.Day == me.HomeFellOn ? " today" : $", {_realm.Day - me.HomeFellOn} {(_realm.Day - me.HomeFellOn == 1 ? "day" : "days")} ago")}. Nobody had set a plank in it for years. What was still sound of it lies where it stood.[/color]"));
        if (first && me.BrokeOn >= 0 && _realm.Day - me.BrokeOn < 30) rows.Add(new($"[color=#c9a227]{(me.BrokeWithHome == 1 ? "A bed, hearth or bar of yours" : $"{me.BrokeWithHome} of your beds, hearths and bars")} came down with what {(me.BrokeWithHome == 1 ? "it" : "they")} stood in{(_realm.Day == me.BrokeOn ? " today" : $", {_realm.Day - me.BrokeOn} {(_realm.Day - me.BrokeOn == 1 ? "day" : "days")} ago")}. What breaking {(me.BrokeWithHome == 1 ? "it" : "them")} up gives lies there, yours to pick up until somebody else finds it. A chest stays where it stood, in the open.[/color]"));
        if (first && _realm.SpillAt(MyPoint, 3) is { } lies && (lies.Of == me || lies.Free)) rows.Add(new($"On the ground here lies {(lies.Of == me ? "what is yours" : "what nobody has a claim to")}: {_realm.WhatLies(lies)}.", ("folk:takeup", "Take it up", true)));
        if (first && _realm.RuinBy(MyPoint) is { } ruin)
        {
            int asks = _realm.OldTimberAsks(ruin), stand = ruin.Standing().Count; string? no = _realm.WhyNotTakeTimber(me, MyPoint);
            rows.Add(new($"A ruin: {stand} {(stand == 1 ? "piece" : "pieces")} of it still {(stand == 1 ? "stands" : "stand")}, and nobody has made a home of it. Its timber can be taken apart from the top, seven planks in ten still sound. {(asks > 0 ? $"The village asks [color=#e3a857]{asks}[/color] a plank." : "Nobody lives here to ask anything for it.")}{(no is { Length: > 0 } ? $"\n[color=#998c75]{no}[/color]" : "")}", ("folk:taketimber", "Take timber from it", no == null)));
        }
        if (_realm.SteadOf(me) is not { Timber: > 0 } st) return; double leaks = _realm.Leaks(me); int worn = (int)System.Math.Floor(st.Worn); string? why = _realm.WhyNotPatch(me, MyPoint); if (first != worn >= 1) return;
        string roof = leaks > 0.66 ? "[color=#c9a227]The roof lets the weather in nearly as if there were none.[/color]" : leaks > 0.2 ? "[color=#c9a227]The roof has begun to let the weather in: a winter night under it takes more wood.[/color]" : leaks > 0 ? "The roof is no longer quite tight." : "The roof is tight.";
        double years = (_realm.DaysToFallIn(me) ?? 0) / World.DaysPerYear; string falls = worn < 1 ? "" : years < 1 ? " [color=#d08770]Left as it is, it falls in within the year.[/color]" : $" Left as it is, it falls in in about {years:0} {(years < 1.5 ? "year" : "years")}.";
        string says = $"There are {st.Timber} planks in what you have built. Weather spoils about {st.Timber * 0.04:0.#} of them a year. {(worn < 1 ? "Nothing wants a plank yet." : $"[color=#e3a857]{worn}[/color] {(worn == 1 ? "wants" : "want")} making good.")} {roof}{falls}";
        if (worn >= 1) rows.Add(new($"{says}{(why != null ? $"\n[color=#998c75]{why}[/color]" : "")}", ("folk:patch", $"Set sound planks ({System.Math.Min(worn, me.Has(Ware.Plank))} of {worn})", why == null))); else rows.Add(new(says));
        if (_realm.PatchOffer(me, MyPoint) is { } o) { var p = _realm.Souls[o.Who]; rows.Add(new($"{p.Name} would leave other work today and set {o.Planks} of your planks for [color=#e3a857]{o.Price:N0}[/color].", ("folk:havepatched", "Have it done", me.Coins >= o.Price))); }
        else if (worn >= 1 && _realm.PlanksBy(me, MyPoint) < 1) rows.Add(new("[color=#998c75]With planks in your pack, or in a chest of yours a few steps off, somebody from the village might do it for pay.[/color]"));
    }
    /// <summary>The households what they built is in the way of: what each says, and a button to make it good.</summary>
    void WayRows(List<TownRow> rows, Settler me)
    {
        if (_realm.SteadOf(me) is not { } st) return; int down = _realm.PulledDown(me).Count;
        if (down > 0) rows.Add(new($"[color=#c9a227]{down} {(down == 1 ? "square" : "squares")} of what you built {(down == 1 ? "has" : "have")} been pulled down by people it stood in the way of.[/color]"));
        foreach (var h in st.Hinders)
        {
            var f = _realm.Families[h.Family]; string name = $"The {_realm.NameOf(f)} family of {_realm.Places[h.Place].Name}"; long owed = (long)System.Math.Ceiling(h.Owed);
            string says = h.Shut ? $"{name} cannot get out for what you have built." : h.Extra >= Realm.FeltFurther ? $"{name} walk [color=#e3a857]{h.Extra:N0} m[/color] further to the well round what you have built. That costs them {(h.ADay < 10 ? $"{h.ADay:0.#}" : $"{h.ADay:N0}")} a day in work not done.{(h.Told ? " They have told the village and will not deal with you." : " They ask you to take it away or pay for the trouble.")}" : $"{name} are still owed for the way you blocked{(h.Pulled > 0 ? $" and for pulling down {h.Pulled} {(h.Pulled == 1 ? "square" : "squares")} of it" : "")}.{(h.Told ? " They will not deal with you until it is paid." : "")}";
            rows.Add(owed >= 1 ? new(says, ($"folk:makegood:{h.Family}", $"Pay them {owed:N0}", me.Coins > 0)) : new(says));
        }
    }
    /// <summary>A spell at the ruin where they stand, and the screen shows at once what came down.</summary>
    string TookTimber(Point at)
    {
        var t = _realm.TakeTimber(_self!, at); if (t.Down == 0) return _realm.WhyNotTakeTimber(_self!, at) is { Length: > 0 } why ? why : "Nothing came of it.";
        if (_frames.HomesNow(_frame)) _houses.Take(_frame);
        return t.Planks > 0 ? $"You take {t.Planks} sound {(t.Planks == 1 ? "plank" : "planks")} out of the ruin{(t.Paid > 0 ? $" and pay the village {t.Paid:N0}" : "")}." : "You bring down what stood on top. There was no sound timber in it.";
    }
    /// <summary>What a button for that does. Null if it is none of these.</summary>
    string? StoneDo(string what, System.Func<int, int> num, Point at) => what switch
    {
        "takeup" => _realm.SpillAt(at, 3) is { } s && (s.Of == _self || s.Free) && _realm.PickUp(_self!, s) is { What.Length: > 0 } got ? $"You take up {got.What}." : "There is nothing here that you can carry.",
        "makegood" => _realm.MakeGood(_self!, num(2)) is > 0 and var paid ? $"You pay them {paid:N0}." : "You have nothing to pay them with.",
        "dress" => _realm.DressStone(_self!).Say,
        "taketimber" => TookTimber(at),
        "patch" => _realm.PatchUp(_self!, at) is > 0 and var set ? $"You set {set} sound {(set == 1 ? "plank" : "planks")} where the old had gone soft." : _realm.WhyNotPatch(_self!, at) ?? "Nothing came of it.",
        "havepatched" => _realm.HavePatched(_self!, at) is > 0 and var done ? $"They come over with their tools. {done} sound {(done == 1 ? "plank is" : "planks are")} set by evening." : "Nobody has the time for it today.",
        "havedressed" => _realm.HaveDressed(_self!, at) is > 0 and var n ? $"They sit down to it. You have {n} more blocks." : "Nobody has the time for it today.",
        _ => null
    };
}
