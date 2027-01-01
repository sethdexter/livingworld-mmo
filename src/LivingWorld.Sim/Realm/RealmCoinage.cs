namespace LivingWorld.Sim;

/// <summary>
/// So much of what people pay with. What everything is reckoned in (a household's or a player's Coins) is only a sum; this is what the sum is
/// made of: cloth and hides put by as money, silver by weight, or struck coin of one mint, with how much silver is truly in each.
/// </summary>
public sealed class Money
{
    public const int Silver = -1, FirstMint = 100;
    /// <summary>A ware put by as money, silver by weight, or a mint's number and <see cref="FirstMint"/>.</summary>
    public int Of; public long Count;
    /// <summary>The silver in one, against what it passes for. Clipping and false striking make it less.</summary>
    public double Fine = 1;
    /// <summary>Struck by somebody else under that mint's stamp.</summary>
    public bool False;
    /// <summary>Whoever carries it has weighed it and knows.</summary>
    public bool Weighed;
    public bool Coin => Of >= FirstMint; public int Mint => Of - FirstMint; public bool Goods => Of >= 0 && !Coin;
}

/// <summary>Somebody who strikes coin: a household with a mint of its own, or a player at their own forge. The stamp is worth what people make of it.</summary>
public sealed class Mint
{
    public int Id, Place, Began, Family = -1, Work = -1; public Settler? Keeper; public string Name = "";
    /// <summary>The silver it puts into each coin, and how many it has struck.</summary>
    public double Standard = 0.95; public long Struck; public int StruckOn = -1;
    /// <summary>Its own village has forbidden it, for bad coin.</summary>
    public bool Shut;
}

/// <summary>Money in the ground. Whoever dug it in knows where; anybody sees where the earth has lately been turned.</summary>
public sealed class Hoard { public Settler Of = null!; public Point At; public int Day; public readonly List<Money> Lots = new(); public long Coins => Lots.Sum(l => l.Count); }

public sealed partial class Market
{
    List<Money>? _pool; Dictionary<int, double>? _trust;      // a land kept from before has none
    /// <summary>What the money of everybody who deals here is made of.</summary>
    public List<Money> Pool => _pool ??= new();
    internal Dictionary<int, double> Trusted => _trust ??= new(); public bool HasSeen(Mint m) => Trusted.ContainsKey(m.Id);
    /// <summary>How far people here trust a stamp, 0 to 1. Under <see cref="Realm.TakesAbove"/> nobody takes it.</summary>
    public double TrustIn(Mint m) => Trusted.TryGetValue(m.Id, out double t) ? t : 0.5;
    /// <summary>Whether coin is what people pay with here. Until a mint has struck enough of it they trade in goods.</summary>
    public bool InCoin => Pool.Sum(l => l.Count) is > 0 and var all && Pool.Where(l => l.Coin).Sum(l => l.Count) * 12 >= all;
}

public sealed partial class Settler
{
    List<Money>? _purse, _refused, _paid; long _loose; internal int SortedIn = -1, SortedOn = -1, Bites, BittenOn = -1;
    /// <summary>What is in their purse, the first of it paid out first; and what nobody here will take, which is not counted among their coins.</summary>
    public List<Money> Purse => _purse ??= new(); public List<Money> Refused => _refused ??= new(); internal List<Money> Paid => _paid ??= new();
    /// <summary>Coins they were paid that nobody has yet said what they are made of.</summary>
    internal long Loose { get => _loose; set => _loose = value; }
    /// <summary>They look at each coin they are given and hand light ones back. How many times they have weighed coin: practice.</summary>
    public bool Wary { get; internal set; } public int Weighings { get; internal set; }
    /// <summary>Whoever has weighed enough of them sees a bad coin at a glance.</summary>
    public bool KnowsCoin => Weighings >= 20;
    internal void Pay(long coins)
    {
        Coins += coins; Version++; if (coins >= 0) { _loose += coins; return; }
        long out_ = -coins, loose = Math.Min(Math.Max(0, _loose), out_); _loose -= loose; out_ -= loose; if (out_ > 0) Paid.AddRange(Realm.Draw(Purse, out_));
    }
    /// <summary>They are given these very coins, and not just so many.</summary>
    internal void Pocket(List<Money> lots) { foreach (var l in lots) { l.Weighed = false; Coins += l.Count; Realm.Pile(Purse, l); } Version++; }
    /// <summary>These very coins leave their purse.</summary>
    internal List<Money> Unpocket(long coins) { var lots = Realm.Draw(Purse, Math.Min(coins, Coins)); Coins -= lots.Sum(l => l.Count); Version++; return lots; }
    double PurseWeighs { get { double sum = 0; if (_purse != null) foreach (var l in _purse) if (l.Goods) sum += (double)l.Count / Callings.Remembered[l.Of] * Callings.Weighs[l.Of]; return sum; } }
}

