namespace LivingWorld.Sim;

/// <summary>What lies between two people who are trading: what one of them puts down, what they would have for it, and coins to make it even.</summary>
public sealed class Swap
{
    /// <summary>What they give and what they get, by <see cref="Ware"/>.</summary>
    public readonly int[] Gives = new int[Callings.Wares], Gets = new int[Callings.Wares];
    /// <summary>Coins they put down. Less than nothing is what they would be given.</summary>
    public long Coins;
    /// <summary>What else is agreed to with it, by <see cref="Term.Id"/>: a job, a bed, something made to order.</summary>
    public readonly List<string> Terms = new();
    public bool Empty => Coins == 0 && Terms.Count == 0 && Array.TrueForAll(Gives, n => n == 0) && Array.TrueForAll(Gets, n => n == 0);
    /// <summary>They ask for nothing in return.</summary>
    public bool Gift => Coins >= 0 && Terms.Count == 0 && Array.TrueForAll(Gets, n => n == 0) && !Empty;
    public void Clear() { Array.Clear(Gives); Array.Clear(Gets); Coins = 0; Terms.Clear(); }
}

/// <summary>What the other side makes of a swap: what is asked of them and what they are given for it, in coins, and why it cannot be done even if that is fair.</summary>
public readonly record struct Weighed(long Asked, long Given, string? No)
{
    /// <summary>What is still wanting, in coins. Less than nothing is what they are given over.</summary>
    public long Wanting => Asked - Given;
    public bool Fair => No == null && Wanting <= 0;
}

/// <summary>
/// One way of dealing with everybody. Whoever trades puts down goods, coins or both, and says what they would have for it. A household or a
/// stall reckons at the same prices it buys and sells at, and agrees once it is not the loser; what it has no use for counts for nothing. A
/// household with no coins can still trade what it has over for what it needs. Between two players there is no reckoning: they agree or not.
/// Nothing changes hands until all of it does.
/// </summary>
public sealed partial class Realm
{
    /// <summary>What a household would part with and what it would take, and for how much each, if nobody has to find the coins for it.</summary>
    public List<Bargain> Trading(Settler who, int family) => Dealing(who, family, true);

