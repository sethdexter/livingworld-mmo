namespace LivingWorld.Sim;

// Whoever plays and is away lies asleep in the land, where they lay down. They can be gone through quietly, woken by it, or struck.
public sealed partial class Settler
{
    /// <summary>Where they lie asleep while whoever plays them is away, or null while they are awake and about.</summary>
    public Point? LiesAt { get; internal set; }
    public double LiesFacing { get; internal set; }
    /// <summary>Asleep under a roof of their own, behind their own door.</summary>
    public bool LiesAtHome { get; internal set; }
    /// <summary>What befell them as they slept, to be told when they wake.</summary>
    public IReadOnlyList<string> WhileAsleep => _whileAsleep;
    internal readonly List<string> _whileAsleep = new();
    /// <summary>The day they last woke with a shout, after which they sleep lightly.</summary>
    internal int StirredOn = -1;
}

public sealed partial class Realm
{
    /// <summary>The chance that fingers at a sleeper's purse wake them, and at their pack, and how much likelier after they have been woken once that day.</summary>
    public const double StirsAtPurse = 0.25, StirsAtPack = 0.4, SleepsLightly = 1.6;
    /// <summary>How far from their own bed somebody will still go to it before lying down, in metres.</summary>
    public const double GoesHomeToSleep = 150;

    /// <summary>Somebody who plays goes away: they go to their own bed if it is near, or lie down where they are, and stay in the land.</summary>
    public Point LieDown(Settler who, Point at, double facing)
    {
        who._whileAsleep.Clear(); who.LiesAtHome = false; if (who.LiesAt == null) who.LeftOn = Day;
        if (_berths.Where(b => b.Keeper == who || b.Guest == who && Spoken(b)).OrderBy(b => Map.Distance(b.At, at)).FirstOrDefault() is { } bed && Map.Distance(bed.At, at) < GoesHomeToSleep) { at = bed.At; who.LiesAtHome = true; }
        else if (KinOf(who) is { } kin && Roofed(kin) && Map.Distance(HomeOf(kin), at) < GoesHomeToSleep) { at = HomeOf(kin); who.LiesAtHome = true; }      // a son or daughter goes home to sleep
        who.LiesAt = at; who.LiesFacing = facing; Stands(who, at); return at;
    }

    /// <summary>They wake: whoever plays them is back. Says what befell them meanwhile.</summary>
    public string Wake(Settler who)
    {
        string told = who._whileAsleep.Count == 0 ? "" : "While you slept: " + string.Join(" ", who._whileAsleep); who._whileAsleep.Clear(); who.LiesAt = null; who.LiesAtHome = false; return told;
    }