// What money is made of. Silver comes out of the ground with the iron, mints strike it, and nobody has to take what they do not trust.
// Defaults of Claude's own, 30 Dec 2026: one metal (silver), a village's cut of one coin in fifty, and what a mint keeps for its trouble.
public sealed partial class Realm
{
    /// <summary>The trust under which a stamp is refused; the silver that comes out with one lump of ore; what a day at the mint strikes; the least that is worth a mint.</summary>
    public const double TakesAbove = 0.35; const double SilverInOre = 30; const long StrikesADay = 500, SilverForAMint = 2500;
    /// <summary>What a village takes of each coin struck in it: one in so many.</summary>
    const int VillageCut = 50; public const string MintPlan = "smithy";
    readonly List<Mint> _mints = new(); readonly List<Hoard> _hoards = new(); readonly List<Money> _roads = new();
    public IReadOnlyList<Mint> Mints => _mints; public IReadOnlyList<Hoard> Hoards => _hoards;
    static readonly (Ware W, double Share)[] Tender = { (Ware.Cloth, 0.7), (Ware.Hide, 0.3) };

    /// <summary>Whether people pay in coin there, or in goods because nobody has struck enough of it.</summary>
    public bool PaysInCoin(Point at) => Places.Exists(s => s.Living) && Nearest(at).Market.InCoin;

    // ---- lots ----

    internal static void Pile(List<Money> on, Money l)
    {
        if (l.Count <= 0) return;
        foreach (var o in on) if (o.Of == l.Of && o.False == l.False && o.Weighed == l.Weighed && Math.Abs(o.Fine - l.Fine) < 0.02) { o.Fine = (o.Fine * o.Count + l.Fine * l.Count) / (o.Count + l.Count); o.Count += l.Count; return; }
        on.Add(l);
    }
    static Money Some(Money of, long n) { of.Count -= n; return new() { Of = of.Of, Count = n, Fine = of.Fine, False = of.False, Weighed = of.Weighed }; }
    /// <summary>Takes so many off the top.</summary>
    internal static List<Money> Draw(List<Money> from, long n)
    {
        var got = new List<Money>(); foreach (var l in from) { if (n <= 0) break; long k = Math.Min(n, l.Count); if (k > 0) got.Add(Some(l, k)); n -= k; } from.RemoveAll(l => l.Count <= 0); return got;
    }
    /// <summary>Takes so many out of a mix as they come, a fair share of each kind.</summary>
    static List<Money> Scoop(List<Money> from, long n, Func<Money, bool>? which = null)
    {
        var got = new List<Money>(); var of = which == null ? from.ToList() : from.Where(which).ToList(); long all = of.Sum(l => l.Count); n = Math.Min(n, all); if (n <= 0) return got; long left = n;
        foreach (var l in of) { long k = Math.Min(left, (long)((double)n * l.Count / all)); if (k > 0) { got.Add(Some(l, k)); left -= k; } }
        foreach (var l in of.OrderByDescending(l => l.Count)) { if (left <= 0) break; long k = Math.Min(left, l.Count); if (k > 0) { got.Add(Some(l, k)); left -= k; } }
        from.RemoveAll(l => l.Count <= 0); return got;
    }
    static List<Money> Fresh(long n) { var got = new List<Money>(); long left = n; foreach (var (w, share) in Tender) { long k = w == Tender[^1].W ? left : (long)(n * share); if (k > 0) got.Add(new() { Of = (int)w, Count = k }); left -= k; } return got; }