    /// <summary>What a household makes of it.</summary>
    public Weighed Weigh(Settler who, int family, Swap swap, Point? at = null) => Weigh(who, family, swap, swap.Terms.Count == 0 ? new() : Terms(who, family, at));
    /// <summary>The same, with what else it deals in already known.</summary>
    public Weighed Weigh(Settler who, int family, Swap swap, List<Term> terms)
    {
        var f = Families[family]; var wanted = Wanted(terms, swap, who, out string? no); long held = wanted.Sum(t => t.Job is { Measure: 0 } owed ? owed.Pay : 0), passes = wanted.Sum(t => Math.Max(0, t.Passes));
        var made = Weigh(who, Trading(who, family), Math.Max(0, f.Coins - held + wanted.Sum(t => Math.Max(0, -t.Passes))), swap); no = made.No ?? no;
        if (passes > 0 && f.Coins - held + Math.Max(0, swap.Coins) < passes) no ??= "They would have to find coins for that themselves. Give them coins for it.";
        if (who.Coins - Math.Max(0, swap.Coins) < 1 && wanted.Exists(t => t.About == Talk.Beds)) no ??= "You would have nothing left to pay for the bed.";
        var need = new int[Callings.Wares];
        foreach (var t in wanted)
        {
            if (t.Arm == Arm.None) continue;
            if (Forged.FirstOrDefault(q => q.Arm == t.Arm) is { Arm: not Arm.None } forged) { need[(int)Ware.Iron] += forged.Iron; need[(int)Ware.Log] += forged.Wood; }
            else if (Handworks.FirstOrDefault(h => h.Makes == t.Arm) is { } recipe) foreach (var (w, n) in recipe.Takes) need[(int)w] += n;
        }
        for (int w = 0; w < need.Length; w++) if (need[w] > 0 && f.Stock[w] - swap.Gets[w] < need[w]) no ??= "Their maker needs what you are taking to make that.";
        bool losesHorse = wanted.Exists(t => t.Id.StartsWith("sellhorse"));
        double load = who.Weight; for (int w = 0; w < swap.Gives.Length; w++) load += (swap.Gets[w] - swap.Gives[w]) * Settler.Heft((Ware)w);
        double limit = who.Limit - (losesHorse ? who.BySaddle : 0) + 0.01;
        if (swap.Gets.Any(n => n > 0) ? load > limit || !who.Bagged(swap.Gives, swap.Gets, losesHorse) : load > limit && load > who.Weight || losesHorse && !who.Bagged(swap.Gives, swap.Gets, true)) no ??= "You cannot carry all that.";
        return new(made.Asked + wanted.Sum(t => Math.Max(0, t.Price)), made.Given + wanted.Sum(t => Math.Max(0, -t.Price)), no);
    }
    /// <summary>What a stall of somebody else's makes of it. It takes in no more than its till is good for.</summary>
    public Weighed Weigh(Settler who, Booth stall, Swap swap) => Weigh(who, DealingAt(who, stall), Math.Max(0, stall.Books.Coins - stall.Wage), swap);
    static Weighed Weigh(Settler who, List<Bargain> all, long purse, Swap swap)
    {
        long asked = Math.Max(0, -swap.Coins), given = Math.Max(0, swap.Coins); string? no = null;
        for (int w = 0; w < swap.Gives.Length; w++)
        {
            if (swap.Gets[w] > 0) { var b = all.Find(b => (int)b.What == w && b.Sells); if (b.Count < swap.Gets[w]) no ??= $"They can spare no more than {b.Count} {Named((Ware)w)}."; asked += (long)swap.Gets[w] * b.Price; }
            if (swap.Gives[w] > 0) { var b = all.Find(b => (int)b.What == w && !b.Sells); given += (long)Math.Min(swap.Gives[w], b.Count) * b.Price; if (who.Has((Ware)w) < swap.Gives[w]) no ??= $"You do not have so much {Named((Ware)w)}."; }
        }
        if (swap.Coins > who.Coins) no ??= "You do not have so many coins."; if (-swap.Coins > purse) no ??= $"They have no more than {purse:N0} coins.";
        return new(asked, given, no);
    }

