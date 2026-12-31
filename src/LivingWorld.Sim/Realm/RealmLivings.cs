namespace LivingWorld.Sim;

/// <summary>What a day at a craft would come to for one person in one village today, by what the households there ask and give.</summary>
/// <param name="Family">Whose bench stands idle and could be had for the day, or -1 if nobody's does.</param>
/// <param name="Hire">What they want for it.</param>
/// <param name="Share">How much of a day's work there is coin and stuff for, from 0 to 1.</param>
/// <param name="Gain">What is left when the bench and the stuff are paid for.</param>
public readonly record struct Living(Job Job, int Family, long Hire, double Share, long Stuff, long Sells, long Gain);

/// <summary>What each craft would bring somebody here, what they need for the bench they have today, and who would buy what they carry.</summary>
public sealed partial class Realm
{
    /// <summary>To how many doors somebody would carry a day's work before they called it a day.</summary>
    const int Doors = 4;
    /// <summary>How many days ahead somebody looks who thinks of setting up in a craft.</summary>
    const double Weeks = 20;
    /// <summary>How far over what a thing is worth its price is likely to stay.</summary>
    const double Dear = 1.3;

    /// <summary>What a day's work of theirs comes to at a craft, beside that of a master with good gear.</summary>
    static double HandAt(Settler who, Job job) => who.CraftSkill(job) * Able(who) * (job == Job.Miller ? 0.25 : 1);

    /// <summary>What a day at each craft would bring them in this village, the best first. It is only ever what the households would really give.</summary>
    public List<Living> LivingsHere(Settler who, Settlement s, double share = 1)
    {
        var all = new List<Living>(); var deals = s.Families.Where(i => !Families[i].Gone).Select(i => (Family: i, All: Dealing(who, i))).ToList(); var offers = deals.SelectMany(d => d.All).Where(b => !b.Sells).ToList(); var idle = BenchesToHire(who, s.Centre);
        foreach (var c in OwnCrafts)
        {
            if (WildOf(c) != null) continue; var at = idle.FirstOrDefault(b => b.Job == c.Job); int family = at.Price > 0 ? at.Family : -1; Living best = default; double hand = HandAt(who, c.Job);
            foreach (double part in new[] { 1, 0.75, 0.5, 0.25 })
            {
                if (part > share + 0.01) continue; double stuff = 0; bool can = true;
                foreach (var (w, n) in c.Takes)
                {
                    int left = Math.Max(0, (int)Math.Ceiling(n * hand * part) - who.Has(w));
                    foreach (var b in deals.SelectMany(d => d.All).Where(b => b.Sells && b.What == w).OrderBy(b => b.Price)) { if (left <= 0) break; int k = Math.Min(left, b.Count); stuff += (double)k * b.Price; left -= k; } can &= left <= 0;
                }
                if (!can || stuff + at.Price > who.Coins) continue;
                double sells = c.Makes.Sum(m => { int by = who.Has(m.W); return Fetches(offers, m.W, by + (int)(m.N * hand * part)) - Fetches(offers, m.W, by); });
                long gain = (long)(sells - stuff - at.Price); if (best.Share == 0 || gain > best.Gain) best = new(c.Job, family, at.Price, part, (long)stuff, (long)sells, gain);
            }
            if (best.Share > 0) all.Add(best);
        }
        return all.OrderByDescending(x => x.Gain).ToList();
    }
    /// <summary>What so many of a ware would fetch at the few doors that give most for it. The more somebody has by them already, the less another is worth.</summary>
    static double Fetches(IEnumerable<Bargain> offers, Ware what, int count)
    {
        double sum = 0; foreach (var b in offers.Where(b => !b.Sells && b.What == what).OrderByDescending(b => b.Price).Take(Doors)) { int k = Math.Min(count, b.Count); if (k <= 0) break; sum += (double)k * b.Price; count -= k; }
        return sum;
    }
    /// <summary>Whether anybody in this village, or a walk away from it, would give more for another day's work at that bench than the stuff for it costs. False once they have made more than anybody wants.</summary>
    bool WorthMaking(Settler who, Bench x, Settlement s)
    {
        if (!x.Gear.Ready) return true; var c = Callings.Of(x.Job)!; double hand = HandAt(who, x.Job) * Math.Max(0.25, who.DayLeft(Day)), costs = c.Takes.Sum(t => Math.Max(0, t.N * hand - who.Has(t.W) - x.Stock[(int)t.W]) * s.Market.Price[(int)t.W]);
        bool At(Settlement to) { var all = to.Families.Where(i => !Families[i].Gone).SelectMany(i => Dealing(who, i)).ToList(); return c.Makes.Sum(m => { int by = who.Has(m.W) + (int)x.Stock[(int)m.W]; return Fetches(all, m.W, by + Math.Max(1, (int)(m.N * hand))) - Fetches(all, m.W, by); }) > costs; }
        return At(s) || WalkFrom(who, s).Any(At);
    }
    /// <summary>The villages somebody would carry goods to from here, the nearest first.</summary>
    IEnumerable<Settlement> WalkFrom(Settler who, Settlement here) => Places.Where(s => s.Living && s != here && !Shuns(s, who) && Map.Distance(s.Centre, here.Centre) < Carries).OrderBy(s => Map.Distance(s.Centre, here.Centre)).Take(4);
    /// <summary>So many days in words, and never none.</summary>
    public static string ADays(double n) => n < 1.5 ? "1 day" : $"{n:0} days";
    static string Makings(Livelihood c) => string.Join(" and ", c.Makes.Select(m => Named(m.W)));