    /// <summary>What a player was paid turns out to be something, out of what goes round where they stand; what they paid goes round there. Stamps nobody here trusts are put aside.</summary>
    public void SortPurse(Settler who, Point? at = null)
    {
        if (who.Loose == 0 && who.Paid.Count == 0 && who.SortedOn == Day && at == null) return; if ((at ?? who.Stood) is not { } here || Places.Count == 0) return; var m = Nearest(here).Market;
        if (who.Loose == 0 && who.Paid.Count == 0 && who.SortedOn == Day && who.SortedIn == m.Id) return; who.SortedOn = Day; who.SortedIn = m.Id;
        foreach (var l in who.Paid) { l.Weighed = false; Pile(m.Pool, l); } who.Paid.Clear();
        if (who.Loose < 0) { foreach (var l in Draw(who.Purse, -who.Loose)) Pile(m.Pool, l); who.Loose = 0; }
        if (who.Loose > 0)
        {
            // People pay in coin where there is coin; whoever is wary sends back what is light.
            var got = Scoop(m.Pool, who.Loose, l => l.Coin && m.TrustIn(_mints[l.Mint]) >= TakesAbove && (!who.Wary || Light(l) < 0.08)); long wants = who.Loose - got.Sum(l => l.Count); if (wants > 0) got.AddRange(Scoop(m.Pool, wants, l => !l.Coin)); wants = who.Loose - got.Sum(l => l.Count); if (wants > 0) got.AddRange(Fresh(wants));
            foreach (var l in got) { l.Weighed = who.Wary; Pile(who.Purse, l); } if (who.Wary && got.Exists(l => l.Coin)) who.Weighings++; who.Loose = 0;
        }
        bool Takes(Money l) => !l.Coin || m.TrustIn(_mints[l.Mint]) >= TakesAbove;
        foreach (var l in who.Purse.Where(l => !Takes(l)).ToList()) { who.Purse.Remove(l); who.Coins -= l.Count; Pile(who.Refused, l); who.Touch(); }
        foreach (var l in who.Refused.Where(Takes).ToList()) { who.Refused.Remove(l); who.Coins += l.Count; Pile(who.Purse, l); who.Touch(); }
    }
    /// <summary>What is taken out of a chest: what was put there, as far as it is still that.</summary>
    List<Money> LotsOf(Chest c, long n) { var got = Draw(c.Lots, n); long more = n - got.Sum(l => l.Count); if (more > 0) { got.AddRange(Scoop(Nearest(c.At).Market.Pool, more)); more = n - got.Sum(l => l.Count); if (more > 0) got.AddRange(Fresh(more)); } return got; }
    /// <summary>One player's coins go to another, the very same ones.</summary>
    internal void Passes(Settler from, Settler to, long n) { if (n <= 0) return; SortPurse(from, from.Stood); to.Pocket(from.Unpocket(Math.Min(n, from.Coins))); }

    /// <summary>How much lighter a coin is than its stamp says.</summary>
    public double Light(Money l) => l.Coin ? Math.Max(0, 1 - l.Fine / _mints[l.Mint].Standard) : 0;

    // ---- the day ----

    void CoinageDay()
    {
        foreach (var who in _settlers) SortPurse(who, who.Stood);
        // What lies in chests and on the ground is what was put there. Whoever of the land has been at it took or left some of what goes round.
        long aside = 0; void Even(List<Money> lots, long holds, Market m) { long has = lots.Sum(l => l.Count); if (has > holds) foreach (var l in Scoop(lots, has - holds)) Pile(m.Pool, l); else if (has < holds) { var got = Scoop(m.Pool, holds - has); got.AddRange(Fresh(holds - has - got.Sum(l => l.Count))); foreach (var l in got) Pile(lots, l); } aside += holds; }
        foreach (var c in _chests) Even(c.Lots, c.Coins, Nearest(c.At).Market); foreach (var s in _spills) Even(s.Lots, s.Coins, Nearest(s.At).Market);
        aside += _settlers.Sum(s => s.Coins + s.Refused.Sum(l => l.Count)) + _hoards.Sum(h => h.Coins);
        // Coin goes with whoever moves, sells or buys between one market and the next.
        var holds = Markets.ToDictionary(m => m.Id, _ => 0L); foreach (var f in Families) if (!f.Gone) holds[Places[f.Place].Market.Id] += Math.Max(0, f.Coins); foreach (var s in Places) holds[s.Market.Id] += Math.Max(0, s.Treasury);
        foreach (var m in Markets) { long over = m.Pool.Sum(l => l.Count) - holds[m.Id]; if (over > 0) foreach (var l in Scoop(m.Pool, over)) Pile(_roads, l); }
        foreach (var m in Markets) { long short_ = holds[m.Id] - m.Pool.Sum(l => l.Count); if (short_ <= 0) continue; var got = Scoop(_roads, short_); got.AddRange(Fresh(short_ - got.Sum(l => l.Count))); foreach (var l in got) Pile(m.Pool, l); }
        long rest = CountCoins() - aside - holds.Values.Sum(), carried = _roads.Sum(l => l.Count); if (carried > rest) Scoop(_roads, carried - Math.Max(0, rest)); else foreach (var l in Fresh(rest - carried)) Pile(_roads, l);
        foreach (var m in Markets) { MintsOf(m); Judge(m); }
        foreach (var g in _fooled.ToList())
        {
            if (Families[g.Family].Gone || Day - g.Day > 60) { _fooled.Remove(g); continue; } if (Own(g.Family, Day, 311) > 0.07 || Head(Families[g.Family]) is not { } head) continue;
            _fooled.Remove(g); Wronged(CrimeKind.Theft, g.Who, head.Id, g.Lost, g.Lost, 0, new List<int> { head.Id }); g.Who.Touch();
        }
        DebtsDay();
    }
    sealed class Fooled { public Settler Who = null!; public int Family, Day; public long Lost; }
    readonly List<Fooled> _fooled = new();