    /// <summary>Makes a swap with a household, if it is fair to them. Returns why not, or null once it is done.</summary>
    public string? Trade(Settler who, int family, Swap swap, Point? at = null)
    {
        if (!_settlers.Contains(who) || family < 0 || family >= Families.Count || Families[family] is not { Gone: false } f || Shuns(f, who)) return "They want nothing to do with you.";
        if (swap.Empty) return "Nothing has been put down."; var terms = swap.Terms.Count == 0 ? new() : Terms(who, family, at); var made = Weigh(who, family, swap, terms); if (!made.Fair) return made.No ?? "They would be the loser by it.";
        if (swap.Coins > 0 && Bites(who, f, swap.Coins) is { } bad) return bad;
        var prices = Trading(who, family); bool losesHorse = terms.Any(t => swap.Terms.Contains(t.Id) && t.Id.StartsWith("sellhorse")); if (!Fits(who, swap, losesHorse)) return "You cannot carry all that."; string? not = null; long short_ = 0;
        // Each of these is paid for by its own rule, dues and all, with coins that are lent for it. What was agreed for the whole is settled after.
        foreach (var t in terms.Where(t => swap.Terms.Contains(t.Id)).OrderBy(t => t.Job != null))
        {
            long loan = Math.Max(0, t.Price), had = who.Coins; who.Pay(loan); if (!t.Do()) { not = "Not all of it could be done after all. You have kept what that was to cost."; short_ += t.Price; }
            long paid = had + loan - who.Coins; who.Pay(paid - loan); f.Coins -= paid;
        }
        if (Pass(who, f, swap) is { } no)
        {
            if (swap.Terms.Count == 0) return no;
            long termsAsked = terms.Where(t => swap.Terms.Contains(t.Id)).Sum(t => t.Price) - short_;
            long pay = Math.Clamp(termsAsked, -f.Coins, who.Coins);
            who.Pay(-pay); f.Coins += pay; return no;
        }
        // What they had put by to use or to put on is used at once.
        for (int w = 0; w < swap.Gives.Length; w++) if (swap.Gives[w] > 0 && f.Due[w] >= 1) { float used = Math.Min(swap.Gives[w], (float)f.Due[w]); f.Due[w] -= used; f.Stock[w] -= used; }
        Reckon(who, f, Places[Places[f.Place].Market.Seat], swap, prices); who.Pay(short_); f.Coins -= short_;
        if (swap.Gift) { double worth = swap.Coins; for (int w = 0; w < swap.Gives.Length; w++) worth += swap.Gives[w] * Places[f.Place].Market.Price[w]; Thank(who, f, worth); } else Know(who, family);
        return not;
    }
    /// <summary>Makes a swap at somebody else's stall, if it is fair by what its keeper asks and gives.</summary>
    public string? Trade(Settler who, Booth stall, Swap swap)
    {
        if (!Serves(stall, who)) return "They want nothing to do with you."; if (swap.Empty) return "Nothing has been put down."; var made = Weigh(who, stall, swap); if (!made.Fair) return made.No ?? "They would be the loser by it.";
        var prices = DealingAt(who, stall); double more = 0; for (int w = 0; w < swap.Gives.Length; w++) { if (swap.Gives[w] > prices.Find(b => (int)b.What == w && !b.Sells).Count) return $"The stall has no use for so much {Named((Ware)w)}."; more += (swap.Gives[w] - swap.Gets[w]) * Callings.Weighs[w]; }
        if (stall.Weight + more > Booth.Holds) return "The stall will not hold so much."; if (swap.Coins > 0 && stall.Clerk >= 0 && Bites(who, Families[Souls[stall.Clerk].Family], swap.Coins) is { } bad) return bad; if (Pass(who, stall.Books, swap) is { } no) return no;
        var s = Places[stall.Place]; for (int w = 0; w < swap.Gives.Length; w++) if (swap.Gives[w] > 0 && stall.Books.Ask[w] == 0) stall.Books.Ask[w] = Math.Max(1, (int)(s.Market.Price[w] * 1.2));
        Reckon(who, stall.Books, s, swap, prices); if (stall.Clerk >= 0) Know(who, Souls[stall.Clerk].Family); stall.Keeper.Touch(); return null;
    }

    static bool Fits(Settler who, Swap swap, bool losesHorse = false)
    {
        if (losesHorse && !who.Bagged(swap.Gives, swap.Gets, true)) return false;
        double load = who.Weight; bool more = false; for (int w = 0; w < swap.Gives.Length; w++) { load += (swap.Gets[w] - swap.Gives[w]) * Settler.Heft((Ware)w); if (swap.Gets[w] == 0) continue; more = true; if (Callings.Service((Ware)w)) return false; }
        return !more || load <= who.Limit - (losesHorse ? who.BySaddle : 0) && who.Bagged(swap.Gives, swap.Gets, losesHorse) && who.Has(Ware.Beast) - swap.Gives[(int)Ware.Beast] + swap.Gets[(int)Ware.Beast] <= Settler.OnTheRope;
    }

