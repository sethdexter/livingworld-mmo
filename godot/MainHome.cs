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
        if (_realm.LetBedAt(me, at) is { } o)
            rows.Add(new($"A bed let by the night under somebody's roof at {_realm.Places[o.Hostel.Place].Name}: [color=#e3a857]{o.Price}[/color] coins, paid now, for tonight only. It mends you like any bed if night finds you within {Realm.HomeWithin:0} m of it.{(o.Why is { Length: > 0 } why ? $"\n[color=#998c75]{why}[/color]" : "")}", ("folk:lodge", "Speak to them", true)));
        CheerRows(rows, me, at);
        if (bed != null)
        {
            int need = _realm.LogsANight(bed), have = _realm.LogsInReach(bed); double walled = _realm.Walled(me, bed.At); bool fire = _realm.HearthBy(bed) != null;
            string room = walled > 0.99 ? "The room is walled in on every side." : walled >= 0.6 ? "Walls stand round it, with a way in." : walled > 0.2 ? "There is a wall or two by it, no more." : "Nothing stands round it.";
            if (_realm.RoofOver(me, bed.At) is { } roof) room = roof > 0.99 ? walled > 0.99 ? "The room is walled in on every side, under a roof." : walled >= 0.6 ? "Walls stand round it with a way in, under a roof." : "It is under a roof, with little wall round it." : roof > 0.01 ? "Part of the room is open to the sky: a whole roof would spare logs." : walled > 0.2 ? "Walls stand by it, but it is open to the sky: a roof would spare logs." : "Nothing stands round it or over it.";
            if (bed.Let) rows.Add(new($"A bed of yours, let to travellers. {room} A winter night takes [color=#e3a857]{(need == 1 ? "one log" : $"{need} logs")}[/color] {(fire ? "on the hearth" : "on an open fire")}.", ("folk:bedbreak", "Take it apart", true)));
            else rows.Add(new($"Your bed. Sleeping here costs you nothing, and mends you like any bed. {room} {(fire ? "In winter the hearth in the room keeps the frost off it for as long as the wood put in the hearth burns." : $"A winter night takes [color=#e3a857]{(need == 1 ? "one log" : $"{need} logs")}[/color] on an open fire; you have {have} within reach. A hearth in the room would burn a log twice as long.")}\n[color=#998c75]You sleep here when night finds you within {Realm.HomeWithin:0} m of it.{(me.Bed >= 0 ? " The bed you pay for stands empty those nights." : "")}[/color]{(me.SleptHomeOn >= _realm.Day - 1 && me.NightWord != "" ? $"\n[color=#c9a227]{me.NightWord}[/color]" : "")}", ("folk:bedbreak", "Take it apart", true)));
        }
        if (bed != null) GuestRows(rows, me, bed);
        if (hearth != null) { double hour = _frame.Hour + _hourPart; string? why = _realm.WhyNotFeed(me, hearth, hour); rows.Add(new($"{_realm.HearthSays(hearth, hour)}\nYou carry {me.Has(Ware.Log)} logs.", ("folk:hearthfeed:1", "Put a log in", why == null), ($"folk:hearthfeed:{Realm.HearthHolds}", "Put in all it holds", why == null && me.Has(Ware.Log) > 1))); }
        if (hearth != null) rows.Add(new("Your hearth. A fire in it keeps its heat in the room.", ("folk:hearthbreak", "Take it down", true)));
        var bar = _realm.BarOf(me, at); if (bar != null) BarRows(rows, me, bar, bed != null);
        DoorRows(rows, me, at);
        if (bed != null || hearth != null || bar != null || _realm.ChestOf(me, at) != null) return;
        string? noBed = _realm.WhyNoBed(me, at), noHearth = _realm.WhyNoHearth(me, at); if (noBed != null && noBed.StartsWith("A bed wants") || noBed == "Something stands here already.") return;
        rows.Add(new($"A bed on this floor: {Realm.PlanksForABed} planks, a length of cloth, a tool and a quarter of the day. A hearth: {Realm.BlocksForAHearth} dressed blocks and a plank.{(noBed != null ? $"\n[color=#998c75]{noBed}[/color]" : "")}{(noHearth != null ? $"\n[color=#998c75]{noHearth}[/color]" : "")}", ("folk:bedmake", "Make a bed", noBed == null), ("folk:hearthmake", "Lay a hearth", noHearth == null)));
        string? noBar = _realm.WhyNoBar(me, at); if (noBar == null || !noBar.StartsWith("People go")) rows.Add(new($"A bar on this floor, to serve cheer over out of your ale: {Realm.PlanksForABar} planks, {Realm.PotsForABar} pots, a tool and {Realm.BarDays:0} days of work.{(noBar != null ? $"\n[color=#998c75]{noBar}[/color]" : "")}", ("folk:barmake", "Build a bar", noBar == null)));
    }
    /// <summary>An evening's cheer to be had where the player stands, at somebody's bar or a village innkeeper's, and how much they feel the want of it.</summary>
    void CheerRows(List<TownRow> rows, Settler me, Point at)
    {
        string want = me.CheerDue >= Realm.CheerDueAtMost - 0.01 ? "It is long since you had an evening among people, and your work goes a tenth heavier for it." : me.CheerDue > 1 ? $"You feel the want of an evening among people; your work goes {(1 - Realm.Heart(me)) * 100:0.#} parts in a hundred heavier for it." : "You do not feel the want of it yet.";
        if (_realm.CheerAt(me, at) is { } o)
        {
            string where = o.Hostel is { } h ? $"Cheer is served over a bar under somebody's roof at {_realm.Places[h.Place].Name}" : $"The {_realm.NameOf(_realm.Families[o.Family])} family keep an inn here";
            // An evening at a villager's inn is agreed with them, in the trade box. Over a bar somebody keeps it is had as before.
            rows.Add(o.Bar != null ? new($"{where}: an evening's cheer for [color=#e3a857]{o.Price}[/color] coins. {want}{(o.Why is { Length: > 0 } why ? $"\n[color=#998c75]{why}[/color]" : "")}", ("folk:evening", "Speak to them", true))
                : new($"{where}, and an evening among people is [color=#e3a857]{o.Price}[/color] coins. Speak to them, or knock. {want}"));
        }
        else if (me.CheerDue > 1) rows.Add(new($"[color=#998c75]{want} An inn, or a bar somebody keeps, would mend that.[/color]"));
    }
    /// <summary>The door the player stands at: their own with its lock and mending, or somebody else's.</summary>
    void DoorRows(List<TownRow> rows, Settler me, Point at)
    {
        if (_realm.DoorOf(me, at) is { } d)
        {
            string said = d.WordOn >= _realm.Day - 2 && d.Word != "" ? $"\n[color=#c9735a]{d.Word}[/color]" : "";
            if (d.Broken) { string? why = _realm.WhyNotMend(me, at); rows.Add(new($"Your door, broken in. The doorway stands open to weather and to anybody until it is mended: {Realm.PlanksToMendADoor} plank, a tool and a quarter of the day. A lock it had is gone.{(why != null ? $"\n[color=#998c75]{why}[/color]" : "")}{said}", ("folk:doormend", "Mend it", why == null))); }
            else if (d.Locked) rows.Add(new($"Your door, with a lock on it. Shut, it is a wall to the weather and to the neighbours. {(_realm.OpenHouse(d) ? "While somebody keeps the house it opens to whoever comes for a bed or an evening's cheer; what you would keep from them wants a lock of its own." : "It opens to you, and to a guest who has paid for a bed behind it. Nobody else gets to what lies behind it without a tool to force the lock.")}{said}"));
            else rows.Add(_realm.DoorLockOffer(me, at) is { } o ? new($"Your door. Shut, it is a wall to the weather and to the neighbours, but anybody may lift the latch. {_realm.Souls[o.Who].Name} the smith would put a lock on it for [color=#e3a857]{o.Price:N0}[/color], out of a tool's worth of iron.{said}", ("folk:crafts", "Speak to them", true))
                : new($"Your door. Shut, it is a wall to the weather and to the neighbours, but anybody may lift the latch. [color=#998c75]No smith near has iron to spare for a lock.[/color]{said}"));
        }
        else if (_realm.DoorAt(at) is { } x)
            rows.Add(new($"Somebody's door{(x.Door.Broken ? ", broken in." : x.Door.Locked ? _realm.OpensTo(x.Door, me) ? (_realm.OpenHouse(x.Door) ? ", with a lock on it. The house is open, and somebody lets you in." : ", locked. It opens to you: you have a bed here tonight.") : ", locked. What is behind it takes a tool to get at." : ". The latch lifts.")}{(x.Door.Broken ? "" : " With a tool and a quarter of the day it could be broken in.")}", ("folk:doorbreak", "Break it in", !x.Door.Broken && me.Has(Ware.Tool) >= 1)));
    }
    /// <summary>The bar the player stands at: building it, serving cheer over it, its price, the ale laid by.</summary>
    void BarRows(List<TownRow> rows, Settler me, Bar bar, bool boxShown)
    {
        var at = MyPoint;
        if (!bar.Ready) { rows.Add(new($"Your bar, not finished: {bar.Done:0.#} of {Realm.BarDays:0} days of work are in it.", ("folk:barwork", "Work on it", me.DayLeft(_realm.Day) > 0.05), ("folk:barbreak", "Take it down", true))); return; }
        var h = _realm.HostelAt(me, at); int ale = _realm.AleBy(bar); var place = _realm.PlaceAt(bar.At); int goes = place != null ? _realm.CheerGoesFor(place) : 0; var asked = place != null ? _realm.CheerAsked(place) : new List<int>();
        string inns = asked.Count == 0 ? $"it goes for about {goes} at {place?.Name}" : asked.Count == 1 ? $"the inn round here asks {asked[0]}" : asked[0] == asked[^1] ? $"the {asked.Count} inns round here ask {asked[0]}" : $"the {asked.Count} inns round here ask {asked[0]} to {asked[^1]}";
        string laid = ale > 0 ? $"{ale} ale laid by, enough for {System.Math.Floor(ale / Realm.AleInCheer):0} evenings." : "[color=#d08770]No ale is laid by. It is drawn from a chest of yours within a few steps of the bar.[/color]";
        if (!bar.Serves || h == null) { rows.Add(new($"Your bar stands ready. An evening's cheer goes for about [color=#e3a857]{goes}[/color] {(place != null ? $"at {place.Name}" : "here")}, and takes {Realm.AleInCheer:0.##} of an ale. {laid}", ("folk:barserve:1", "Serve cheer", place != null), ("folk:barbreak", "Take it down", true))); return; }
        bool door = _realm.DoorKept(h); string who = h.Host >= 0 ? $"{_realm.Souls[h.Host].Name} serves for {h.Wage} a day out of the box." : door ? "You serve yourself while you are about." : "[color=#d08770]Nobody serves while you are away.[/color]";
        rows.Add(new($"Cheer is served over your bar at [color=#e3a857]{h.CheerAsks}[/color] an evening; {inns}, and people sit down in the cheapest house they look in at. {laid} {who}\n{h.Served:0.#} evenings served so far{(h.ServedLast > 0.05 ? $", {h.ServedLast:0.#} yesterday" : "")}.{(boxShown ? "" : $" In the box: [color=#e3a857]{h.Till:N0}[/color] coins.")}{(h.Word != "" && h.WordOn >= _realm.Day - 3 ? $"\n[color=#c9a227]{h.Word}[/color]" : "")}",
            ("folk:cheerprice:-1", "Ask less", h.CheerAsks > 1), ("folk:cheerprice:1", "Ask more", true), ("folk:barserve:0", "Stop serving", true)));
        if (!boxShown) rows.Add(h.Host >= 0 ? new("[color=#998c75]With too little in the box for their day they go home.[/color]", ("folk:bedbox:-1", "Empty the box", h.Till > 0), ("folk:bedbox:1", "Put 100 in", me.Coins >= 100), ("folk:bedhost:0", "Send them home", true))
            : new($"Somebody of {place?.Name} would serve for about [color=#e3a857]{_realm.HostAsks(h)}[/color] a day while you are away.", ("folk:bedbox:-1", "Empty the box", h.Till > 0), ("folk:bedbox:1", "Put 100 in", me.Coins >= 100), ("folk:hands", "Ask who would", true)));
    }
    /// <summary>Letting the bed the player stands at to travellers: its price, who opens the door, the box.</summary>
    void GuestRows(List<TownRow> rows, Settler me, Berth bed)
    {
        var at = MyPoint; var h = _realm.HostelAt(me, at);
        if (!bed.Let)
        {
            string? why = _realm.WhyNotLet(me, at); int goes = _realm.PlaceAt(bed.At) is { } s ? _realm.GoesFor(s) : 0;
            rows.Add(new($"You keep this bed for yourself. Let to travellers it would stand with every other bed in the village{(why == null ? $", where a night goes for about [color=#e3a857]{goes}[/color]" : "")}; you would sleep in another.{(why != null ? $"\n[color=#998c75]{why}[/color]" : "")}", ("folk:bedlet:1", "Let it to travellers", why == null)));
            if (h == null) return;
        }
        if (h == null) return; var place = _realm.Places[h.Place]; int let = _realm.BedsLet(h), fit = _realm.BedsFit(h), usual = _realm.GoesFor(place); bool door = _realm.DoorKept(h);
        string who = h.Host >= 0 ? $"{_realm.Souls[h.Host].Name} keeps the house for {h.Wage} a day out of the box." : door ? "You open the door yourself while you are about." : "[color=#d08770]Nobody opens the door while you are away.[/color]";
        double part = bed.Let ? _realm.Shelters(bed) : 1; string shelter = part >= 0.995 ? "" : part < 0.05 ? " [color=#d08770]With nothing round or over it this bed is no lodging to a traveller: they can lie under the sky for nothing.[/color]" : $" [color=#d08770]To a traveller this bed is {part:P0} of a night's lodging: {(_realm.RoofOver(me, bed.At) is < 0.99 ? "the room is open to the sky" : _realm.Leaks(me) > 0 ? "the roof lets the weather in" : "the room stands open")}. They pay for as much.[/color]";
        string warm = _realm.Season == 3 && fit < let ? $" [color=#d08770]Only {fit} can be kept warm tonight: a guest's fire wants its logs in a chest by the bed.[/color]" : "";
        rows.Add(new($"{(bed.Let ? "This bed is let. " : "")}{(let == 1 ? "One bed" : $"{let} beds")} of yours at {place.Name} {(let == 1 ? "is" : "are")} let at [color=#e3a857]{h.Asks}[/color] a night; a bed goes for about {usual} there.{shelter}{warm} {who}\nIn the box: [color=#e3a857]{h.Till:N0}[/color] coins. {h.Guests} guests so far{(h.LastNight > 0 ? $", {h.LastNight} last night" : "")}.{(h.Word != "" && h.WordOn >= _realm.Day - 3 ? $"\n[color=#c9a227]{h.Word}[/color]" : "")}",
            ("folk:bedprice:-1", "Ask less", h.Asks > 1), ("folk:bedprice:1", "Ask more", true), ("folk:bedbox:-1", "Empty the box", h.Till > 0), ("folk:bedbox:1", "Put 100 in", me.Coins >= 100)));
        rows.Add(h.Host >= 0 ? new($"[color=#998c75]With too little in the box for their day they go home.[/color]", ("folk:bedhost:0", "Send them home", true), ("folk:bedlet:0", "Keep this bed for yourself", bed.Let))
            : new($"Somebody of {place.Name} would keep the house for about [color=#e3a857]{_realm.HostAsks(h)}[/color] a day, so that guests are let in while you are away.", ("folk:hands", "Ask who would", true), ("folk:bedlet:0", "Keep this bed for yourself", bed.Let)));
    }
    /// <summary>What a button for that does. Null if it is none of these.</summary>
    string? HomeDo(string what, System.Func<int, int> num, Point at)
    {
        var me = _self!;
        switch (what)
        {
            case "doormend": return _realm.MendDoor(me, at) ? "You mend the door. It shuts again." : _realm.WhyNotMend(me, at) ?? "";
            case "doorbreak": return _realm.BreakDoor(me, at) ? "The door gives. The doorway stands open." + (_realm.BrokeIn(me, at, _frames.Onlookers(at, Part, _frame)) is { } deed ? " " + deed.Say : "") : "You cannot break it in now.";
            case "barmake": return _realm.MakeBar(me, at) is { } made ? $"The bar is laid out. {System.Math.Max(0, Realm.BarDays - made.Done):0.#} days of work are still to do." : _realm.WhyNoBar(me, at) ?? "";
            case "barwork": { double left = _realm.WorkOnBar(me, at); return left > 0.01 ? $"You work on it for the rest of the day. {left:0.#} days are still to do." : "The bar is finished."; }
            case "barbreak": return _realm.BreakUpBar(me, at) ? "You take it down and keep the pots and most of the planks." : "";
            case "barserve": return num(2) > 0 ? _realm.ServeCheer(me, at, true) ? "Cheer is served here from tomorrow, as long as there is ale and somebody to serve it." : "It is not ready." : _realm.ServeCheer(me, at, false) ? "You stop serving." : "";
            case "cheerprice": { var h = _realm.HostelAt(me, at); if (h == null) return ""; int step = System.Math.Max(1, h.CheerAsks / 10); return $"An evening's cheer is {_realm.SetCheerPrice(me, at, h.CheerAsks + num(2) * step)} now."; }
            case "bedlet": return num(2) > 0 ? _realm.LetBed(me, at, true) ? "It is let. Travellers who ask in the village will hear of it." : _realm.WhyNotLet(me, at) ?? "" : _realm.LetBed(me, at, false) ? "You keep it for yourself again." : "";
            case "bedprice": { var h = _realm.HostelAt(me, at); if (h == null) return ""; int step = System.Math.Max(1, h.Asks / 10); return $"A night is {_realm.SetBedPrice(me, at, h.Asks + num(2) * step)} now."; }
            case "bedbox": { var h = _realm.HostelAt(me, at); if (h == null) return ""; long moved = _realm.MoveTakings(me, at, num(2) > 0 ? 100 : -h.Till); return moved > 0 ? $"{moved:N0} coins into the box." : moved < 0 ? $"{-moved:N0} coins out of the box." : ""; }
            case "bedhost": return _realm.SendHostHome(me, at) ? "You send them home." : "";
            case "bedmake": return _realm.MakeBed(me, at) != null ? "It is made. Night will find you in it if you are near." : _realm.WhyNoBed(me, at) ?? "";
            case "bedbreak": return _realm.BreakUpBed(me, at) ? "You take it apart and keep the planks and the tick." : "";
            case "hearthmake": return _realm.MakeHearth(me, at) != null ? "The hearth is laid." : _realm.WhyNoHearth(me, at) ?? "";
            case "hearthfeed": { int n = _realm.HearthOf(me, at) is { } h ? _realm.FeedHearth(me, h, _frame.Hour + _hourPart, num(2)) : 0; return n == 0 ? "You cannot." : n == 1 ? "You put a log in." : $"You put {n} logs in."; }
            case "hearthbreak": return _realm.BreakUpHearth(me, at) ? "You take it down and keep the blocks." : "";
        }
        return null;
    }

    readonly Dictionary<string, KitBatch> _homeShown = new(); double _homeAt = -9;
    /// <summary>Beds and hearths stand where they were made.</summary>
    void DrawHome()
    {
        if (_time < _homeAt + 1) return; _homeAt = _time; List<(string, Point)>? all = null;
        Ask(() => all = _realm.OwnBeds.Select(b => ("bed", b.At)).Concat(_realm.Hearths.Select(h => ("fireplace_stone", h.At))).Concat(_realm.Bars.Select(b => ("bar_counter", b.At))).ToList(), wait: false); if (all == null || all.Count == 0 && _homeShown.Count == 0) return;
        foreach (var batch in _homeShown.Values) batch.Clear();
        foreach (var (name, at) in all)
        {
            if (!_homeShown.TryGetValue(name, out var batch)) { int piece = _houses.Kit.Pieces.FindIndex(p => p.Name == name); if (piece < 0) continue; _homeShown[name] = batch = new KitBatch(this, _houses.Kit.Pieces[piece].Mesh); }
            batch.Put(new Transform3D(Basis.Identity, Main.V(at, Houses.Footing)), 0.5f, 1, Kit.AllBuilt, 1);
        }
        foreach (var batch in _homeShown.Values) batch.Upload();
    }
}