    /// <summary>What a day in the mine brings up besides iron. Some seams are richer than others.</summary>
    long SilverIn(double ore, Land.Seam seam) => (long)(ore * SilverInOre * (0.4 + 1.2 * Own((int)seam.At.X, (int)seam.At.Y, 307)));

    void MintsOf(Market m)
    {
        var seat = Places[m.Seat]; long silver = m.Pool.Where(l => l.Of == Money.Silver).Sum(l => l.Count);
        // Where silver goes round by weight, a smith who can afford it sees that others would give something to have it struck.
        if (Day % 5 == 0 && silver >= SilverForAMint && !_mints.Exists(x => Places[x.Place].Market == m && x.Family >= 0 && !Families[x.Family].Gone && (!x.Shut || Day - x.Began < 2 * World.DaysPerYear)) && !Works.Any(w => w.Plan == MintPlan && !w.Done && Places[w.Settlement].Market == m))
        {
            var smith = Families.Where(f => !f.Gone && Roofed(f) && f.Trip == null && Places[f.Place].Market == m && f.Members.Exists(i => Souls[i].Calling == Job.Smith) && !Works.Any(w => w.Owner == f.Id && !Structure.IsByre(w.Plan)) && f.Coins > CostOf(MintPlan, m) * 0.5).OrderByDescending(f => f.Coins).FirstOrDefault();
            if (smith != null && Build(Places[smith.Place], MintPlan, smith.Id, null)) Tell("mint", $"The {NameOf(smith)} family of {Places[smith.Place].Name} begin a mint, to strike silver into coin.");
        }
        foreach (var w in Works) if (w.Plan == MintPlan && w.Done && w.Owner >= 0 && Places[w.Settlement].Market == m && !_mints.Exists(x => x.Work == w.Id)) Opens(w);
        foreach (var x in _mints)
        {
            if (x.Family < 0 || x.Shut || Families[x.Family] is not { Gone: false } f || Places[x.Place].Market != m || silver < 100 || !f.Members.Exists(i => Souls[i] is { Alive: true } p && p.Grown(Day) && p.Health > 0.4)) continue;
            silver -= StrikesNow(x, m, Math.Min(StrikesADay, silver), f);
        }
    }
    Mint Opens(Structure w)
    {
        var f = Families[w.Owner]; var head = Head(f); double honest = head?.Nature.Careful ?? 0.5;
        var x = new Mint { Id = _mints.Count, Place = w.Settlement, Family = f.Id, Work = w.Id, Began = Day, Name = $"the {Places[w.Settlement].Name} mint", Standard = honest > 0.35 ? 0.95 : 0.6 + 0.4 * honest }; _mints.Add(x); Places[x.Place].Market.Trusted[x.Id] = 0.65;
        Tell("mint", $"The {NameOf(f)} family of {Places[w.Settlement].Name} open a mint."); return x;
    }
    long StrikesNow(Mint x, Market m, long silver, Family f)
    {
        long got = Scoop(m.Pool, silver, l => l.Of == Money.Silver).Sum(l => l.Count), face = (long)(got / x.Standard); Pile(m.Pool, new() { Of = Money.FirstMint + x.Id, Count = face, Fine = x.Standard });
        long cut = Math.Min(face / VillageCut, f.Coins + face - got); f.Coins += face - got - cut; CoinsBrought += face - got; Places[x.Place].Treasury += cut; x.Struck += face; x.StruckOn = Day; return got;
    }
    /// <summary>For pictures and for trying out, and given by a host only when it is started with --mint: the first market has a mint open today, and silver to strike.</summary>
    public Structure? OutfitMint()
    {
        foreach (var s in Places.Where(s => s.Living).OrderByDescending(s => s.People))
        {
            var f = s.Families.Select(i => Families[i]).Where(f => !f.Gone && Roofed(f)).OrderByDescending(f => f.Members.Exists(i => Souls[i].Calling == Job.Smith)).ThenByDescending(f => f.Coins).FirstOrDefault(); if (f == null || !Build(s, MintPlan, f.Id, p => Map.Distance(p, s.Centre))) continue;
            var w = Works[^1]; w.Planks = w.NeedPlanks; w.Stone = w.NeedStone; w.Days = w.NeedDays; w.Version++; var x = Opens(w); foreach (var l in Scoop(s.Market.Pool, s.Market.Pool.Sum(l => l.Count) / 3)) { l.Of = Money.Silver; Pile(s.Market.Pool, l); } for (int i = 0; i < 20; i++) StrikesNow(x, s.Market, StrikesADay * 4, f); return w;
        }
        return null;
    }

