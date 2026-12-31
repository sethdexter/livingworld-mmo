namespace LivingWorld.Sim;

/// <summary>Goods that would go on a stall at a market, and who near it has them cheap.</summary>
/// <param name="Family">Who sells them, <paramref name="Price"/> being what they ask for one.</param>
/// <param name="Sells">What one would go for on the stall.</param>
/// <param name="ADay">About how many of them a day the people there would take from one more stall.</param>
public readonly record struct Freight(Ware What, int Family, int Count, int Price, int Sells, double ADay);

/// <summary>What a stall of a player's could live on.</summary>
public sealed partial class Realm
{
    /// <summary>For how many days ahead a stall is filled.</summary>
    const double Stocked = 4;
    /// <summary>How far from their bench somebody would keep a stall, in metres.</summary>
    const double Nearby = 1500;

    /// <summary>About how many of a ware a day would go from one more stall at this market. Of food they buy whatever they are short of; for the rest they do not go looking. Most fell their own logs and make do with an old tool.</summary>
    public static double WouldGo(Market m, Ware w) => w == Ware.Log || Callings.Tool(w) ? m.Sold[(int)w] * 0.1 : m.Sold[(int)w] * 0.4 + (Callings.Food(w) && w != Ware.Flour ? m.Unmet[(int)w] * 0.5 : 0);
    /// <summary>What a thing would have to be on a stall for to go: a little under what others ask.</summary>
    public int GoesFor(Market m, Ware w)
    {
        double least = m.Price[(int)w]; foreach (int i in Places[m.Seat].Families) if (!Families[i].Gone && Families[i].Ask[(int)w] > 0 && Families[i].Stock[(int)w] >= 5) least = Math.Min(least, Families[i].Ask[(int)w]);
        return Math.Max(1, (int)(Math.Max(least, m.Price[(int)w] * 0.7) * 0.96));
    }
    static string Large(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];
    /// <summary>What a day at a stall here costs before anything is sold.</summary>
    public long StallCosts(Settlement s) => RentAt(s) + ClerkAsks(s);

    /// <summary>What somebody could buy from the households in and round a market and sell on a stall there for more, what would earn most first.</summary>
    public List<Freight> FreightFor(Settler who, Settlement seat)
    {
        var all = new List<Freight>(); var m = seat.Market; var from = WalkFrom(who, seat).Prepend(seat).SelectMany(p => p.Families).Where(i => !Families[i].Gone).SelectMany(i => Dealing(who, i).Where(b => b.Sells).Select(b => (Family: i, b))).ToList();
        foreach (var g in from.GroupBy(x => x.b.What))
        {
            double aDay = WouldGo(m, g.Key); if (aDay < 0.2) continue; int sells = GoesFor(m, g.Key), room = (int)Math.Ceiling(WouldGo(m, g.Key) * Stocked); 
            if (g.Where(x => x.b.Price < sells * 0.85).OrderByDescending(x => (sells - x.b.Price) * Math.Min(room, x.b.Count)).Select(x => (x.Family, x.b)).FirstOrDefault() is not { b.Count: > 0 } best) continue;
            if ((sells - best.b.Price) * Math.Min(aDay, Math.Min(room, best.b.Count) / Stocked) < 5) continue;
            all.Add(new(g.Key, best.Family, Math.Min(room, best.b.Count), best.b.Price, sells, WouldGo(m, g.Key)));
        }
        return all.OrderByDescending(f => (f.Sells - f.Price) * Math.Min(f.ADay, f.Count / Stocked)).ToList();
    }

