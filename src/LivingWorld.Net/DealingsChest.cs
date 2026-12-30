using LivingWorld.Sim;
namespace LivingWorld.Net;

// A chest on a floor of a player's own, and what another player may do at it. The rules are in RealmChest.cs.
sealed partial class Dealings
{
    /// <summary>The nearest chest they can lay a hand on: within reach, and with no wall somebody built in between.</summary>
    Chest? AtHand() => _realm.ChestAt(At) is { } c && !Yards.Between(At, c.At, 0, true) ? c : null;

    /// <summary>Whether a chest that is not theirs is shared with them: its keeper lets them build there, and has said so of the chest.</summary>
    bool Shares(Chest c) => c.Shared && LetIn(c.Keeper);
    /// <summary>Whether somebody else has let them build on what is theirs.</summary>
    bool LetIn(Settler by) => by != Me && Yards.Find(_realm.Settlers.ToList().IndexOf(by))?.Helpers.Contains(Who) == true;
    /// <summary>The chest they stand at and may use: their own, or a friend's.</summary>
    Chest? InUse(Point at) => _realm.ChestOf(Me, at) ?? (AtHand() is { } c && Shares(c) ? c : null);

    /// <summary>One chest: their own, with all that is in it, or somebody's of which only the lid is to be seen.</summary>
    /// <summary>A household's chest, looked into from beside it: what it keeps, and the taking of it.</summary>
    Sheet? StorePage(int family)
    {
        if (_frames.StoreAt(At, RealmFrames.StoreReach + 1) != family) return null;
        return new($"The {_realm.NameOf(_realm.Families[family])} family's chest", "It is not yours.", new Line[] { new(_frames.Keeps(family), new Knob("steal:" + family, "Take what you can carry", true)), new(Faint("It is theft, if anybody sees or hears it.")) });
    }

    Sheet? ChestPage(int id)
    {
        if (AtHand() is not { } c || c.Id != id) return null; var lines = new List<Line>();
        if (c.Keeper == Me) { ChestRows(lines, c); return new($"Your {c.Name}", $"{Me.Coins:N0} coins on you.", lines.ToArray()); }
        if (Shares(c)) { ChestRows(lines, c); return new($"A friend's {c.Name}", $"They share it with you. {Me.Coins:N0} coins on you.", lines.ToArray()); }
        bool shut = _realm.LockedOut(Me, c.Keeper, c.At), tool = Me.Has(Ware.Tool) >= 1, day = Me.DayLeft(_realm.Day) >= Realm.LockTakes - 0.01;
        if (c.Locked && !shut && _realm.HoldsKey(Me, c)) lines.Add(new("There is a lock on it, and you carry its key.", new Knob("chestrob:" + id, "Unlock it and take what is in it", true)));
        else lines.Add(c.Locked || shut ? new($"{(c.Locked ? "There is a lock on it" : "The door here is locked, and what is behind it does not go out by itself")}. To break it takes a quarter of the day, and the edge off a tool.{(!tool ? "\n" + Faint("You have no tool.") : !day ? "\n" + Faint("There is not enough of the day left.") : "")}", new Knob("chestrob:" + id, "Break it open and take what is in it", tool && day))
            : new("There is no lock on it.", new Knob("chestrob:" + id, "Take what is in it", true)));
        if ((c.Locked || shut) && !(c.Locked && !shut && _realm.HoldsKey(Me, c))) lines.Add(new("Or work the lock open quietly with a tool. It takes as long, it may not give, and it breaks nothing.", new Knob("chestpick:" + id, "Work the lock open", tool && day)));
        lines.Add(new(Faint(c.Locked || shut ? "It is breaking in and theft, if anybody sees it." : "It is theft, if anybody sees it.")));
        return new($"A {c.Name}", "It is not yours.", lines.ToArray());
    }