    /// <summary>For pictures too: a smith's forge of their own beside a mint, with silver, charcoal, tools and cloth in hand. Returns where it stands.</summary>
    public Point OutfitForge(Settler who, Structure mint)
    {
        Point spot = mint.Place.At;
        for (int i = 0; i < 4000; i++) { double r = 11 + i * 0.02; var at = new Point(spot.X + r * Math.Cos(i * 2.4), spot.Y + r * Math.Sin(i * 2.4)); if (BeginShop(who, at, Job.Smith) is not { } x) continue; for (int k = 0; k < x.Gear.In.Count; k++) x.Gear.In[k] = Callings.Of(x.Job)!.Kit[k].N; x.Gear.Ready = true; spot = new(at.X, at.Y - 1.3); break; }
        who.Take(Ware.Hammer, 1); who.Take(Ware.Shears, 1); who.Take(Ware.Charcoal, 6); who.Take(Ware.Cloth, 3); SortPurse(who, spot); who.Pocket(new() { new() { Of = Money.Silver, Count = 600 } }); CoinsBrought += 600; who.Touch(); return spot;
    }

    /// <summary>What people make of each stamp by what comes through their hands. A stamp that has lost their trust is worth its silver and no more, and whoever holds it bears the loss.</summary>
    void Judge(Market m)
    {
        long all = Math.Max(1, m.Pool.Sum(l => l.Count));
        foreach (var x in _mints)
        {
            var of = m.Pool.Where(l => l.Coin && l.Mint == x.Id).ToList(); long n = of.Sum(l => l.Count); if (n == 0) continue; double fine = of.Sum(l => l.Count * l.Fine) / n, was = m.TrustIn(x);
            double t = m.Trusted[x.Id] = was + (0.01 + 0.06 * Math.Min(1, 4.0 * n / all)) * (Math.Clamp((fine - 0.5) / 0.4, 0, 1) - was); if (t >= TakesAbove) continue;
            foreach (var l in of) m.Pool.Remove(l); long left = (long)(n * fine), lost = n - left; Pile(m.Pool, new() { Of = Money.Silver, Count = left });
            var hold = Families.Where(f => !f.Gone && f.Coins > 0 && Places[f.Place].Market == m).ToList(); long whole = Math.Max(1, hold.Sum(f => f.Coins)), gone = 0; foreach (var f in hold) { long k = Math.Min(f.Coins, (long)((double)lost * f.Coins / whole)); f.Coins -= k; gone += k; } CoinsBrought -= gone;
            Tell("mint", $"Nobody around {Places[m.Seat].Name} will take the coin of {x.Name} any more. It is melted for its silver.");
            if (!x.Shut && Places[x.Place].Market == m) { x.Shut = true; Tell("mint", $"{Places[x.Place].Name} forbids {x.Name} to strike."); }
        }
    }

    // ---- paying, and being caught at it ----

    /// <summary>Whoever is about to be paid looks at what is held out. Says what they do if they see it is bad; null if they take it.</summary>
    string? Bites(Settler who, Family f, long coins)
    {
        SortPurse(who, who.Stood); if (who.Coins < coins) return "Nobody here takes some of the coin you have."; long left = coins, bad = 0; double worst = 0; foreach (var l in who.Purse) { if (left <= 0) break; long k = Math.Min(left, l.Count); left -= k; double light = Light(l) + (l.False ? 0.05 : 0); if (light >= 0.08) { bad += (long)(k * light) + 1; worst = Math.Max(worst, light); } }
        if (bad == 0) return null; bool eye = f.Members.Exists(i => Souls[i].Calling is Job.Merchant or Job.Grocer or Job.Innkeeper or Job.Smith);
        if (Own(f.Id * 31 + who.Bites++, Day, 313) >= Math.Min(0.95, worst * (eye ? 2.5 : 1.1))) { _fooled.Add(new() { Who = who, Family = f.Id, Day = Day, Lost = bad }); return null; }
        bool again = who.BittenOn == Day; who.BittenOn = Day; if (again && Head(f) is { } head) Wronged(CrimeKind.Theft, who, head.Id, bad, bad, 0, new List<int> { head.Id });
        return again ? "They bite one, and throw it back at you. It is the second time today, and they will tell others." : "They bite one, weigh it in the hand and push it back. That is bad coin. Pay them with something else.";
    }

    // ---- what a player does with money ----

