namespace LivingWorld.Sim;

public sealed partial class Bench
{
    /// <summary>Coins left at the bench for wages, and the most a day of somebody's help may cost. Nobody is asked while that is 0.</summary>
    public long Till { get; internal set; } public long Most { get; internal set; }
    /// <summary>Who last came to work at it, on which day, what they were paid, and what there is to say about today.</summary>
    public int Hand { get; internal set; } = -1; public int HandOn { get; internal set; } = -1; public long HandPaid { get; internal set; } public string Word { get; internal set; } = "";
}

/// <summary>
/// Help at a player's workshop. They leave stuff by the bench and wages in a till, and say what a day is worth to them. Whoever in
/// the village would leave their own work for that comes, as they would for a family that asks: the one who wants least for what
/// they can do. They work with what lies there, at their own skill, wear the gear, learn the craft, and what they make stays by the
/// bench. Nobody comes where there is nothing to work with or nothing to pay them from.
/// </summary>
public sealed partial class Realm
{
    /// <summary>Lays stuff out of the pack by the bench, for whoever works there. Returns how much.</summary>
    public int LayBy(Settler who, Point at, Ware what, int count)
    {
        if (ShopAt(who, at) is not { } x || count <= 0 || Callings.Service(what)) return 0; int n = Math.Min(count, who.Has(what)); if (n <= 0 || !who.Spend(what, n)) return 0;
        x.Stock[(int)what] += n; who.Touch(); return n;
    }
    /// <summary>Puts coins in the till at their own bench, or takes them out again if the number is below 0. Returns what moved.</summary>
    public long FillTill(Settler who, Point at, long coins)
    {
        if (ShopAt(who, at) is not { Lent: < 0, Shop: true } x) return 0; long n = coins > 0 ? Math.Min(coins, who.Coins) : -Math.Min(-coins, x.Till); if (n == 0) return 0;
        who.Pay(-n); x.Till += n; who.Touch(); return n;
    }
    /// <summary>Says what a day's help at this bench is worth to them at most. 0 asks for nobody.</summary>
    public bool SeekHand(Settler who, Point at, long most) { if (ShopAt(who, at) is not { Lent: < 0, Shop: true } x || most < 0 || most > 1_000_000) return false; x.Most = most; who.Touch(); return true; }
    /// <summary>About what the readiest in the village would want for a day at this craft.</summary>
    public long HandAsks(Bench x) { var s = Places[x.Place]; return (long)Math.Ceiling(Able(s).Where(p => p.Calling != Job.Guard && !Shuns(Families[p.Family], x.Keeper)).Select(Asks).DefaultIfEmpty(s.Market.DaysPay).Min()); }
    /// <summary>How many days of work lie by the bench for a skilled hand, by what the craft takes. A craft that takes nothing always has work.</summary>
    public double WorkLaidBy(Bench x) { var c = Callings.Of(x.Job)!; double runs = c.Takes.Length == 0 ? 99 : double.MaxValue; foreach (var (w, n) in c.Takes) runs = Math.Min(runs, x.Stock[(int)w] / n); return runs; }

    /// <summary>The benches of a place that ask for help today, among everybody who has not been taken on yet.</summary>
    void HandsCome(Settlement s, List<(Soul P, double Ask)> idle)
    {
        foreach (var x in _benches)
        {
            if (x.Place != s.Id || x.Lent >= 0 || !x.Shop) continue; x.Word = ""; if (x.Most <= 0) continue; var c = Callings.Of(x.Job)!;
            if (!x.Gear.Ready) { x.Word = "Nobody can work here before the gear stands."; continue; }
            if (WorkLaidBy(x) < 0.05) { x.Word = $"Nobody came. There is no {string.Join(" or ", c.Takes.Select(t => Named(t.W)))} by the bench to work with."; continue; }
            // Whoever wants least for what they can do at it: skill counts, and so does being known for the craft.
            int i = -1; double best = double.MaxValue, least = double.MaxValue;
            for (int k = 0; k < idle.Count; k++)
            {
                var p = idle[k].P; if (Shuns(Families[p.Family], x.Keeper)) continue; least = Math.Min(least, idle[k].Ask);
                double dear = idle[k].Ask / (p.SkillAt(x.Job) * (1 + (p.Known == Chore.Craft && p.KnownTrade == x.Job ? Math.Min(0.6, 3 * p.Asked) : 0)));
                if (idle[k].Ask <= x.Most && dear < best) { best = dear; i = k; }
            }
            if (i < 0) { x.Word = least == double.MaxValue ? "Nobody here will work for you." : $"Nobody came for {x.Most:N0}. The readiest wants about {Math.Ceiling(least):N0}."; continue; }
            var (who, ask) = idle[i]; long pay = (long)Math.Ceiling(ask + 0.25 * Math.Max(0, x.Most - ask));
            if (x.Till < pay) { x.Word = $"Somebody would have come for {pay:N0}, but there is not that much in the till."; continue; }
            if (Wrought(x, c, s, who) is not { } made) { x.Word = "Somebody came, found nothing they could do, and went again."; continue; }
            idle.RemoveAt(i); var home = Families[who.Family]; x.Till -= pay; home.Coins += pay; home.Took += pay; who.Hire += 0.02 * pay; who.Asked += 0.02f; who.Taken = Day; who.For = -1;
            if (who.Asked < 0.05f || who.Known == Chore.Craft && who.Asked < 0.1f) (who.Known, who.KnownTrade) = (Chore.Craft, x.Job);
            HiredFor[(int)Chore.Craft]++; Know(x.Keeper, home.Id); x.Hand = who.Id; x.HandOn = Day; x.HandPaid = pay; x.Keeper.Touch();
            x.Word = $"{who.Name} worked here for {pay:N0}{(made.Length > 0 ? $" and made {made}" : "")}.";
        }
    }

    /// <summary>A villager's day at a player's bench, with what lies there. Null if there was nothing they could do.</summary>
    string? Wrought(Bench x, Livelihood c, Settlement s, Soul p)
    {
        var m = s.Market; double most = Hand(p, Families[p.Family], x.Job, false) * (x.Gear.Worn < 1 ? 1 : WornOut) * (c.Job == Job.Miller ? 0.25 : 1); Spot? ground = null;
        if (WildOf(c) is { } wild) { ground = GroundFor(s, wild, Day + _benches.IndexOf(x)); if (ground is not { } g) return null; most *= WildStock.Finds(wild, g.Stretch) * Tired(g.Far, c.Loads); }
        double done = most; foreach (var (w, n) in c.Takes) done = Math.Min(done, x.Stock[(int)w] / n); if (done < most * 0.05) return null;
        double part = done / most; if (ground is { } dug) done = WildStock.Take(WildOf(c)!.Value, dug.Stretch, done * Uses(c)) / Uses(c); if (done <= 0) return null;
        foreach (var (w, n) in c.Takes) { x.Stock[(int)w] = (float)Math.Max(0, x.Stock[(int)w] - n * done); m.UsedToday[(int)w] += n * done; }
        x.Gear.Worn += part / GearLasts; x.Gear.UsedOn = Day; var made = new List<string>();
        foreach (var (w, n) in c.Makes) { int had = x.Has(w); x.Stock[(int)w] += (float)(n * done); m.MadeToday[(int)w] += n * done; if (x.Has(w) > had) made.Add($"{x.Has(w) - had} {Named(w)}"); }
        m.WorkedToday++; Learn(p, x.Job); p.Doing = Doing.Work; p.Acting = x.Job; p.AtHome = false; p.At = Near(x.At, 1.2, p.Id + Day); return string.Join(", ", made);
    }
}
