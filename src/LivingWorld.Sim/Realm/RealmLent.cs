namespace LivingWorld.Sim;

public sealed partial class Berth
{
    /// <summary>True if its keeper lends it to friends for nothing. Who counts as a friend is for whoever runs the land to say. While it is let to travellers it is not lent.</summary>
    public bool Shared { get; internal set; }
    /// <summary>The last night somebody it was lent to slept in it, so that its keeper does not lie in it too.</summary>
    internal int FullOn = -1;
}

// A bed lent to a friend for a night. Nobody pays; the fire is fed out of the friend's pack and then the keeper's chests.
public sealed partial class Realm
{
    /// <summary>Lends the bed they stand at to friends, or no longer. Whoever has it for tonight keeps it for tonight.</summary>
    public bool Lend(Settler who, Point at, bool lent) { if (BedOf(who, at) is not { } b) return false; b.Shared = lent; who.Touch(); return true; }
    /// <summary>The bed somebody else lends that they stand at, or null where there is none within reach.</summary>
    public Berth? LentBedAt(Settler guest, Point at) => _berths.Where(b => b is { Shared: true, Let: false } && b.Keeper != guest && Map.Distance(b.At, at) < Chest.Near).OrderBy(b => Map.Distance(b.At, at)).FirstOrDefault();
    /// <summary>Why they cannot have that bed tonight, in words for them, or null if they can.</summary>
    public string? WhyNotLent(Settler guest, Berth b) => !_settlers.Contains(guest) || b.Let || !b.Shared || b.Keeper == guest ? "" : Spoken(b) ? b.Guest == guest ? "It is yours for tonight." : "Somebody else has it tonight."
        : _berths.Exists(o => o.Guest == guest && Spoken(o)) ? "You have a bed for tonight already." : null;
    /// <summary>Takes a lent bed for tonight.</summary>
    public bool TakeLentBed(Settler guest, Point at)
    {
        if (LentBedAt(guest, at) is not { } b || WhyNotLent(guest, b) != null) return false;
        b.Guest = guest; b.GuestOn = Day; b.GuestPaid = 0; b.GuestGot = 0; guest.Touch(); b.Keeper.Touch(); return true;
    }
    /// <summary>Whoever a bed of theirs is lent to tonight, or null.</summary>
    public Settler? LentTonight(Berth b) => Spoken(b) && b.GuestPaid == 0 ? b.Guest : null;

    /// <summary>The night of somebody a bed was lent to. Near it when night comes, or away from the game, they sleep in it. True if they did.</summary>
    bool SleepsAsFriend(Settler who)
    {
        if (_berths.Find(b => b.Guest == who && b.GuestPaid == 0) is not { } bed) return false; bool tonight = bed.GuestOn == Day; bed.Guest = null; if (!tonight) return false;
        if (!who.Lodges && !(who.Stood is { } at && Map.Distance(at, bed.At) < HomeWithin)) return false;
        bed.FullOn = Day; if (who.Lodges) return true; var k = bed.Keeper; int need = LogsANight(bed); string logs = need == 1 ? "One log" : $"{need} logs";
        bool shared = k.SleptHomeOn == Day && k.Slept == Night.Home && SleepsAt(k) is { } own && Map.Distance(own.At, bed.At) < LogsWithin;
        if (Season != 3 || shared || Burns(who, bed, need))
        {
            who.Slept = Night.Home; who.NightWord = "You slept in a friend's bed." + (Season != 3 ? "" : shared ? " Their fire kept the frost out." : $" {logs} kept the frost out."); if (who.DaysHungry == 0) who.Restore(Math.Min(100, who.Health + BedMends));
        }
        else { who.Slept = Night.Cold; who.Weaken((int)Math.Round(ColdBites * (1 - WallsKeepOff * Walled(k, bed.At))), ColdLeaves); who.NightWord = $"You slept in a friend's bed, but with no fire the cold got in. {logs} would have kept it out."; }
        who.Touch(); return true;
    }
    /// <summary>The night's fire by that bed. A hearth in the room burns what was put in it and nothing else, so it must last into the small hours. With no hearth, an open fire is fed
    /// out of the pack of whoever sleeps there, then the chests its keeper has a few steps off. False, and nothing burns, if that is too little.</summary>
    bool Burns(Settler who, Berth bed, int need)
    {
        if (HearthBy(bed) is { } lit) { if (lit.Until < Hours(27)) return false; lit.LitOn = Day; return true; }
        var by = _chests.Where(c => c.Keeper == bed.Keeper && Map.Distance(c.At, bed.At) < LogsWithin).ToList(); if (who.Has(Ware.Log) + by.Sum(c => c.Has(Ware.Log)) < need) return false;
        int left = need - Math.Min(need, who.Has(Ware.Log)); who.Spend(Ware.Log, need - left);
        foreach (var c in by) { int n = Math.Min(left, c.Has(Ware.Log)); c.Books.Stock[(int)Ware.Log] -= n; left -= n; }
        return true;
    }
}