    /// <summary>What of the goods somebody carries could go on a stall: what they do not need for themselves.</summary>
    public int ToSpare(Settler who, Ware w)
    {
        int has = who.Has(w); if (has == 0 || Callings.Service(w)) return 0; if (Callings.Tool(w)) return has - 1;
        if (_benches.Exists(x => x.Keeper == who && x.Lent < 0 && (Callings.Of(x.Job)!.Takes.Any(t => t.W == w) || !x.Gear.Ready && Callings.Of(x.Job)!.Kit.Any(k => k.W == w)))) return 0;
        // Grain is what they keep to eat, if they have it: everything else fetches more.
        if (w == Ware.Grain) return Math.Max(0, has - (int)Math.Ceiling(4 / Callings.Feeds[(int)w]));
        return Callings.Food(w) ? (int)Math.Min(has, Math.Max(0, Fare(who) - 4) / Callings.Feeds[(int)w]) : has;
    }
    /// <summary>What a stall at this market would bring them a day once the helper and the ground are paid: from what they make at a bench of their own near it, and from what they could buy round about and carry there.</summary>
    public double StallBrings(Settler who, Settlement seat, List<Freight> freight) => OwnGoods(who, seat) - StallCosts(seat) + freight.Take(3).Sum(f => (f.Sells * (1 - seat.Dues) - f.Price) * Math.Min(f.ADay, f.Count / Stocked));
    /// <summary>What a day's work at their own benches near a market would fetch on a stall there.</summary>
    double OwnGoods(Settler who, Settlement seat) => _benches.Where(x => x.Keeper == who && x.Lent < 0 && x.Gear.Ready && Map.Distance(x.At, seat.Centre) < Nearby).Sum(x => ADayOnAStall(who, seat, x.Job));
    // Less what the stuff for them costs: whoever sells half a day's work buys stuff for half a day.
    double ADayOnAStall(Settler who, Settlement seat, Job job)
    {
        var c = Callings.Of(job)!; double hand = HandAt(who, job), share = Math.Min(1, c.Makes.Max(k => WouldGo(seat.Market, k.W) / Math.Max(0.1, k.N * hand)));
        return c.Makes.Sum(k => Math.Min(WouldGo(seat.Market, k.W), k.N * hand) * GoesFor(seat.Market, k.W)) * (1 - seat.Dues) - share * c.Takes.Sum(t => t.N * hand * seat.Market.Price[(int)t.W]);
    }
    /// <summary>What the goods they made themselves and carry now would fetch at a market.</summary>
    double InHand(Settler who, Settlement seat) => _benches.Where(x => x.Keeper == who && x.Lent < 0).SelectMany(x => Callings.Of(x.Job)!.Makes).Select(k => k.W).Distinct().Sum(w => Math.Min(ToSpare(who, w) - (w == Ware.Plank && !_booths.Exists(b => b.Stands && b.Keeper == who) ? Math.Min(StallPlanks, who.Has(w)) : 0), WouldGo(seat.Market, w) * Stocked) * GoesFor(seat.Market, w));
    /// <summary>The market near here where a stall would bring them most, and what it would bring in a day. Null if there is none, or it would lose money at all of them.</summary>
    public (Settlement Seat, double ADay, List<Freight> Of)? StallFor(Settler who)
    {
        // Buying and selling alone seldom pays for a helper, and one bad week ruins whoever tries it. What they make themselves has to carry the stall.
        (Settlement, double, List<Freight>)? best = null; double most = 0;
        foreach (var s in Places.Where(s => s.Living && s.Market.Seat == s.Id && !Shuns(s, who) && _benches.Exists(x => x.Keeper == who && x.Lent < 0 && x.Gear.Ready && Map.Distance(x.At, s.Centre) < Nearby)))
        {
            double own = OwnGoods(who, s) - StallCosts(s); if (own < 10 || own <= most || InHand(who, s) < StallCosts(s) || who.Coins < StallCosts(s) * 3) continue; var of = FreightFor(who, s); most = own; best = (s, StallBrings(who, s, of), of);
        }
        return best;
    }