    /// <summary>How much of what the rest of the day takes is enough to stay at the bench for.</summary>
    const double NearlyAll = 0.8;
    /// <summary>What somebody at a craft still has to fetch for the rest of today, and who has it cheapest. Null if they have what they need or nobody has it.</summary>
    (Ware What, int Count, int Family, int Price)? StuffFor(Settler who, Bench x, Settlement s)
    {
        var c = Callings.Of(x.Job)!; double most = who.DayLeft(Day) * HandAt(who, x.Job);
        foreach (var (w, n) in x.Gear.Ready ? c.Takes.Select(t => (t.W, N: Math.Ceiling(t.N * most) - x.Stock[(int)t.W])) : Lacks(x).Select(l => (l.W, N: (double)l.N)))
        {
            int lacks = (int)Math.Ceiling(n - 0.01) - who.Has(w); if (lacks <= 0) continue;
            // They get better as they work, and use a little more. Nobody leaves the bench for the last crumb.
            if (x.Gear.Ready && who.Has(w) + x.Stock[(int)w] >= (n + x.Stock[(int)w]) * NearlyAll) continue;
            if (s.Families.Where(i => !Families[i].Gone).SelectMany(i => Dealing(who, i).Where(b => b.Sells && b.What == w && b.Count > 0 && b.Price <= who.Coins).Select(b => (i, b))).OrderBy(q => q.b.Price).FirstOrDefault() is { b.Count: > 0 } q) return (w, Math.Min(lacks, Math.Min(q.b.Count, (int)(who.Coins / Math.Max(1, q.b.Price)))), q.i, q.b.Price);
        }
        return null;
    }
    /// <summary>The same day when the price is what it usually comes back to. A village short of flour gives five times its worth today, but not for long.</summary>
    public static Living Steady(Living l, Settlement s)
    {
        var makes = Callings.Of(l.Job)!.Makes; double part = makes.Sum(m => m.N * Math.Min(s.Market.Price[(int)m.W], s.Market.Worth[(int)m.W] * Dear)) / Math.Max(0.01, makes.Sum(m => m.N * s.Market.Price[(int)m.W])); long sells = (long)(l.Sells * Math.Min(1, part));
        return l with { Sells = sells, Gain = l.Gain - l.Sells + sells };
    }
    /// <summary>The craft they would set up in here with gear of their own: what pays best, and rather what they have begun to gather for. Null if nothing would.</summary>
    Living? SetsUpAs(Settler who, Settlement s)
    {
        double Has(Living l) { var kit = Callings.Of(l.Job)!.Kit; return kit.Average(k => Math.Min(1, who.Has(k.W) / Math.Ceiling(k.N))); }
        // What it comes to in the first weeks, with the days that go into the gear and the price of what it is made of.
        double Comes(Living l) { var c = Callings.Of(l.Job)!; return (l.Gain + l.Hire) * Lasts(c) * Math.Max(0, Weeks - c.KitDays / 0.7 / Able(who)) - Costs(l); }
        // The gear, and a tool left over to work with.
        double Costs(Living l) => Callings.Of(l.Job)!.Kit.Concat(Callings.ToolsOf(l.Job).Where(t => !who.HasTool(t)).Select(t => (W: t, N: 1.0))).GroupBy(k => k.W).Sum(k => Math.Max(0, Math.Ceiling(k.Sum(x => x.N)) - who.Has(k.Key)) * s.Market.Price[(int)k.Key]) * 1.2;
        // It brings nothing until it stands. Whoever cannot eat until then, and buy the first day's stuff, had better earn some more first.
        double Until(Living l) => l.Stuff + Math.Max(0, Callings.Of(l.Job)!.KitDays / 0.7 / Able(who) + 4 - Fare(who)) * s.Market.Plain;
        // One day's work finds buyers more easily than twenty: what the village goes through in a day, and is short of, says how long it lasts.
        double Lasts(Livelihood c) => Math.Min(1, c.Makes.Max(m => (s.Market.Sold[(int)m.W] * 0.5 + s.Market.Unmet[(int)m.W]) / Math.Max(0.5, m.N * HandAt(who, c.Job))));
        // Whoever has their heart on a stall looks first for a craft that could keep one.
        double Keeps(Living l) => who.HeartOn == "stall" && ADayOnAStall(who, s, l.Job) - StallCosts(s) >= 10 ? 2 : 1;
        return LivingsHere(who, s).Select(l => Steady(l, s)).Where(l => l.Gain + l.Hire >= 15 && Comes(l) > 0 && Costs(l) + Until(l) <= who.Coins).OrderByDescending(l => Comes(l) * (1 + 2 * Math.Max(0, Has(l))) * Keeps(l)).Cast<Living?>().FirstOrDefault();
    }
    /// <summary>What they still have to buy before they can put that gear together here, and who has it. What is null they have, or nobody sells.</summary>
    (Ware What, int Count, int Family, int Price)? KitFor(Settler who, Livelihood c, Settlement s)
    {
        foreach (var (w, n) in c.Kit)
        {
            int lacks = (int)Math.Ceiling(n) - who.Has(w); if (lacks <= 0) continue;
            if (s.Families.Where(i => !Families[i].Gone).SelectMany(i => Dealing(who, i).Where(b => b.Sells && b.What == w && b.Count > 0 && b.Price <= who.Coins).Select(b => (i, b))).OrderBy(q => q.b.Price).FirstOrDefault() is { b.Count: > 0 } q) return (w, Math.Min(lacks, Math.Min(q.b.Count, (int)(who.Coins / Math.Max(1, q.b.Price)))), q.i, q.b.Price);
        }
        return null;
    }
    /// <summary>Somewhere in a village with room for a workshop, as near the middle as it can be had.</summary>
    Point? RoomForShop(Settler who, Settlement s) { for (int i = 0; i < 260; i++) { double r = 6 + i * 0.35; var p = new Point(s.Centre.X + r * Math.Cos(i * 2.4), s.Centre.Y + r * Math.Sin(i * 2.4)); if (PlaceAt(p) == s && NoShop(who, p) == null && Tread.At(p) < Path && !Houses.Any(h => !h.Gone && h.Pitch.Covers(p, 1.5))) return p; } return null; }