    /// <summary>On the page about themselves: the chest they stand at, or what one would take here, and where theirs stand.</summary>
    void ChestRows(List<Line> rows)
    {
        if (Me.ChestLostOn >= 0 && _realm.Day - Me.ChestLostOn is >= 0 and < 30) rows.Add(new($"[color=#c9a227]{Me.ChestLost}[/color]"));
        var here = _realm.ChestOf(Me, At); if (here != null) ChestRows(rows, here);
        // Anything else that holds goods: a few of them to a square, wherever there is room on a floor of their own.
        var more = Enumerable.Range(1, Holder.Made - 1).Select(k => (Kind: k, Is: Holder.All[k], Why: _realm.WhyNoChest(Me, At, (Vessel)k))).Where(x => x.Why == null || !x.Why.Contains("wants a floor")).ToList();
        if (more.Count > 0) rows.Add(new("Other things hold goods too, each a quarter of the day to make. A barrel takes food and drink only. Only a chest or a trunk shuts, for coins, weapons and a lock.", more.Select(x => new Knob($"holdmake:{x.Kind}", $"{Large(x.Is.Name)}: {x.Is.Costs}, holds {x.Is.Holds:0} kg", x.Why == null)).ToArray()));
        if (here != null) return;
        string? why = _realm.WhyNoChest(Me, At); bool floor = why == null || !why.StartsWith("A chest wants") && !why.StartsWith("A chest stands") && !why.StartsWith("Something stands");
        if (floor) rows.Add(new($"A chest on this floor would keep what you put in it off your back: {Realm.PlanksForAChest} planks, a tool and a quarter of the day.{(why != null ? "\n" + Faint(why) : "")}", new Knob("chestmake", "Make a chest", why == null)));
        foreach (var far in _realm.Chests.Where(x => x.Keeper == Me)) rows.Add(new($"You have a {far.Name} {Map.Distance(far.At, At):N0} m from here{(_realm.PlaceAt(far.At, 400) is { } s ? $", at {s.Name}" : "")}.{News(far)}"));
    }
    /// <summary>How something of theirs stands, in words: how far it is shut in, and how much of the room has a roof, if that is known.</summary>
    static string Stands(double shut, double? roof) => roof switch
    {
        null => shut > 0.99 ? "It stands walled in on every side." : shut >= 0.6 ? "Walls stand round it, with a way in." : shut > 0.2 ? "There is a wall or two by it, no more." : "It stands in the open, for anybody to come at.",
        > 0.99 => shut > 0.99 ? "It stands walled in on every side, under a roof." : shut >= 0.6 ? "It stands under a roof with walls round it, and a way in." : "It stands under a roof, with little wall round it.",
        > 0.01 => "Part of the room is open to the sky.",
        _ => shut > 0.2 ? "Walls stand by it, but it is open to the sky." : "Nothing stands round it or over it."
    };
    string News(Chest c) => (c.Word != "" ? $"\n[color=#c9a227]{c.Word}[/color]" : "") + (_realm.DaysToClear(c) is { } days ? $"\n[color=#c9a227]The {_realm.NameOf(_realm.Families[c.InWayOf])} family use the ground it stands on now, and it is in their way. {(days > 1 ? $"In {days} days" : days == 1 ? "Tomorrow" : "Today")} they break it up and keep what is in it. Empty it and take it apart before then.[/color]" : "");
    void ChestRows(List<Line> rows, Chest c)
    {
        var inside = Enum.GetValues<Ware>().Where(w => c.Has(w) > 0).ToList(); var stowed = c.Stowed.ToList(); double within = _realm.Within(c);
        string stands = Stands(within, _realm.RoofOver(c.Keeper, c.At)); bool mine = c.Keeper == Me;
        rows.Add(new($"In {(mine ? "your" : "the")} {c.Name}: {string.Join(", ", (c.Shuts ? new[] { $"{Coin(c.Coins)} coins" } : inside.Count == 0 ? new[] { "nothing" } : Array.Empty<string>()).Concat(inside.Select(w => $"{Realm.Counted(c.Has(w), w)}")).Concat(stowed.Select(a => Combat.Of(a).Name)))}. {c.Weight:0} of {c.Room:0} kg. {(c.Locked ? "It is locked." : c.Shuts ? "It has no lock." : c.Kind == Vessel.Barrel ? "It takes food and drink." : "It does not shut.")} {stands}\n{Faint($"What is in it does not fall with you. Food keeps {(c.Kind == Vessel.Barrel ? "six times" : c.Keeps < 2 ? "half again" : "three times")} as long in it as in your pack, and a hungry neighbour, a troll or another player may come for it.")}{(mine ? News(c) : "")}",
            c.Shuts ? new[] { new Knob("chestcoins:1", "Put your coins in", Me.Coins > 0), new Knob("chestcoins:-1", "Take the coins out", c.Coins > 0) } : Array.Empty<Knob>()));
        var pack = Enum.GetValues<Ware>().Where(w => Me.Has(w) > 0 && !Callings.Service(w) && w != Ware.Beast).ToList();
        if (pack.Count > 0) rows.Add(new("Put in from your pack", pack.Select(w => new Knob($"chestin:{(int)w}", $"{Realm.Counted(Me.Has(w), w)}", c.Takes(w) && c.Weight + Callings.Weighs[(int)w] <= c.Room)).ToArray()));
        if (inside.Count > 0) rows.Add(new("Take out", inside.Select(w => new Knob($"chestout:{(int)w}", $"{Realm.Counted(c.Has(w), w)}", true)).ToArray()));
        var arms = Combat.Weapons.Where(x => c.Shuts && x.Arm != Arm.None && Me.Owns(x.Arm)).Select(x => new Knob($"cheststow:{(int)x.Arm}", $"Lay by {x.Name}", true)).Concat(stowed.Distinct().Select(a => new Knob($"chestarm:{(int)a}", $"Take {Combat.Of(a).Name}", !Me.Owns(a) && Me.RoomForArm))).ToArray();
        if (arms.Length > 0) rows.Add(new("Weapons", arms));
        if (!mine) return;
        if (c.Shared || Yards.Find(Who)?.Helpers.Count > 0) rows.Add(new(c.Shared ? "Those you let build with you use this chest as their own. If it is locked, each needs a key to it. You hear what they take." : "You could share this chest with those you let build with you. They could take anything in it.", new Knob($"chestshare:{(c.Shared ? 0 : 1)}", c.Shared ? "Share it no more" : "Share it", true)));
        if (!c.Locked && c.Shuts) rows.Add(_realm.LockOffer(Me, At) is { } o ? new($"{_realm.Souls[o.Who].Name} the smith would put a lock on it for {Coin(o.Price)}, out of a tool's worth of iron. Without a tool of their own nobody gets through a lock.", new Knob("crafts", "Speak to them", true)) : new(Faint("No smith near here has the iron to spare for a lock.")));
        KeyRows(rows, c, mine);
        if (c.Coins == 0 && inside.Count == 0 && stowed.Count == 0 && c.Keys.Count == 0 && c.Papers.Count == 0) rows.Add(new("It is empty.", new Knob("chestbreak", "Take it apart", true)));
    }