    /// <summary>A lot in words, as far as whoever holds it knows.</summary>
    public string Tells(Settler who, Money l)
    {
        if (l.Goods) return $"{(double)l.Count / Callings.Remembered[l.Of]:0.#} {Named((Ware)l.Of)}, put by as money, worth {l.Count:N0}"; if (l.Of == Money.Silver) return $"silver worth {l.Count:N0}, by weight"; var x = _mints[l.Mint];
        string knows = !l.Weighed && !who.KnowsCoin ? "not weighed" : l.False ? $"false: {l.Fine * 100:0} parts silver in a hundred, and the stamp is not theirs" : Light(l) >= 0.08 ? $"clipped: {l.Fine * 100:0} parts silver in a hundred" : $"good by their stamp: {l.Fine * 100:0} parts silver in a hundred"; return $"{l.Count:N0} coins of {x.Name}, {knows}";
    }
    /// <summary>They weigh and bite what they hold.</summary>
    public string WeighPurse(Settler who) { int n = 0; foreach (var l in who.Purse.Concat(who.Refused)) if (l.Coin && !l.Weighed) { l.Weighed = true; n++; } if (n > 0) who.Weighings += n; who.Touch(); return n == 0 ? "There is nothing in it that you have not weighed." : who.Purse.Concat(who.Refused).Any(l => l.Coin && (l.False || Light(l) >= 0.08)) ? "Some of it is bad." : "It is all as good as its stamp."; }
    public void BeWary(Settler who, bool wary) { who.Wary = wary; who.Touch(); }
    public bool PayFirstWith(Settler who, int lot) { if (lot < 0 || lot >= who.Purse.Count) return false; var l = who.Purse[lot]; who.Purse.RemoveAt(lot); who.Purse.Insert(0, l); who.Touch(); return true; }
    /// <summary>What another player has put down, as somebody who takes the time to weigh it finds it.</summary>
    public string Weighs(Settler who, Settler theirs, long coins)
    {
        SortPurse(theirs, theirs.Stood); long left = coins, bad = 0; var what = new List<string>(); foreach (var l in theirs.Purse) { if (left <= 0) break; long k = Math.Min(left, l.Count); left -= k; what.Add(Tells(who, new() { Of = l.Of, Count = k, Fine = l.Fine, False = l.False, Weighed = true })); if (l.False || Light(l) >= 0.08) bad += k; }
        who.Weighings++; who.Touch(); return what.Count == 0 ? "They have put down no money." : $"You weigh and bite it: {string.Join("; ", what)}." + (bad > 0 ? $" {bad:N0} of it is bad." : "");
    }
    /// <summary>One whole piece of what is put by goes into the pack as goods, or out of the pack to be put by. It goes at whichever of today's and the usual price is worse for them.</summary>
    public string Unpack(Settler who, Point at, Ware w)
    {
        SortPurse(who, at); long price = (long)Math.Ceiling(Math.Max(Callings.Remembered[(int)w], Nearest(at).Market.Price[(int)w])); var l = who.Purse.Find(l => l.Of == (int)w); if (l == null || l.Count < price) return "There is not a whole one."; if (who.RoomFor(w) < 1) return "You cannot carry it."; l.Count -= price; who.Purse.RemoveAll(x => x.Count <= 0); who.Coins -= price; CoinsBrought -= price; who.Take(w, 1); who.Touch(); return $"You take out one {Named(w)}.";
    }
    public string PutAway(Settler who, Point at, Ware w)
    {
        if (Array.TrueForAll(Tender, p => p.W != w) || !who.Spend(w, 1)) return "You have none."; long price = Math.Max(1, (long)Math.Min(Callings.Remembered[(int)w], Nearest(at).Market.Price[(int)w])); who.Pocket(new() { new() { Of = (int)w, Count = price } }); CoinsBrought += price; who.Touch(); return $"You put one {Named(w)} by as money, worth {price:N0}.";
    }