    /// <summary>
    /// Goes through a sleeper: the purse, or the best of the pack that the thief can carry. It may wake them. It is theft whether
    /// or not it does, for whoever sees it; a sleeper who wakes has seen it.
    /// </summary>
    public (string What, long Value, bool Woke) Rifle(Settler thief, Settler sleeper, bool purse)
    {
        if (sleeper.LiesAt is not { } at || !_settlers.Contains(thief) || thief == sleeper || Child(thief) || Child(sleeper)) return ("", 0, false);
        bool woke = _rng.Chance(Math.Min(0.95, (purse ? StirsAtPurse : StirsAtPack) * (sleeper.StirredOn == Day ? SleepsLightly : 1)));
        if (woke) { sleeper.StirredOn = Day; sleeper._whileAsleep.Add("You woke with a hand in your " + (purse ? "purse" : "pack") + " and cried out."); return ("", 0, true); }
        var (what, value) = Strip(thief, sleeper, purse, at, sleeper._whileAsleep.Add); return (what, value, false);
    }
    /// <summary>Takes the purse, or the best of the pack and the keys, off somebody who cannot stop it: asleep, or struck down.</summary>
    public (string What, long Value) Strip(Settler by, Settler from, bool purse, Point at, Action<string> note)
    {
        if (!_settlers.Contains(by) || !_settlers.Contains(from) || by == from || Child(by) || Child(from)) return ("", 0);
        var price = Nearest(at).Market.Price; long value = 0; string what = "";
        if (purse) { value = from.Coins; if (value > 0) { from.Pay(-value); by.Pay(value); what = $"{value:N0} coins"; note($"Your purse was emptied of {value:N0} coins."); } }
        else
        {
            int best = -1; double worth = 0;
            for (int w = 0; w < Callings.Wares; w++) if ((Ware)w != Ware.Beast && from.Has((Ware)w) is > 0 and var n && by.RoomFor((Ware)w) > 0 && n * price[w] > worth) { worth = n * price[w]; best = w; }
            if (best >= 0) { int n = Math.Min(from.Has((Ware)best), by.RoomFor((Ware)best)); if (from.Spend((Ware)best, n)) { n = by.Take((Ware)best, n); value = (long)(n * price[best]); what = $"{n} {Named((Ware)best)}"; note($"{n} {Named((Ware)best)} went from your pack."); } }
        }
        // The keys on them go with whatever else leaves the pack.
        if (!purse && from.Keys.Count > 0) { int n = 0; foreach (int k in from.Keys.ToArray()) if (from.DropKey(k)) { by.TakeKey(k); n++; } what += (what == "" ? "" : " and ") + (n == 1 ? "a key" : $"{n} keys"); note(n == 1 ? "A key went from your pack." : $"{n} keys went from your pack."); }
        if (!purse && from.Papers.Count > 0) { int n = 0; foreach (var p in from.Papers.ToArray()) if (by.Papers.Count < PapersAtMost && from.DropPaper(p)) { by.TakePaper(p); n++; } if (n > 0) { what += (what == "" ? "" : " and ") + (n == 1 ? "a paper" : $"{n} papers"); note(n == 1 ? "A paper went from your pack." : $"{n} papers went from your pack."); } }
        return (what, value);
    }

    /// <summary>Something more for a sleeper to be told on waking.</summary>
    public void TellAsleep(Settler sleeper, string what) { if (sleeper.LiesAt != null) sleeper._whileAsleep.Add(what); }

    /// <summary>What a sleeper has on them that fingers could find: coins, and how many kinds of goods.</summary>
    public (long Coins, int Kinds) OnASleeper(Settler sleeper) { int kinds = 0; for (int w = 0; w < Callings.Wares; w++) if ((Ware)w != Ware.Beast && sleeper.Has((Ware)w) > 0) kinds++; return (sleeper.Coins, kinds); }

    /// <summary>A sleeper is struck. They are hurt, and know of it when they wake. True if it has struck them down.</summary>
    public bool StrikeAsleep(Settler by, Settler sleeper, int harm)
    {
        if (sleeper.LiesAt == null) return false; sleeper.Wound(harm); sleeper.StirredOn = Day;
        if (sleeper.Health > 0) { sleeper._whileAsleep.Add("Somebody struck you as you slept."); return false; }
        sleeper._whileAsleep.Add("You were struck down in your sleep, and what you carried lay there for the taking."); return true;
    }

    /// <summary>A woken sleeper with nowhere safe gets up and beds down again somewhere else near by.</summary>
    public Point MovesOff(Settler sleeper, Point from)
    {
        if (sleeper.LiesAt is not { } at || sleeper.LiesAtHome) return sleeper.LiesAt ?? from;
        for (int i = 0; i < 24; i++) { var to = Map.About(at, 18 + i, (int)(sleeper.Coins % 9973) + Day * 31 + i * 7919); if (!Land.Wet(to) && Map.Distance(to, from) > 12 && Nearest(to).Streets.Open(to)) { sleeper.LiesAt = to; Stands(sleeper, to); sleeper._whileAsleep.Add("You got up and bedded down again somewhere quieter."); return to; } }
        return at;
    }
}
