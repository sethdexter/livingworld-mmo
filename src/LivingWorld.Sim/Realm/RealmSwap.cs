namespace LivingWorld.Sim;

/// <summary>What lies between two people who are trading: what one of them puts down, what they would have for it, and coins to make it even.</summary>
public sealed class Swap
{
    /// <summary>What they give and what they get, by <see cref="Ware"/>.</summary>
    public readonly int[] Gives = new int[(int)Ware.Building], Gets = new int[(int)Ware.Building];
    /// <summary>Coins they put down. Less than nothing is what they would be given.</summary>
    public long Coins;
    /// <summary>What else is agreed to with it, by <see cref="Term.Id"/>: a job, a bed, something made to order.</summary>
    public readonly List<string> Terms = new();
    public bool Empty => Coins == 0 && Terms.Count == 0 && Array.TrueForAll(Gives, n => n == 0) && Array.TrueForAll(Gets, n => n == 0);
    /// <summary>They ask for nothing in return.</summary>
    public bool Gift => Coins >= 0 && Terms.Count == 0 && Array.TrueForAll(Gets, n => n == 0) && !Empty;
    public void Clear() { Array.Clear(Gives); Array.Clear(Gets); Coins = 0; Terms.Clear(); }
}

/// <summary>Something a household deals in that is neither goods nor coins: work it needs done, a bed for the night, an arm its smith would make.</summary>
/// <param name="Yours">Whether it is the player who gives it, as a job is their work.</param>
/// <param name="Price">What it costs at once, in coins. What is paid later, by the night or when the work is done, is only in the words.</param>
public sealed record Term(string Id, string Name, string Worth, bool Yours, long Price, RealmJob? Job = null, Arm Arm = Arm.None);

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
    public Weighed Weigh(Settler who, int family, Swap swap) => Weigh(who, family, swap, swap.Terms.Count == 0 ? new() : Terms(who, family));
    /// <summary>The same, with what else it deals in already known.</summary>
    public Weighed Weigh(Settler who, int family, Swap swap, List<Term> terms)
    {
        var f = Families[family]; var wanted = swap.Terms.Select(id => terms.Find(t => t.Id == id)).ToList(); long held = wanted.Sum(t => t?.Job?.Pay ?? 0);
        var made = Weigh(who, Trading(who, family), Math.Max(0, f.Coins - held), swap); string? no = made.No; if (wanted.Contains(null)) no ??= "Something you asked for is no longer to be had.";
        if (who.Coins - Math.Max(0, swap.Coins) < 1 && wanted.Exists(t => t?.Id == "bed")) no ??= "You would have nothing left to pay for the bed.";
        foreach (var t in wanted) if (t is { Arm: not Arm.None }) { var (_, iron, wood, _) = Forged.First(q => q.Arm == t.Arm); if (f.Stock[(int)Ware.Tool] - swap.Gets[(int)Ware.Tool] < iron || f.Stock[(int)Ware.Log] - swap.Gets[(int)Ware.Log] < wood) no ??= "Their smith needs what you are taking to make that."; }
        return new(made.Asked + wanted.Sum(t => t?.Price ?? 0), made.Given, no);
    }
    /// <summary>What else a household has to offer somebody, or wants of them, today.</summary>
    public List<Term> Terms(Settler who, int family)
    {
        var all = new List<Term>(); if (family < 0 || family >= Families.Count || Families[family] is not { Gone: false } f || Shuns(f, who)) return all;
        foreach (var j in Board(f.Place)) if (j.Client == family && WhyNot(who, j, listed: true) == null) all.Add(new($"job.{(int)j.Kind}.{(int)j.What}.{j.Target}.{j.Count}.{j.Pay}", j.Text, $"they pay {j.Pay:N0} when it is done, within {j.Days} days", true, 0, j));
        if (who.Bed != family && Beds(who, f.Place).FirstOrDefault(b => b.Family == family) is { Price: > 0 } bed) all.Add(new("bed", "A bed from tonight", $"{bed.Price:N0} a night, until you leave it", false, 0));
        foreach (var x in Forges(who, family)) all.Add(new($"arm.{(int)x.Arm}", Combat.Of(x.Arm).Name, $"made by their smith for {x.Price:N0}", false, x.Price, null, x.Arm));
        return all;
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
    public string? Trade(Settler who, int family, Swap swap)
    {
        if (!_settlers.Contains(who) || family < 0 || family >= Families.Count || Families[family] is not { Gone: false } f || Shuns(f, who)) return "They want nothing to do with you.";
        if (swap.Empty) return "Nothing has been put down."; var terms = swap.Terms.Count == 0 ? new() : Terms(who, family); var made = Weigh(who, family, swap, terms); if (!made.Fair) return made.No ?? "They would be the loser by it.";
        var prices = Trading(who, family); var agreed = terms.Where(t => swap.Terms.Contains(t.Id)).ToList(); var taken = new List<Undertaking>();
        // Work first, since what is handed over may be the very thing somebody was to be sent for. It is as if never taken if the rest falls through.
        foreach (var t in agreed) if (t.Job != null) { if (TakeJob(who, t.Job) is { } job) taken.Add(job); else return Undo("You have as many jobs in hand as you can see to."); }
        if (Pass(who, f, swap) is { } no) return Undo(no);
        string Undo(string why) { foreach (var t in taken) { f.Coins += t.Held; _tasks.Remove(t); } who.Touch(); return why; }
        // What they had put by to use or to put on is used at once.
        for (int w = 0; w < swap.Gives.Length; w++) if (swap.Gives[w] > 0 && f.Due[w] >= 1) { float used = Math.Min(swap.Gives[w], (float)f.Due[w]); f.Due[w] -= used; f.Stock[w] -= used; }
        Reckon(who, f, Places[Places[f.Place].Market.Seat], swap, prices, agreed.Sum(t => t.Price));
        foreach (var t in agreed) if (t.Arm != Arm.None) { var (_, iron, wood, _) = Forged.First(q => q.Arm == t.Arm); f.Stock[(int)Ware.Tool] -= iron; f.Stock[(int)Ware.Log] -= wood; who.Gain(t.Arm); } else if (t.Id == "bed" && !TakeBed(who, family)) return "They cannot take you in now. The rest is done.";
        if (swap.Gift) { double worth = swap.Coins; for (int w = 0; w < swap.Gives.Length; w++) worth += swap.Gives[w] * Places[f.Place].Market.Price[w]; Thank(who, f, worth); } else Know(who, family);
        return null;
    }
    /// <summary>Makes a swap at somebody else's stall, if it is fair by what its keeper asks and gives.</summary>
    public string? Trade(Settler who, Booth stall, Swap swap)
    {
        if (!Serves(stall, who)) return "They want nothing to do with you."; if (swap.Empty) return "Nothing has been put down."; var made = Weigh(who, stall, swap); if (!made.Fair) return made.No ?? "They would be the loser by it.";
        var prices = DealingAt(who, stall); double more = 0; for (int w = 0; w < swap.Gives.Length; w++) { if (swap.Gives[w] > prices.Find(b => (int)b.What == w && !b.Sells).Count) return $"The stall has no use for so much {Named((Ware)w)}."; more += (swap.Gives[w] - swap.Gets[w]) * Callings.Weighs[w]; }
        if (stall.Weight + more > Booth.Holds) return "The stall will not hold so much."; if (Pass(who, stall.Books, swap) is { } no) return no;
        var s = Places[stall.Place]; for (int w = 0; w < swap.Gives.Length; w++) if (swap.Gives[w] > 0 && stall.Books.Ask[w] == 0) stall.Books.Ask[w] = Math.Max(1, (int)(s.Market.Price[w] * 1.2));
        Reckon(who, stall.Books, s, swap, prices); Know(who, Souls[stall.Clerk].Family); stall.Keeper.Touch(); return null;
    }

    /// <summary>The goods go from hand to hand, all of them or none.</summary>
    static string? Pass(Settler who, Family f, Swap swap)
    {
        int n = swap.Gives.Length; for (int w = 0; w < n; w++) if (swap.Gives[w] > 0) who.Spend((Ware)w, swap.Gives[w]);
        for (int w = 0; w < n; w++)
        {
            if (swap.Gets[w] == 0) continue; int took = who.Take((Ware)w, swap.Gets[w]); if (took == swap.Gets[w]) continue;
            if (took > 0) who.Spend((Ware)w, took); for (int k = 0; k < w; k++) if (swap.Gets[k] > 0) who.Spend((Ware)k, swap.Gets[k]); for (int k = 0; k < n; k++) if (swap.Gives[k] > 0) who.Take((Ware)k, swap.Gives[k]);
            return "You cannot carry all that.";
        }
        for (int w = 0; w < n; w++) f.Stock[w] += swap.Gives[w] - swap.Gets[w]; return null;
    }
    /// <summary>The coins follow the goods, less the market's dues on what was paid for them, and the market hears what was bought.</summary>
    void Reckon(Settler who, Family f, Settlement s, Swap swap, List<Bargain> prices, long made = 0)
    {
        long goods = made, back = 0;
        foreach (var b in prices)
        {
            int k = (int)b.What, n = b.Sells ? swap.Gets[k] : Math.Min(swap.Gives[k], b.Count); if (n <= 0) continue;
            if (b.Sells) goods += (long)n * b.Price; else back += (long)n * b.Price; s.Market.SoldToday[k] += n; s.Market.PaidToday[k] += (long)n * b.Price;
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
        if (!Beside(a, b)) return "You are too far from each other."; if (ofA.Empty && ofB.Empty) return "Nothing has been put down."; int n = ofA.Gives.Length;
        foreach (var (who, swap) in new[] { (a, ofA), (b, ofB) }) { if (swap.Coins < 0 || swap.Coins > who.Coins) return "One of you does not have so many coins."; for (int w = 0; w < n; w++) if (who.Has((Ware)w) < swap.Gives[w]) return "One of you no longer has all that."; }
        for (int w = 0; w < n; w++) { if (ofA.Gives[w] > 0) a.Spend((Ware)w, ofA.Gives[w]); if (ofB.Gives[w] > 0) b.Spend((Ware)w, ofB.Gives[w]); }
        int[] gotA = new int[n], gotB = new int[n]; bool all = true; for (int w = 0; w < n; w++) { if (ofB.Gives[w] > 0) all &= (gotA[w] = a.Take((Ware)w, ofB.Gives[w])) == ofB.Gives[w]; if (ofA.Gives[w] > 0) all &= (gotB[w] = b.Take((Ware)w, ofA.Gives[w])) == ofA.Gives[w]; }
        if (!all)
        {
            for (int w = 0; w < n; w++) { if (gotA[w] > 0) a.Spend((Ware)w, gotA[w]); if (gotB[w] > 0) b.Spend((Ware)w, gotB[w]); }
            for (int w = 0; w < n; w++) { if (ofA.Gives[w] > 0) a.Take((Ware)w, ofA.Gives[w]); if (ofB.Gives[w] > 0) b.Take((Ware)w, ofB.Gives[w]); } return "One of you cannot carry all that.";
        }
        a.Pay(ofB.Coins - ofA.Coins); b.Pay(ofA.Coins - ofB.Coins); return null;
    }
}
