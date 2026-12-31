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
        foreach (var who in _settlers) if (who.GuardsAt == s.Id + 1 && who.Stood is { } at && who.StoodOn >= Day - 1 && OnWatch(who, s, at) && s.Treasury >= who.GuardWage) { s.Treasury -= who.GuardWage; who.Pay(who.GuardWage); who.Touch(); }
    }
    /// <summary>Whether somebody of the place is on watch to see what comes: a guard of the village's own.</summary>
    public bool Watched(Settlement s) => GuardsOf(s).Count > 0;
}