    /// <summary>Whether they have enough by them for a spell at it.</summary>
    static bool CanWork(Settler who, Bench x) => x.Gear.Ready ? Callings.Of(x.Job)!.Takes.All(t => x.Stock[(int)t.W] + who.Has(t.W) >= t.N * HandAt(who, x.Job) * ASpell * 0.1) : Lacks(x).All(l => who.Has(l.W) >= l.N);

    /// <summary>Whether somebody means to live by what they make. Whoever wants a stall does too: there is seldom a living in only buying and selling.</summary>
    static bool WantsTrade(Settler who) => who.HeartOn is "trade" or "stall";
    /// <summary>What they are gathering for gear of their own, and will not part with.</summary>
    HashSet<Ware> Plans(Settler who, Settlement s) => WantsTrade(who) && who.Coins >= 50 && !_benches.Exists(b => b.Keeper == who && b.Lent < 0) && SetsUpAs(who, s) is { } up ? Callings.Of(up.Job)!.Kit.Select(k => k.W).ToHashSet() : new();

    /// <summary>The household here that would give most for what they carry and can spare, and what for.</summary>
    (int Family, long Coins, List<(Ware What, int Count)> For)? Buyer(Settler who, Settlement s)
    {
        (int, long, List<(Ware, int)>)? best = null; double fare = Fare(who);
        var plans = Plans(who, s);
        foreach (int i in s.Families) if (!Families[i].Gone)
        {
            long sum = 0; var what = new List<(Ware, int)>(); long purse = Families[i].Coins;
            foreach (var b in Dealing(who, i)) if (!b.Sells && Spares(b.What) is > 0 and var n) { int k = (int)Math.Min(Math.Min(n, b.Count), purse / Math.Max(1, b.Price)); if (k <= 0) continue; sum += (long)k * b.Price; purse -= (long)k * b.Price; what.Add((b.What, k)); }
            if (sum > (best?.Item2 ?? 0)) best = (i, sum, what);
        }
        return best;

        // They keep a tool, something to eat, and what their own plans want.
        int Spares(Ware w)
        {
            int has = who.Has(w); if (has == 0) return 0; if (plans.Contains(w)) return 0; if (Callings.Tool(w)) return has - 1; if (w == Ware.Grain && HoldingOf(who) is { Strips.Count: > 0 }) return 0; if (who.HeartOn == "roof" && w is Ware.Plank or Ware.Hide or Ware.Cloth && who.HeartOn == "roof") return 0;
            if (_benches.Exists(x => x.Keeper == who && (x.Lent < 0 || x.PaidOn == Day) && (Callings.Of(x.Job)!.Takes.Any(t => t.W == w) || !x.Gear.Ready && Callings.Of(x.Job)!.Kit.Any(k => k.W == w)))) return 0;
            return Callings.Food(w) ? (int)Math.Min(has, Math.Max(0, fare - 8) / Callings.Feeds[(int)w]) : has;
        }
    }
}