    /// <summary>Whether they stand at a forge of their own, where silver can be melted and struck.</summary>
    public bool AtForge(Settler who, Point at) => ShopAt(who, at) is { Job: Job.Smith, Gear.Ready: true };
    /// <summary>Melts what coin they hold of one lot, or what nobody takes, down to its silver.</summary>
    public string Melt(Settler who, Point at, Money l)
    {
        bool aside = who.Refused.Contains(l); if (!AtForge(who, at) && !Within400(at)) return "It takes a forge to melt it: your own, or a village where a smith lives."; if (!l.Coin || !aside && !who.Purse.Contains(l)) return "That is no coin.";
        long silver = (long)(l.Count * l.Fine), lost = l.Count - silver; (aside ? who.Refused : who.Purse).Remove(l); who.Coins += aside ? silver : -lost; CoinsBrought -= lost; Pile(who.Purse, new() { Of = Money.Silver, Count = silver }); who.Touch(); return $"It melts down to silver worth {silver:N0}.";
    }
    bool Within400(Point at) => PlaceAt(at) is { } s && s.Families.Exists(i => Families[i].Members.Exists(k => Souls[k] is { Alive: true, Calling: Job.Smith }));
    /// <summary>Shaves a tenth of the silver off every coin of a lot. The coins still say what they said.</summary>
    public string Clip(Settler who, int lot)
    {
        if (lot < 0 || lot >= who.Purse.Count || who.Purse[lot] is not { Coin: true } l) return "That is no coin."; if (!who.HasTool(Ware.Shears)) return "You need shears to clip them with."; if (l.Fine < 0.45) return "There is not enough left of them to clip.";
        double cut = l.Fine * 0.1; long silver = (long)(cut * l.Count); if (silver < 1) return "It is too little to be worth it."; if (Strength(who, 0.1) <= 0) return "You are too exhausted."; l.Fine -= cut; who.Purse.Add(new() { Of = Money.Silver, Count = silver }); who.Coins += silver; CoinsBrought += silver; Blunts(who, 0.05, Ware.Shears); who.Touch(); return $"You shave silver worth {silver:N0} off the edges.";
    }
    /// <summary>Strikes what silver they hold into coin at their own forge: under their own stamp, or under somebody else's if they have one of theirs to copy.</summary>
    public string StrikeCoin(Settler who, Point at, double fine, Mint? copying)
    {
        if (!AtForge(who, at)) return "Coin is struck at a forge, and it has to be your own."; long silver = Math.Min(StrikesADay, who.Purse.Where(l => l.Of == Money.Silver).Sum(l => l.Count)); if (silver < 20) return "You have not silver enough to strike."; if (fine is < 0.3 or > 1) return "";
        if (copying != null && !who.Purse.Concat(who.Refused).Any(l => l.Coin && l.Mint == copying.Id)) return "You need one of theirs to copy the stamp from."; if (who.Has(Ware.Charcoal) < 1) return "You need charcoal for the fire."; if (Strength(who, 0.25) <= 0) return "You are too exhausted."; who.Spend(Ware.Charcoal, 1);
        var x = copying; int place = Nearest(at).Id;
        if (x == null)
        {
            x = _mints.Find(q => q.Keeper == who); if (x == null) { x = new Mint { Id = _mints.Count, Place = place, Keeper = who, Began = Day, Name = $"{PersonOf(who)?.Name ?? "a stranger"}'s stamp" }; _mints.Add(x); Tell("mint", $"Somebody at {Places[place].Name} strikes coin of their own."); } x.Standard = fine;
        }
        foreach (var l in Scoop(who.Purse, silver, l => l.Of == Money.Silver)) who.Coins -= l.Count; long face = (long)(silver / fine); x.StruckOn = Day; if (copying == null) x.Struck += face; Pile(who.Purse, new() { Of = Money.FirstMint + x.Id, Count = face, Fine = fine, False = copying != null, Weighed = true }); who.Coins += face; CoinsBrought += face - silver; who.Touch(); who.SortedOn = -1;
        // A village that has forbidden a stamp holds it against whoever goes on striking it, and false coin always.
        string told = ""; if ((x.Shut || copying != null) && GuardOf(place) is >= 0 and var guard && Own(guard, Day * 8 + who.Bites++, 317) < 0.25) { Wronged(CrimeKind.Rule, who, guard, 0, 0, 0, new List<int> { guard }); told = " A guard heard the hammer and looked in. That will be held against you."; }
        return $"You strike {face:N0} coins out of silver worth {silver:N0}, {(copying == null ? "under your own stamp" : $"with the stamp of {copying.Name}")}." + told;
    }
    /// <summary>A quarter of a day in a mine near by: iron, and what silver comes with it.</summary>
    public Land.Seam? SeamAt(Point at) => Land.Seams.Where(s => s.Ore && s.Left > 0 && Map.Distance(s.At, at) < 6).OrderBy(s => Map.Distance(s.At, at)).FirstOrDefault();
    int RockYield(Settler who, Job job)
    {
        double skill = who.CraftSkill(job);
        who.Practise(job, Mastery.PerTree);
        // Estimate: up to 40% chance of one extra piece.
        return (who.HasTool(Ware.Pick) ? 2 : 1) + (_rng.Unit() < (skill - Mastery.Least) * 0.5 ? 1 : 0);
    }

    public string Mines(Settler who, Point at, List<int> saw)
    {
        if (WarlordAtMine(at) is { } held) return $"{held.Name}'s troll warlord holds this mine. Drive them off first.";
        if (SeamAt(at) is not { } seam) return "There is no ore here.";
        if (who.RoomFor(Ware.Ore) <= 0) return "You cannot carry any more.";
        if (Strength(who, 0.25, Ware.Pick) <= 0) return "You are too exhausted.";
        int ore = who.Take(Ware.Ore, (int)Math.Min(RockYield(who, Job.Miner), Math.Ceiling(seam.Left)));
        double dug = Math.Min(ore, seam.Left);
        seam.Left -= dug;
        long silver = Math.Max(1, SilverIn(dug, seam));
        who.Pocket(new() { new() { Of = Money.Silver, Count = silver } }); CoinsBrought += silver; who.Touch();
        return $"You bring up {Counted(ore, Ware.Ore)}, and silver worth {silver:N0}." + Poached(who, at, Right.Ore, saw);
    }

