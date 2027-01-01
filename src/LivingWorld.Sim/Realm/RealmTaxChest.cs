namespace LivingWorld.Sim;

// The chest a place keeps its money in once somebody leads it and taxes it. It stands in the town hall (RealmTownHall.cs), or by the square while there is none, and what lies in it pays the
// guards and what the place builds. Whoever leads can take from it. Nothing stops them but what people think of it: those who saw it hold it
// against them, and so does everybody they tell. What nobody saw nobody knows.

/// <summary>One time somebody who leads a place helped themselves to its money, and which households know of it.</summary>
public sealed class Taking { public int Day, Who; public long Coins; public double Harm; public WorldEvent? Told; public readonly HashSet<int> Known = new(); }

public sealed partial class Settlement
{
    /// <summary>The chest, and the day it was set down: 0 where there is none.</summary>
    public Point ChestAt; public double ChestFacing; public int ChestDay;
    List<Taking>? _takings; public List<Taking> Takings => _takings ??= new();
    /// <summary>Where somebody stands to look into it.</summary>
    public Point AtChest => new(ChestAt.X + 1.1 * Math.Cos(ChestFacing), ChestAt.Y + 1.1 * Math.Sin(ChestFacing));
}

public sealed partial class Realm
{
    /// <summary>What a chest takes in planks, and in how many days a leader who helps themselves does it again.</summary>
    const int ChestPlanks = 4, TakesEvery = 7;

    void SetsDownAChest(Settlement s, bool free = false)
    {
        if (s.ChestDay == 0 && Puts(s, free ? 0 : ChestPlanks, 95) is { } spot) { (s.ChestAt, s.ChestFacing) = spot; s.ChestDay = Math.Max(1, Day); if (!free) Tell("rule", $"{s.Name} sets down a chest by the square for what is gathered."); }
    }
    /// <summary>A villager who leads, or keeps the place for whoever does, and is grasping helps themselves once a week, unless they are careful and few are with them as it is.</summary>
    // shortcut: who saw it is drawn from the households of the place, not from who stood near just then; ask the day's walks when they are known this early.
    void HelpsThemselves(Settlement s)
    {
        int by = s.Leader < 0 ? -1 : NotThere(s.Leader) ? Keeping(s) : s.Leader; if (s.ChestDay == 0 || by < 0 || IsPlayed(by) || Day % TakesEvery != (MarketDay(s.Market) + 4) % 7) return;
        var p = Souls[by]; double grasps = Own(p.Seed, 0, 401) - 0.6 - (by == s.Leader ? 0 : 0.5 * FeelingAbout(p, s.Leader)); if (grasps <= 0 || p.Doing == Doing.Travel || by == s.Leader && p.Nature.Careful > 0.4 && s.Follows.Count(x => x.Value == p.Id) < s.Families.Count * 0.7) return;
        long took = TakesFrom(s, p, (long)(s.Treasury * grasps * 0.5), s.Families.Where(i => Own(i, Day, 404) < 0.15).ToList(), 10); if (took > 0) { var f = Families[p.Family]; f.Coins += took; }
    }
    long TakesFrom(Settlement s, Soul who, long coins, List<int> saw, int hour)
    {
        coins = Math.Clamp(coins, 0, Math.Max(0, s.Treasury)); if (coins == 0) return 0; double harm = 0.05 + 0.4 * coins / s.Treasury; s.Treasury -= coins;
        saw.Remove(who.Family); var t = new Taking { Day = Day, Who = who.Id, Coins = coins, Harm = harm }; s.Takings.RemoveAll(x => Day - x.Day > NewsStale && (s.HeldFrom < 0 || x.Day < s.HeldFrom)); s.Takings.Add(t); if (saw.Count == 0) return coins;
        t.Told = new WorldEvent(Day, hour, "took", $"{who.Name} took {coins:N0}{(s.Market.InCoin ? "" : " worth of goods")} from the chest of {s.Name}."); Events.Add(t.Told); foreach (int f in saw) NewsTo(Families[f], t.Told); return coins;
    }
    /// <summary>A household hears that whoever leads helped themselves, and thinks the less of them.</summary>
    void HearsOfTaking(Family f, WorldEvent e)
    {
        foreach (var s in Places) foreach (var t in s.Takings) if (t.Told != null && SameEvent(e, t.Told) && f.Place == s.Id && t.Known.Add(f.Id) && Souls[t.Who].Family != f.Id && Head(f) is { } head) Moves(head, t.Who, -t.Harm);
    }

    /// <summary>The chest somebody stands at, if any.</summary>
    public Settlement? ChestBy(Point at, double within = 2) => Places.Find(s => s.Living && s.ChestDay > 0 && Map.Distance(s.ChestAt, at) <= within);
    /// <summary>A played person who leads takes a part of what is in the chest, before whoever is looking on.</summary>
    public string TakeFromChest(Settler who, Settlement s, double part, IEnumerable<int> saw, int hour)
    {
        saw = saw.ToList(); if (LedBy(who) != s || PersonOf(who) is not { } me) return "It is not yours to open."; long took = TakesFrom(s, me, (long)Math.Ceiling(s.Treasury * Math.Clamp(part, 0, 1)), saw.Select(i => Souls[i].Family).Where(f => f >= 0 && Families[f].Place == s.Id).Distinct().ToList(), hour);
        if (took == 0) return "There is nothing in it."; who.Pay(took); who.Touch(); Catches(who, saw.Where(i => Souls[i].Family is >= 0 and var f && Families[f].Place == s.Id), CrimeKind.Theft, true); int told = s.Takings[^1].Told == null ? 0 : s.Takings[^1].Known.Count;
        return $"You take {took:N0}{(s.Market.InCoin ? "" : " worth of goods")} from the chest of {s.Name}. {(told == 0 ? "Nobody of the village sees it." : told == 1 ? "Somebody of the village sees it, and will tell." : $"People of {told} households see it, and will tell.")}";
    }
}
