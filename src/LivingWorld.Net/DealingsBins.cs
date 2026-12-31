using LivingWorld.Sim;

namespace LivingWorld.Net;

// Everything else that holds goods, opened like a chest: what lies spilled, the heap on one's land, one's own stall and a village's tax chest.
// shortcut: each borrows the picture and name of a kind of vessel, so nothing new is sent; give them kinds of their own when they get their own art.
sealed partial class Dealings
{
    Spill? LooseSpill() => _page == "spill" ? _realm.SpillAt(At, SpillReach) : null;
    Booth? LooseStall() => _page == "wares" ? OwnStall() : null;
    LivingWorld.Sim.Holding? Heap() => _page == "heap" && _realm.AtHolding(Me, At) ? _realm.HoldingOf(Me) : null;
    Settlement? TaxOpen() => _page.StartsWith("taxchest:") && _realm.ChestBy(At) is { } s && _page == "taxchest:" + s.Id && _realm.LedBy(Me) == s && s.Market.InCoin ? s : null;

    Holding? Bin()
    {
        static Holding Of(int id, Vessel kind, bool theirs, long coins, Func<Ware, int> has, (Arm, int)[]? arms = null, (Armour, int)[]? suits = null) =>
            new(int.MinValue + id, kind, (byte)(theirs ? 2 : 0), 0, 0, coins, Enumerable.Range(0, Callings.Wares).Select(w => Callings.Service((Ware)w) ? 0 : has((Ware)w)).ToArray(), arms ?? Array.Empty<(Arm, int)>(), suits ?? Array.Empty<(Armour, int)>());
        if (LooseSpill() is { } s) return Of(1, Vessel.Sack, s.Of != Me && !s.Free, s.Coins, s.Has, s.Weapons, s.Armour == Armour.None ? null : new[] { (s.Armour, s.ArmourLeft) });
        if (LooseStall() is { } b) return Of(2, Vessel.Crate, false, b.Till, b.Has);
        if (Heap() is { } h) return Of(3, Vessel.Basket, false, 0, h.Has);
        if (TaxOpen() is { } t) return Of(4, Vessel.Chest, false, t.Treasury, _ => 0);
        return null;
    }

    /// <summary>Takes one thing out of one of these. Null if none of them stands open.</summary>
    string? BinOut(Ware? w, Arm arm, long count, Armour suit)
    {
        const string no = "You cannot carry any more.";
        if (LooseSpill() is { } s)
        {
            var (what, value) = _realm.PickOne(Me, s, w, arm, suit, count); if (what == "") return no;
            return $"You take {what}." + (s.Of == Me || s.Free ? "" : " " + _realm.Wronged(CrimeKind.Theft, Me, s.Of, At, value, Saw()).Say);
        }
        if (LooseStall() is { } b) { if (w is { } ware) return _realm.Unshelve(b, ware, (int)count) > 0 ? "" : no; _realm.MoveCoins(b, -count); return ""; }
        if (Heap() is { }) return w is { } heaped && _realm.PickUp(Me, At, heaped, (int)count) > 0 ? "" : no;
        if (TaxOpen() is { } t) { Hold(Palm.Coins); return _realm.TakeFromChest(Me, t, Math.Min(1, (double)count / Math.Max(1, t.Treasury)), Saw(), Now.Hour); }
        return null;
    }

    /// <summary>Puts goods into one of these. False if none of them stands open.</summary>
    bool BinIn(Ware w, int count)
    {
        if (LooseStall() is { } b) { if (_realm.Shelve(b, w, count) == 0) _word = "The stall will not hold any more."; }
        else if (Heap() is { }) _realm.PutDown(Me, At, w, count);
        else if (LooseSpill() is { }) _realm.LayDown(Me, At, w, count);
        else if (TaxOpen() is { }) _word = "Only what is gathered in tax goes in it.";
        else return false;
        return true;
    }

    Sheet? SpillPage() => _realm.SpillAt(At, SpillReach) is not { } s ? null : new(s.Of == Me ? "What you dropped" : "What lies here", s.Of == Me || s.Free ? "" : "It is not yours. To take it is theft, for whoever sees.",
        new Line[] { new("", new Knob("takeup", "Take up everything", true)) });
    Sheet? WaresPage() => OwnStall() is not { } b ? null : new($"Your stall in {_realm.Places[b.Place].Name}", "What is put in is put out for sale. The coins are the till.", new Line[] { new("", new Knob("stall", "Prices and the clerk", true)) });
    Sheet? HeapPage() => !_realm.AtHolding(Me, At) ? null : new("Your heap", "What lies on your own ground.", new Line[] { new("", new Knob("land", "Back to your land", true)) });
}