    /// <summary>What a button for that does. Null if it is none of these.</summary>
    /// <summary>The lock's key, and the keys that lie in the chest or could be laid in it.</summary>
    void KeyRows(List<Line> rows, Chest c, bool mine)
    {
        if (c.Locked && c.Key > 0)
        {
            if (Me.HasKey(c.Key)) rows.Add(_realm.KeyOffer(Me, At) is { } o ? new($"The lock opens to its key, which you carry, and to nobody without one. {_realm.Souls[o.Who].Name} the smith would cut a second from yours for {Coin(o.Price)}.", new Knob("keycut", "Have one cut", Me.Coins >= o.Price)) : new("The lock opens to its key, which you carry, and to nobody without one."));
            else if (mine) { string? why = _realm.WhyNotBreakLock(Me, At); rows.Add(new($"[color=#d08770]It is locked, and you do not carry its key.[/color] Nothing goes in or out until you have the key again, or break the lock: a quarter of the day, and the edge off a tool.{(why != null ? "\n" + Faint(why) : "")}", new Knob("lockbreak", "Break the lock", why == null))); }
        }
        bool holds = c.Shuts || c.Kind == Vessel.Basket;
        if (c.Keys.Count > 0) rows.Add(new("Keys in it", c.Keys.Distinct().Select(k => new Knob("keytake:" + k, "Take the key to " + _realm.KeyTo(Me, k), true)).ToArray()));
        if (c.Papers.Count > 0) rows.Add(new("Papers in it", c.Papers.Take(24).Select(p => new Knob("papertake:" + p.Id, $"Take \u201c{(p.Text.Length > 24 ? p.Text[..24] + "..." : p.Text)}\u201d", true)).ToArray()));
        if (holds && Me.Papers.Count > 0) rows.Add(new("Papers on you", Me.Papers.Select(p => new Knob("paperput:" + p.Id, $"Lay in \u201c{(p.Text.Length > 24 ? p.Text[..24] + "..." : p.Text)}\u201d", true)).ToArray()));
        if (holds && Me.Keys.Count > 0) rows.Add(new("Keys on you", Me.Keys.Distinct().Select(k => new Knob("keyput:" + k, "Lay in the key to " + _realm.KeyTo(Me, k), true)).ToArray()));
    }

