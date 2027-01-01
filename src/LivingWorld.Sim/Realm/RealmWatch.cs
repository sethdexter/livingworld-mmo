namespace LivingWorld.Sim;

public sealed partial class Settler
{
    /// <summary>The village they stand guard for, its id and one more; nought for none. What it pays them a day.</summary>
    public int GuardsAt { get; internal set; }
    public long GuardWage { get; internal set; }
}

/// <summary>A played guard: taken on by the village, paid out of its chest for each day they are about it.</summary>
public sealed partial class Realm
{
    const double WatchReach = 80;   // past the last house
    public long WatchPays(Settlement s) => Math.Max(1, (long)Math.Ceiling(s.Market.DaysPay * 0.8));
    public bool OnWatch(Settler who, Settlement s, Point at) => who.GuardsAt == s.Id + 1 && Map.Distance(at, s.Centre) < s.Streets.Reach + WatchReach;

    public string StandGuard(Settler who, Settlement s)
    {
        if (who.GuardsAt > 0) return "You stand a watch already.";
        if (!who.Bears.Any()) return "“Not with empty hands. Come back with a weapon of your own.”";
        long pay = WatchPays(s); if (s.Treasury < pay * GuardDays) return $"{s.Name} has not {GuardDays} days' pay for you in its chest.";
        who.GuardsAt = s.Id + 1; who.GuardWage = pay; who.Touch();
        return $"You stand guard for {s.Name}, for {pay:N0} a day you are about the place. When goblins come near it while you are there, the bell rings.";
    }
    public string LeaveWatch(Settler who) { who.GuardsAt = 0; who.GuardWage = 0; who.Touch(); return "You give up the watch."; }

    void PaysWatch(Settlement s)
    {
        CollectWatchTolls(s);
        foreach (var who in _settlers) if (who.GuardsAt == s.Id + 1 && who.Stood is { } at && who.StoodOn >= Day - 1 && OnWatch(who, s, at) && s.Treasury >= who.GuardWage) { s.Treasury -= who.GuardWage; who.Pay(who.GuardWage); who.Touch(); }
    }
    /// <summary>Whether somebody of the place is on watch to see what comes: a guard of the village's own.</summary>
    public bool Watched(Settlement s) => GuardsOf(s).Count > 0;

    /// <summary>Whether a lit campfire or hearth burns within <see cref="FireReach"/> of there.</summary>
    public bool HasLitForgeFire(Point at, double hour = 12) => FireBy(at, FireReach) is { } f && Burns(f, hour) || HearthAt(at, FireReach) is { } h && Burns(h, hour);

    /// <summary>Which households have paid the toll of which place, and until what day that holds: one pass covers the household, as a player's does.</summary>
    Dictionary<(int Family, int Place), int>? _tolled;
    Dictionary<(int Family, int Place), int> Tolled { get { if (_tolled is { Count: > 4096 }) foreach (var old in _tolled.Where(x => x.Value < Day).Select(x => x.Key).ToList()) _tolled.Remove(old); return _tolled ??= new(); } }

    /// <summary>Stops a traveller at a guarded place if their household holds no pass for it yet: records the pass for <see cref="PassDays"/> and takes the toll.</summary>
    public bool TryCollectTravellerToll(int soul, int guard)
    {
        if (soul < 0 || soul >= Souls.Count || guard < 0 || guard >= Souls.Count || Souls[soul].Family is not (>= 0 and var fam) || Souls[guard].Family is not (>= 0 and var gf)) return false;
        int place = Families[gf].Place; if (Tolled.TryGetValue((fam, place), out int until) && until >= Day || !TollOn(soul, guard)) return false;
        Tolled[(fam, place)] = Day + PassDays; return true;
    }

    /// <summary>A guarded place afraid of strangers takes its toll into the village chest from visiting households, whether or not any player is near.</summary>
    void CollectWatchTolls(Settlement s)
    {
        if (GuardOf(s.Id) < 0 || FearOfStrangers(s) <= AsksPassesAbove) return;
        void Charge(int soul)
        {
            if (soul < 0 || soul >= Souls.Count || Souls[soul] is not { Alive: true, Clan: < 0, Family: >= 0, Played: false } p || p.Calling == Job.Guard || p.Years(Day) < 16) return;
            var from = Families[p.Family]; if (from.Gone || from.Place == s.Id || Tolled.TryGetValue((from.Id, s.Id), out int until) && until >= Day) return;
            long pays = Math.Min(Toll, Math.Max(0, from.Coins)); from.Coins -= pays; s.Treasury += pays; Tolled[(from.Id, s.Id)] = Day + PassDays;
        }
        foreach (var f in Families)
        {
            if (f.Gone || f.Place == s.Id) continue;
            if (f.Trip is { Homeward: false, Stays: >= 0 } t && t.To == s.Id) Charge(t.Who);
            else if (s.Id == s.Market.Seat && f.Place >= 0 && Places[f.Place].Market == s.Market && f.Marketed == Day && Head(f) is { } head) Charge(head.Id);
        }
        foreach (var w in _wayfarers) if (!w.Homeward && w.Stays >= 0 && w.To == s.Id) Charge(w.Who);
        foreach (var c in _coaches) if (!c.OnTheRoad && c.At == s.Id && c.At != c.Home && c.Driver >= 0) Charge(c.Driver);
    }
}