    /// <summary>The goods go from hand to hand, all of them or none.</summary>
    static string? Pass(Settler who, Family f, Swap swap)
    {
        int n = swap.Gives.Length; for (int w = 0; w < n; w++) if (swap.Gives[w] > who.Has((Ware)w)) return $"You do not have so much {Named((Ware)w)}.";
        for (int w = 0; w < n; w++) if (swap.Gives[w] > 0) who.Spend((Ware)w, swap.Gives[w]);
        for (int w = 0; w < n; w++)
        {
            if (swap.Gets[w] == 0) continue; int took = who.Take((Ware)w, swap.Gets[w]); if (took == swap.Gets[w]) continue;
            if (took > 0) who.Spend((Ware)w, took); for (int k = 0; k < w; k++) if (swap.Gets[k] > 0) who.Spend((Ware)k, swap.Gets[k]); for (int k = 0; k < n; k++) if (swap.Gives[k] > 0) who.Take((Ware)k, swap.Gives[k]);
            return "You cannot carry all that.";
        }
        for (int w = 0; w < n; w++) f.Stock[w] += swap.Gives[w] - swap.Gets[w]; return null;
    }
    /// <summary>The coins follow the goods, less the market's dues on what was paid for them, and the market hears what was bought.</summary>
    void Reckon(Settler who, Family f, Settlement s, Swap swap, List<Bargain> prices)
    {
        long goods = 0, back = 0;
        foreach (var b in prices)
        {
            int k = (int)b.What, n = b.Sells ? swap.Gets[k] : Math.Min(swap.Gives[k], b.Count); if (n <= 0) continue;
            if (b.Sells) Sold(f, b.What); if (b.Sells) goods += (long)n * b.Price; else back += (long)n * b.Price; s.Market.SoldToday[k] += n; s.Market.PaidToday[k] += (long)n * b.Price;
        }
        long pays = Math.Max(0, swap.Coins), gets = Math.Max(0, -swap.Coins), dueOn = Math.Min(pays, goods), due = Math.Min(gets, back); who.Pay(-pays); f.Coins -= gets;
        long got = pays - dueOn + (dueOn > 0 ? Levy(s, dueOn) : 0); f.Coins += got; f.Took += dueOn > 0 ? got : 0; who.Pay(gets - due + (due > 0 ? Levy(s, due) : 0));
    }

    /// <summary>
    /// Two players put things into each other's hands at once: each gives what they have put down, and gets what the other has. What a swap
    /// says of getting is not looked at. Returns why not, or null once it is done.
    /// </summary>
    public string? Trade(Settler a, Swap ofA, Settler b, Swap ofB)
    {
        if (!Beside(a, b)) return "You are too far from each other."; SortPurse(a, a.Stood); SortPurse(b, b.Stood); if (ofA.Empty && ofB.Empty) return "Nothing has been put down."; int n = ofA.Gives.Length;
        foreach (var (who, swap) in new[] { (a, ofA), (b, ofB) }) { if (swap.Coins < 0 || swap.Coins > who.Coins) return "One of you does not have so many coins."; for (int w = 0; w < n; w++) if (who.Has((Ware)w) < swap.Gives[w]) return "One of you no longer has all that."; }
        for (int w = 0; w < n; w++) { if (ofA.Gives[w] > 0) a.Spend((Ware)w, ofA.Gives[w]); if (ofB.Gives[w] > 0) b.Spend((Ware)w, ofB.Gives[w]); }
        int[] gotA = new int[n], gotB = new int[n]; bool all = true; for (int w = 0; w < n; w++) { if (ofB.Gives[w] > 0) all &= (gotA[w] = a.Take((Ware)w, ofB.Gives[w])) == ofB.Gives[w]; if (ofA.Gives[w] > 0) all &= (gotB[w] = b.Take((Ware)w, ofA.Gives[w])) == ofA.Gives[w]; }
        if (!all)
        {
            for (int w = 0; w < n; w++) { if (gotA[w] > 0) a.Spend((Ware)w, gotA[w]); if (gotB[w] > 0) b.Spend((Ware)w, gotB[w]); }
            for (int w = 0; w < n; w++) { if (ofA.Gives[w] > 0) a.Take((Ware)w, ofA.Gives[w]); if (ofB.Gives[w] > 0) b.Take((Ware)w, ofB.Gives[w]); } return "One of you cannot carry all that.";
        }
        var ofAs = a.Unpocket(ofA.Coins); var ofBs = b.Unpocket(ofB.Coins); a.Pocket(ofBs); b.Pocket(ofAs); return null;
    }
}
