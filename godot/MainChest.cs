using Godot;
using LivingWorld.Sim;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// A chest on a floor of the player's own: what is in it is not on them. The rules are in RealmChest.
public partial class RealmMain
{
    static string Amount(double x) => x < 10 ? $"{x:0.#}" : $"{x:N0}";
    /// <summary>The chest the player stands at, or what one would take here, or where theirs stand.</summary>
    void ChestRows(List<TownRow> rows, Settler me)
    {
        var at = MyPoint;
        if (me.ChestLostOn >= 0 && _realm.Day - me.ChestLostOn < 30) rows.Add(new($"[color=#c9a227]{me.ChestLost}[/color]"));
        string InWay(Chest x) => _realm.DaysToClear(x) is { } days && x.InWayOf >= 0 ? $"\n[color=#c9a227]The {_realm.NameOf(_realm.Families[x.InWayOf])} family use the ground it stands on now, and it is in their way. {(days > 1 ? $"In {days} days" : days == 1 ? "Tomorrow" : "Today")} they break it up and keep what is in it. Empty it and take it apart before then.[/color]" : "";
        if (_realm.ChestOf(me, at) is not { } c)
        {
            string? why = _realm.WhyNoChest(me, at); bool floor = why == null || !why.StartsWith("A chest wants") && !why.StartsWith("A chest stands") && !why.StartsWith("Something stands");
            if (floor) rows.Add(new($"A chest on this floor would keep what you put in it off your back: {Realm.PlanksForAChest} planks, a tool and a quarter of the day.{(why != null ? $"\n[color=#998c75]{why}[/color]" : "")}", ("folk:chestmake", "Make a chest", why == null)));
            foreach (var far in _realm.Chests.Where(x => x.Keeper == me)) rows.Add(new($"You have a {far.Name} {Map.Distance(far.At, at):N0} m from here{(_realm.PlaceAt(far.At, 400) is { } s ? $", at {s.Name}" : "")}.{(far.Word != "" ? $"\n[color=#c9a227]{far.Word}[/color]" : "")}{InWay(far)}"));
            return;
        }
        var inside = System.Enum.GetValues<Ware>().Where(w => c.Has(w) > 0).ToList(); double within = _realm.Within(c);
        string stands = within > 0.99 ? "It stands walled in on every side." : within >= 0.6 ? "Walls stand round it, with a way in." : within > 0.2 ? "There is a wall or two by it, no more." : "It stands in the open, for anybody to come at.";
        rows.Add(new($"Your {c.Name}: {(c.Shuts ? $"[color=#e3a857]{c.Coins:N0}[/color] coins{(inside.Count > 0 ? ", " : "")}" : inside.Count == 0 ? "nothing" : "")}{string.Join(", ", inside.Select(w => $"{c.Has(w)} {Realm.Named(w)}"))}{(c.Stowed.Any() ? ", " + string.Join(", ", c.Stowed.Select(a => Combat.Of(a).Name)) : "")}. {c.Weight:0} of {c.Room:0} kg. {(c.Locked ? "It is locked." : c.Shuts ? "It has no lock." : c.Kind == Vessel.Barrel ? "It takes food and drink." : "It does not shut.")} {stands}\n[color=#998c75]What is in it does not fall with you. Food in it still goes off, and a hungry neighbour or a troll may come for it.[/color]{(c.Word != "" ? $"\n[color=#c9a227]{c.Word}[/color]" : "")}{InWay(c)}",
            c.Shuts ? new[] { ("folk:chestcoins:1", "Put your coins in", me.Coins > 0), ("folk:chestcoins:-1", "Take the coins out", c.Coins > 0) } : System.Array.Empty<(string, string, bool)>()));
        var pack = System.Enum.GetValues<Ware>().Where(w => me.Has(w) > 0 && !Callings.Service(w) && w != Ware.Beast).ToList();
        if (pack.Count > 0) rows.Add(new("Put in from your pack", pack.Select(w => ($"folk:chestin:{(int)w}", $"{me.Has(w)} {Realm.Named(w)}", c.Takes(w) && c.Weight + Callings.Weighs[(int)w] <= c.Room)).ToArray()));
        if (inside.Count > 0) rows.Add(new("Take out", inside.Select(w => ($"folk:chestout:{(int)w}", $"{c.Has(w)} {Realm.Named(w)}", true)).ToArray()));
        var arms = Combat.Weapons.Where(x => c.Shuts && x.Arm != Arm.None && me.Owns(x.Arm)).Select(x => ($"folk:cheststow:{(int)x.Arm}", $"Lay by {x.Name}", true)).Concat(c.Stowed.Distinct().Select(a => ($"folk:chestarm:{(int)a}", $"Take {Combat.Of(a).Name}", !me.Owns(a)))).ToArray();
        if (arms.Length > 0) rows.Add(new("Weapons", arms));
        if (!c.Locked && c.Shuts) rows.Add(_realm.LockOffer(me, at) is { } o ? new($"{_realm.Souls[o.Who].Name} the smith would put a lock on it for [color=#e3a857]{o.Price:N0}[/color], out of a tool's worth of iron. Without a tool of their own nobody gets through a lock.", ("folk:crafts", "Speak to them", true)) : new("[color=#998c75]No smith near here has the iron to spare for a lock.[/color]"));
        if (c.Coins == 0 && inside.Count == 0 && !c.Stowed.Any()) rows.Add(new("It is empty.", ("folk:chestbreak", "Take it apart", true)));
    }
    /// <summary>What a button for that does. Null if it is none of these.</summary>
    string? ChestDo(string what, System.Func<int, int> num, Point at)
    {
        var me = _self!;
        switch (what)
        {
            case "chestmake": return _realm.MakeChest(me, at) != null ? "It is made, and stands where you stood." : _realm.WhyNoChest(me, at) ?? "";
            case "chestbreak": return _realm.BreakUp(me, at) ? "You take it apart and keep the planks." : "It is not empty.";
            case "chestcoins": long moved = _realm.MoveCoins(me, at, num(2) > 0 ? me.Coins : -(_realm.ChestOf(me, at)?.Coins ?? 0)); return moved > 0 ? $"{moved:N0} coins into the chest." : moved < 0 ? $"{-moved:N0} coins out of it." : "";
            case "chestin": int n = _realm.PutIn(me, at, (Ware)num(2), 10_000); return n > 0 ? $"{n} {Realm.Named((Ware)num(2))} into the chest." : "It will not hold any more.";
            case "chestout": int m = _realm.TakeOut(me, at, (Ware)num(2), 10_000); return m > 0 ? $"{m} {Realm.Named((Ware)num(2))}." : "You cannot carry any more.";
            case "cheststow": return _realm.Stow(me, at, (Arm)num(2)) ? "You lay it in the chest." : "It will not hold any more.";
            case "chestarm": return _realm.Unstow(me, at, (Arm)num(2)) ? "You take it up again." : "You have one on you.";
        }
        return null;
    }

    readonly Dictionary<Vessel, KitBatch> _chestsShown = new(); double _chestsAt = -9;
    /// <summary>Chests stand where they were made.</summary>
    void DrawChests()
    {
        if (_time < _chestsAt + 1) return; _chestsAt = _time; List<(Point At, Vessel Kind, bool Ground)>? all = null;
        // Every household's chest with them, drawn as anybody's is; under canvas it stands on the bare ground.
        Ask(() => all = _realm.Chests.Select(c => (c.At, c.Kind, false)).Concat(_frames.Stores().Select(s => (s.At, Vessel.Chest, s.Tent))).ToList(), wait: false); if (all == null || _chestsShown.Count == 0 && all.Count == 0) return;
        foreach (var b in _chestsShown.Values) b.Clear();
        foreach (var (at, kind, ground) in all)
        {
            if (!_chestsShown.TryGetValue(kind, out var batch)) { int piece = _houses.Kit.Pieces.FindIndex(p => p.Name == Holder.Of(kind).Piece); if (piece < 0) continue; _chestsShown[kind] = batch = new KitBatch(this, _houses.Kit.Pieces[piece].Mesh); }
            batch.Put(new Transform3D(Basis.Identity, Main.V(at, ground ? 0 : Houses.Footing)), 0.5f, 1, Kit.AllBuilt, 1);     // on the floor it was made on, which lies a footing above the ground
        }
        foreach (var b in _chestsShown.Values) b.Upload();
    }
}