    /// <summary>A quarter of a day at a quarry face near by.</summary>
    public Land.Seam? RockAt(Point at) => Land.Seams.Where(s => !s.Ore && s.Left > 0 && Map.Distance(s.At, at) < 6).OrderBy(s => Map.Distance(s.At, at)).FirstOrDefault();
    public string Quarries(Settler who, Point at, List<int> saw)
    {
        if (RockAt(at) is not { } rock) return "There is no stone to be had here."; if (who.RoomFor(Ware.Stone) <= 0) return "You cannot carry any more."; if (Strength(who, 0.25, Ware.Pick) <= 0) return "You are too exhausted.";
        int stone = who.Take(Ware.Stone, (int)Math.Min(RockYield(who, Job.Quarryman), Math.Ceiling(rock.Left))); rock.Left = Math.Max(0, rock.Left - stone); who.Touch(); return $"You break out {Counted(stone, Ware.Stone)}." + Poached(who, at, Right.Stone, saw);
    }

    /// <summary>A clay pit beside water within reach that still has clay left.</summary>
    public Point? ClayPitAt(Point at) => Land.Pits == null ? null : Land.Pits.Where(p => Map.Distance(p, at) < 6 && WildStock.Of(p) is >= 0 and var s && WildStock.Left(Wild.Clay, s) >= 1).Cast<Point?>().OrderBy(p => Map.Distance(p!.Value, at)).FirstOrDefault();
    public string DigsClay(Settler who, Point at)
    {
        if (ClayPitAt(at) is not { } pit) return "There is no clay left here."; if (who.RoomFor(Ware.Clay) <= 0) return "You cannot carry any more."; if (Strength(who, 0.25, Ware.Spade) <= 0) return "You are too exhausted.";
        int stretch = WildStock.Of(pit); double skill = who.CraftSkill(Job.ClayDigger); who.Practise(Job.ClayDigger, Mastery.PerTree);
        int want = (who.HasTool(Ware.Spade) ? 2 : 1) + (_rng.Unit() < (skill - Mastery.Least) * 0.5 ? 1 : 0);
        int got = who.Take(Ware.Clay, (int)Math.Min(want, WildStock.Left(Wild.Clay, stretch)));
        WildStock.Take(Wild.Clay, stretch, got); who.Touch();
        return got > 0 ? $"You dig up {Counted(got, Ware.Clay)}." : "There is no clay left here.";
    }
    /// <summary>A log burnt slowly under turf at a fire comes out as two measures of charcoal, in a quarter of a day.</summary>
    public string BurnsCharcoal(Settler who)
    {
        if (who.Has(Ware.Log) < 1) return "You have no log to burn."; if (Strength(who, 0.25) <= 0) return "You are too exhausted."; who.Spend(Ware.Log, 1); int got = who.Take(Ware.Charcoal, 2); who.Touch(); return $"You bank the fire and draw out {got} charcoal.";
    }

    // ---- in the ground ----

    public const double DigsWithin = 1.6; public const int EarthShows = 6;
    public string Bury(Settler who, Point at, long coins)
    {
        SortPurse(who, at); coins = Math.Min(coins, who.Coins); if (coins <= 0) return "You have nothing to bury."; if (Land.Wet(at) || Nearest(at).Streets.OnPlot(at, 1)) return "Nothing can be buried here."; if (Strength(who, 0.05) <= 0) return "You are too exhausted.";
        var h = _hoards.Find(h => h.Of == who && Map.Distance(h.At, at) < 1); if (h == null) _hoards.Add(h = new Hoard { Of = who, At = at }); h.Day = Day; foreach (var l in who.Unpocket(coins)) Pile(h.Lots, l); who.Touch(); return $"You bury {coins:N0} here. For some days anybody can see that the earth was turned.";
    }
    /// <summary>Digs where they stand. Whatever is there is theirs to take, whoever put it there.</summary>
    public string DigUp(Settler who, Point at)
    {
        if (Strength(who, 0.05) <= 0) return "You are too exhausted."; if (_hoards.Where(h => Map.Distance(h.At, at) < DigsWithin).OrderBy(h => Map.Distance(h.At, at)).FirstOrDefault() is not { } h) return "You dig, and find nothing.";
        _hoards.Remove(h); long n = h.Coins; who.Pocket(h.Lots); who.SortedOn = -1; who.Touch(); return $"You dig up {n:N0}.";
    }
    /// <summary>Whether somebody sees that something is buried there.</summary>
    public bool SeesDug(Settler who, Hoard h) => h.Of == who || Day - h.Day <= EarthShows;
}