    /// <summary>The next thing to do for a stall, one after another under one name: the planks, the ground, somebody to mind it, goods on it, and what it has taken.</summary>
    (string What, string Why, Point To, long Pay)? StallAsks(Settler who, Point at)
    {
        var b = _booths.Where(b => (b.Stands || b.Reserved) && b.Keeper == who).MinBy(b => Map.Distance(b.Plot ?? Places[b.Place].Centre, at));
        if (b is { Reserved: true, Plot: { } plot }) return ("Build your stall", $"Press F at the plot with {StallPlanks} planks.", plot, 0);
        if (b == null)
        {
            if (StallFor(who) is not { } best || who.HeartOn != "stall" && best.ADay < 40) return null; var seat = best.Seat; int lacks = StallPlanks - who.Has(Ware.Plank); string pays = $"A stall there would bring about {best.ADay:N0} coins a day.";
            if (lacks <= 0 && GuardOf(seat.Id) is >= 0 and var asks && PermitAsked(who, asks) != null) return ($"Buy a permit to trade in {seat.Name}", $"{pays} The place is wary of strangers: a guard there sells the permit.", seat.Centre, 0);
            if (lacks <= 0) return ($"Take a stall in {seat.Name}", $"{pays} J buys the plot for {PlotPrice(seat):N0} coins. F builds the stall.", seat.Centre, 0);
            if (Cheapest(Ware.Plank, Places.Where(p => p.Living && !Shuns(p, who)).OrderBy(p => Map.Distance(p.Centre, at)).Take(3)) is not { } q || q.B.Price * lacks + StallCosts(seat) * 4 > who.Coins) return null;
            int n = Math.Min(lacks, q.B.Count); return ($"Buy {Counted(n, Ware.Plank)} from the {NameOf(Families[q.Family])} family", $"For a stall in {seat.Name}. {pays[(pays.IndexOf("would", StringComparison.Ordinal))..].Insert(0, "It ")} They ask {q.B.Price:N0} each.", HomeOf(Families[q.Family]), 0);
        }
        var s = Places[b.Place]; var m = s.Market; double far = Map.Distance(s.Centre, at); bool here = far < s.Streets.Reach + 100;
        long costs = StallCosts(s); double left = Callings.Goods.Sum(w => Math.Min(b.Has((Ware)w), WouldGo(m, (Ware)w)) * b.Ask((Ware)w));
        bool worth = b.Till + who.Coins >= costs * 3 && (left + InHand(who, s) >= costs); if (b.Clerk < 0 && worth) return ($"Find somebody to mind your stall in {s.Name}", $"You can also mind it yourself. It costs about {ClerkAsks(s):N0} coins a day out of the till, which holds {b.Till:N0}. F opens your stall.", b.Plot ?? s.Centre, 0);
        if (!b.Manned) return Shut();
        var plans = Plans(who, s); var mine = Callings.Goods.Select(w => (W: (Ware)w, N: Math.Min(ToSpare(who, (Ware)w), (int)Math.Ceiling(WouldGo(m, (Ware)w) * Stocked * 2) - b.Has((Ware)w)))).Where(x => x.N > 0 && !plans.Contains(x.W) && WouldGo(m, x.W) >= 0.2).OrderByDescending(x => x.N * GoesFor(m, x.W)).ToList();
        if (mine.Count > 0) return ($"Put your {string.Join(" and ", mine.Take(2).Select(x => Named(x.W)))} on the stall in {s.Name}", $"{string.Join(", ", mine.Take(2).Select(x => $"{Large(Named(x.W))} would go for about {GoesFor(m, x.W):N0}, {Math.Max(1, WouldGo(m, x.W)):0} a day"))}.", b.Plot ?? s.Centre, (long)mine.Sum(x => (double)x.N * GoesFor(m, x.W)));
        // What it is to earn in a day has to be on it first.
        if (left < costs * 2 && FreightFor(who, s).Where(f => f.Price * 2 <= who.Coins && b.Has(f.What) < f.ADay * 1.5).Cast<Freight?>().FirstOrDefault() is { } go)
        {
            int n = Math.Max(1, (int)Math.Min(go.Count, Math.Min(who.Coins / 2 / go.Price, who.RoomFor(go.What)))); var from = Families[go.Family];
            return ($"Buy {Counted(n, go.What)} from the {NameOf(from)} family", $"For your stall{(from.Place != s.Id ? $" in {s.Name}" : "")}. They ask {go.Price:N0} each, and it would go for about {go.Sells:N0}.{(from.Place != s.Id ? $" They live in {Places[from.Place].Name}." : "")}", HomeOf(from), (long)n * (go.Sells - go.Price));
        }
        long keep = costs * 3;
        if (b.Till > keep * 2 || who.Coins < 100 && b.Till > keep + 30) return ($"Fetch {b.Till - keep:N0} coins from your stall{(here ? "" : $" in {s.Name}")}", $"{(b.TookToday > 0 ? $"It took {b.TookToday:N0} yesterday. " : "")}The rest pays the helper and the ground for three days.", b.Plot ?? s.Centre, b.Till - keep);
        // Sold out is no reason to give it up while there is a bench near that fills it again.
        if (left < 1 && here && b.Till <= keep && (b.Till < costs || OwnGoods(who, s) <= costs)) return Shut();
        return null;

        (string, string, Point, long) Shut() => ($"Give up your stall in {s.Name}, or fill it", $"It costs {costs:N0} coins a day, and there is nothing on it now that would bring that in. You get the planks back.", b.Plot ?? s.Centre, 0);

        (int Family, Bargain B)? Cheapest(Ware w, IEnumerable<Settlement> among) => among.SelectMany(p => p.Families).Where(i => !Families[i].Gone).SelectMany(i => Dealing(who, i).Where(b => b.Sells && b.What == w && b.Price <= who.Coins).Select(b => (i, b))).OrderBy(x => x.b.Price).Select(x => ((int, Bargain)?)x).FirstOrDefault();
    }
}