    string? ChestDo(string what, Func<int, int> N, Point at)
    {
        switch (what)
        {
            case "keycut": return _realm.CutKey(Me, at) ? "The smith cuts a second key from yours. You carry both." : "Nobody will cut it now.";
            case "lockbreak": return _realm.BreakLock(Me, at) ? "The lock gives. There is no lock on it any more." : _realm.WhyNotBreakLock(Me, at) ?? "You are too weak for it.";
            case "paperput": return _realm.LayPaper(InUse(at) ?? _realm.ChestOf(Me, at), Me, N(1)) ? "You lay the paper in." : "It cannot go in there.";
            case "papertake": return _realm.LiftPaper(InUse(at) ?? _realm.ChestOf(Me, at), Me, N(1)) ? "You take the paper." : "It is not there any more.";
            case "keyput": return _realm.LayKey(InUse(at) ?? _realm.ChestOf(Me, at), Me, N(1)) ? "You lay the key in." : "It cannot go in there.";
            case "keytake": return _realm.LiftKey(InUse(at) ?? _realm.ChestOf(Me, at), Me, N(1)) ? "You take the key." : "It is not there any more.";
            case "holdmake": if (N(1) < 1 || N(1) >= Holder.Made) return "There is no such thing."; var kind = (Vessel)N(1); return _realm.MakeChest(Me, at, kind) != null ? $"It is made, and stands where you stood." : _realm.WhyNoChest(Me, at, kind) ?? "It cannot be made here.";
            case "chestmake": return _realm.MakeChest(Me, at) != null ? "It is made, and stands where you stood." : _realm.WhyNoChest(Me, at) ?? "It cannot be made here.";
            case "chestbreak": return _realm.BreakUp(Me, at) ? "You take it apart and keep the planks." : "It is not empty.";
            case "chestcoins": long moved = _realm.MoveCoins(InUse(at), Me, N(1) > 0 ? Me.Coins : -(InUse(at)?.Coins ?? 0)); return moved > 0 ? $"{moved:N0} coins into the chest." : moved < 0 ? $"{-moved:N0} coins out of it." : "There is nothing to move.";
            case "chestin": int n = _realm.PutIn(InUse(at), Me, (Ware)N(1), 10_000); return n > 0 ? $"{Realm.Counted(n, (Ware)N(1))} into the {InUse(at)?.Name}." : "It will not hold any more.";
            case "chestout": int m = _realm.TakeOut(InUse(at), Me, (Ware)N(1), 10_000); return m > 0 ? $"{Realm.Counted(m, (Ware)N(1))}." : "You cannot carry any more.";
            case "cheststow": return _realm.Stow(InUse(at), Me, (Arm)N(1)) ? "You lay it in the chest." : "It will not hold any more.";
            case "chestarm": return _realm.Unstow(InUse(at), Me, (Arm)N(1)) ? "You take it up again." : "You have one on you.";
            case "chestshare": return !_realm.Share(Me, at, N(1) > 0) ? "That has changed." : N(1) > 0 ? "Those you let build with you may use it now." : "It is yours alone again.";
            case "chestrob": return Robbed(N(1));
            case "chestpick": return Robbed(N(1), true);
        }
        return null;
    }
    /// <summary>Goes through somebody's chest. Whoever sees it knows it for theft, unless there was nothing to take.</summary>
    string Robbed(int id, bool quiet = false)
    {
        if (AtHand() is not { } c || c.Id != id || c.Keeper == Me) return "That has changed."; if (_realm.Child(Me) || _realm.Child(c.Keeper)) return _realm.Child(Me) ? "You are too young for that." : "It is a child's. Nobody robs a child.";
        if (_realm.PickedOver(c)) return "Somebody has been through it today already. What is left is not worth the risk.";
        bool locked = c.Locked, shut = _realm.LockedOut(Me, c.Keeper, c.At); var (what, value, of) = _realm.Rifle(Me, c.At, quiet); if (locked && c.Locked || shut && _realm.LockedOut(Me, c.Keeper, c.At))
        {
            // A door that gave before the chest held is still a door broken, for whoever saw or heard it.
            string door = shut && !_realm.LockedOut(Me, c.Keeper, c.At) ? " The door gave, at least. " + (_realm.BrokeIn(Me, At, Saw(quiet ? null : Stir.Loud))?.Say ?? "") : "";
            return (quiet ? "The lock does not give. A quarter of the day is gone." : "You do not get it open.") + door.TrimEnd();
        }
        Open("");
        // The lock is one wrong and what was taken another. Whoever saw the one saw the other, so it is said once.
        // Breaking a lock is heard a long way. Working it open is as quiet as whoever does it.
        var saw = Saw(quiet || !(locked || shut) ? null : Stir.Loud); string seen = _realm.BrokeIn(Me, At, saw)?.Say ?? ""; if (what != "") seen = _realm.Wronged(CrimeKind.Theft, Me, of, At, value, saw).Say;
        return $"{(locked || shut ? "The lock gives. " : "")}{(what == "" ? "There is nothing in it that you can carry or use." : $"You take {what}.")} {seen}".TrimEnd();
    }
}
