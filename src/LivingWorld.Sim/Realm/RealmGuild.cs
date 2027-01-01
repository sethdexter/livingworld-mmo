namespace LivingWorld.Sim;

public sealed partial class Workshop
{
    /// <summary>The last day anybody worked at it.</summary>
    internal int UsedOn;
}
public sealed partial class Family
{
    /// <summary>The guild they are in, if they are in one.</summary>
    public Guild? Guild;
}
public sealed partial class Settlement
{
    /// <summary>Gear that nobody has touched for a day or two, and whose it is.</summary>
    internal readonly List<(int Family, Job Job)> Idle = new();
}
public sealed partial class Market { /// <summary>How many of the grown people have lately been sick, 0 to 1.</summary>
    internal double Ailing; }

/// <summary>Somebody in a guild: a family, or a played person, with what they have put in the chest and had out of it.</summary>
public sealed class Fellow { public int Family = -1; public Settler? Who; public int Since; public long Paid, Had; }

public sealed partial class Paper
{
    /// <summary>If it is a guild's charter: the guild's id plus one (0 if it is none).</summary>
    public int GuildCharterPlusOne;
}

/// <summary>People of one craft around one market who keep a chest between them, and do not undersell each other.</summary>
public sealed class Guild
{
    public int Id, Market, Begun; public Job Job; public readonly List<Fellow> Fellows = new();
    /// <summary>True for an unregistered/underhand fellowship kept off public guild rolls.</summary>
    public bool Underhand;
    /// <summary>What is in the chest, and what each puts in every thirty days.</summary>
    public long Chest, Due;
    /// <summary>What they have agreed not to go below for what they make. Nought while there is no call for it.</summary>
    public double Least;
    /// <summary>How good the best of them is.</summary>
    public double Best;
    /// <summary>What went out in the last thirty days, what was asked for, and what part of their goods found a buyer.</summary>
    public long PaidOut, Asked; internal double Offered, Sold;
    /// <summary>The registered physical charter paper's id, the settlement where it stands registered (plus one; 0 = unregistered), and any local monopoly granted there.</summary>
    public int CharterId, CharterPlacePlusOne;
    public bool Monopoly;
    public int MonopolyUntilDay;
}

/// <summary>
/// First tools, and guilds. Whoever learned a trade elsewhere brings the light things for it. Until they have the rest they work at somebody's bench that stands
/// idle, for a price. And those who follow one craft put a chest together when enough of them reckon that they are better off with it than without: against sickness
/// and gear they cannot replace, against underselling each other, and to learn. Whoever is not better off stays out, or leaves.
/// </summary>
public sealed partial class Realm
{
    // ---- first tools ----

    /// <summary>What goes on a cart beside a household: nothing heavier than a plank.</summary>
    const double OnTheCart = 12;
    /// <summary>What they need for the trade they learned, as far as it could be carried. They paid for it where they come from.</summary>
    void BringsTools(Family f, Settlement s)
    {
        foreach (int i in f.Members)
            foreach (var job in Souls[i].Skills.Keys)
            {
                if (Callings.Of(job) is not { Kit.Length: > 0 } c || f.Gear.Exists(g => g.Job == job)) continue; var set = new Workshop { Job = job }; bool any = false;
                foreach (var (w, n) in c.Kit) { double cost = n * Callings.Remembered[(int)w]; bool has = Callings.Weighs[(int)w] <= OnTheCart && cost < f.Coins * 0.25; if (has) { f.Coins -= (long)Math.Ceiling(cost); any = true; } set.In.Add(has ? n : 0); }
                if (any) f.Gear.Add(set);
            }
    }
    /// <summary>What they had put by for a trade nobody of them follows is only planks and tools again.</summary>
    void Unpack(Family f)
    {
        if ((Day + f.Id) % 20 != 0 || Day - f.MovedDay < 60) return;
        foreach (var g in f.Gear.Where(g => !g.Ready && g.Built <= 0 && !Follows(f, g.Job)).ToList()) { var kit = Callings.Of(g.Job)!.Kit; for (int k = 0; k < kit.Length; k++) f.Stock[(int)kit[k].W] += (float)g.In[k]; f.Gear.Remove(g); }
    }

    /// <summary>What a day's wear costs whoever owns it.</summary>
    static double WearCosts(Livelihood c, Market m) => GearCosts(c, m) / GearLasts;
    bool Kin(Family a, Family b) => a.Members.Exists(i => b.Members.Exists(k => Souls[i].Mother == k || Souls[i].Father == k || Souls[k].Mother == i || Souls[k].Father == i || Souls[i].Mother >= 0 && Souls[i].Mother == Souls[k].Mother));
    /// <summary>
    /// A bench that stands idle, for somebody who has none, and what its owner wants for the day. Kin and fellows of a guild ask what it wears. Others want part of what it
    /// saves, and whoever follows the craft themselves does not help a rival while there is already more made than sold.
    /// </summary>
    (Family Of, Workshop Gear, double Price)? BenchFor(Family f, Livelihood c, Settlement s)
    {
        var m = s.Market; (Family, Workshop, double)? best = null; double day = -c.Takes.Sum(x => x.N * m.Price[(int)x.W]) + c.Makes.Sum(x => x.N * m.Price[(int)x.W]), saves = (1 - MakesShift) * day, wear = WearCosts(c, m);
        if (saves <= wear) return null;
        foreach (var (id, job) in s.Idle)
        {
            if (job != c.Job || id == f.Id || Families[id] is not { Gone: false } o || o.Place != s.Id || o.GearFor(job) is not { } g || g.UsedOn == Day) continue;
            bool close = f.Guild != null && f.Guild == o.Guild && f.Guild.Job == job || Kin(f, o); if (LendsFor(o, c, m, close) is not { } asks) continue;
            if (asks <= f.Coins && (best == null || asks < best.Value.Item3)) best = (o, g, asks);
        }
        return best;
    }
    /// <summary>What an owner wants for a day at their idle bench, or null if they will not lend it, or it would save the other nothing.</summary>
    double? LendsFor(Family o, Livelihood c, Market m, bool close)
    {
        double day = -c.Takes.Sum(x => x.N * m.Price[(int)x.W]) + c.Makes.Sum(x => x.N * m.Price[(int)x.W]), saves = (1 - MakesShift) * day, wear = WearCosts(c, m); if (saves <= wear) return null;
        int first = (int)c.Makes[0].W; if (!close && m.Made[first] > m.Want[first] * 1.1 && Follows(o, c.Job)) return null;
        return close ? wear : wear * 1.2 + (0.15 + 0.3 * Own(o.Id, (int)c.Job, 121)) * (saves - wear);
    }

    // ---- a played person at somebody's bench ----

    /// <summary>Benches in this village that stand idle and whose owners would let somebody work at them today, and for what.</summary>
    public IReadOnlyList<(int Family, Job Job, long Price)> BenchesToHire(Settler who, Point at)
    {
        var all = new List<(int Family, Job Job, long Price)>(); if (PlaceAt(at) is not { } s || Shuns(s, who)) return all;
        foreach (var (id, job) in s.Idle)
        {
            if (Callings.Of(job) is not { } c || !OwnCrafts.Contains(c) || Families[id] is not { Gone: false } o || o.Place != s.Id || Shuns(o, who) || o.GearFor(job) is not { } g || g.UsedOn == Day || all.Exists(x => x.Family == id && x.Job == job)) continue;
            if (LendsFor(o, c, s.Market, GuildOf(who) is { } mine && mine == o.Guild && mine.Job == job) is { } asks) all.Add((id, job, Math.Max(1, (long)Math.Ceiling(asks))));
        }
        all.Sort((a, b) => a.Price.CompareTo(b.Price)); return all;
    }
    /// <summary>Pays for today at somebody's bench. It stands at their door, and nobody else works at it today.</summary>
    public Bench? HireBench(Settler who, Point at, int family, Job job)
    {
        if (BenchesToHire(who, at).Where(x => x.Family == family && x.Job == job).ToList() is not { Count: > 0 } offer || who.Coins < offer[0].Price) return null; var o = Families[family]; var g = o.GearFor(job)!;
        who.Pay(-offer[0].Price); o.Coins += offer[0].Price; o.Took += offer[0].Price; g.UsedOn = Day; Know(who, family); BenchesLent++;
        var x = _benches.Find(b => b.Keeper == who && b.Lent == family && b.Gear == g); if (x == null) _benches.Add(x = new Bench { Keeper = who, Place = o.Place, At = o.Home?.Pitch.Door ?? o.Tent.At, Job = job, Gear = g, Lent = family });
        x.PaidOn = Day; who.Touch(); return x;
    }
    /// <summary>A bench that was lent goes back when its owners are gone or have sold it.</summary>
    void LentBack() { foreach (var x in _benches.Where(x => x.Lent >= 0 && (Families[x.Lent].Gone || !Families[x.Lent].Gear.Contains(x.Gear))).ToList()) { SpillBench(x); _benches.Remove(x); } }

    /// <summary>
    /// Somebody with a workshop of their own asks the others of the craft whether they would keep a chest together. Each reckons as they would among
    /// themselves, with the one who asks counted in. Gives the guild if it begins, how many families would come, and how many of the craft there are.
    /// </summary>
    /// <summary>What each would put into the chest to begin a guild of the craft whose bench stands here, or 0 where there is no bench of theirs. Whoever asks must have it.</summary>
    public long GuildWouldAsk(Settler who, Point at) => ShopAt(who, at) is { Lent: < 0 } x ? FairDue(Callings.Of(x.Job)!, Places[x.Place].Market) : 0;
    public (Guild? Made, int Would, int Craft) CallGuild(Settler who, Point at)
    {
        if (ShopAt(who, at) is not { Lent: < 0, Gear.Ready: true } x || GuildOf(who) != null) return (null, 0, 0); var m = Places[x.Place].Market; var c = Callings.Of(x.Job)!; if (_guilds.Exists(g => g.Market == m.Id && g.Job == x.Job) || Shuns(Places[m.Seat], who)) return (null, 0, 0);
        var them = new List<Family>(); foreach (var s in Places) if (s.Living && s.Market == m) foreach (int id in s.Families) if (Families[id] is { Gone: false } f && InTheCraft(f, x.Job) && !Shuns(f, who)) them.Add(f);
        if (who.Coins < FairDue(c, m)) return (null, 0, them.Count); var made = Begins(them, c, m, who, out int would); who.Touch(); return (made, would, them.Count);
    }
    /// <summary>Which benches here will be idle tomorrow, as far as anybody can tell.</summary>
    void IdleGear(Settlement s) { s.Idle.Clear(); foreach (int i in s.Families) foreach (var g in Families[i].Gear) if (g.Ready && g == Families[i].GearFor(g.Job) && (!Follows(Families[i], g.Job) || Day - g.UsedOn >= 2)) s.Idle.Add((i, g.Job)); }
    /// <summary>Days worked at a bench that was somebody else's.</summary>
    public int BenchesLent { get; private set; }

    // ---- guilds ----

    readonly List<Guild> _guilds = new();
    public IReadOnlyList<Guild> Guilds => _guilds;
    public int GuildsBegun { get; private set; } public int GuildsEnded { get; private set; }
    public long GuildHelp { get; private set; }
    /// <summary>With fewer than this it is only friends.</summary>
    const int Enough = 3;
    const int Moon = 30;

    public Guild? GuildOf(Settler who) => _guilds.Find(g => g.Fellows.Exists(x => x.Who == who));

    /// <summary>Forms an unregistered underhand fellowship off public rolls, issuing a physical pact ledger paper.</summary>
    public (Guild? Made, Paper? Pact, string Say) FormUnderhandPact(Settler founder, Settler? partner = null)
    {
        if (!_settlers.Contains(founder) || GuildOf(founder) != null) return (null, null, "You are already in a fellowship.");
        if (founder.Papers.Count >= PapersAtMost) return (null, null, "You carry as many papers as you can keep in order.");
        if (!founder.Spend(Ware.Hide, 1) && !founder.Spend(Ware.Cloth, 1)) return (null, null, "You need a hide or length of cloth for the pact ledger.");
        int place = PlaceAt(founder.Stood ?? Places[0].Centre, 400)?.Id ?? 0;
        var g = new Guild { Id = GuildsBegun++, Market = Places[place].Market.Id, Begun = Day, Job = Job.None, Underhand = true };
        g.Fellows.Add(new Fellow { Who = founder, Since = Day });
        if (partner != null && partner != founder && _settlers.Contains(partner) && GuildOf(partner) == null)
            g.Fellows.Add(new Fellow { Who = partner, Since = Day });
        _guilds.Add(g);
        int me = _settlers.IndexOf(founder);
        string names = string.Join(", ", g.Fellows.Select(f => f.Who != null ? PersonOf(f.Who)?.Name ?? "a stranger" : "a household"));
        var pact = new Paper
        {
            Id = ++_paperIds, Day = Day, Writer = me, Hand = me,
            Seal = founder.Has(Ware.Quill) > 0 || HasDesk(founder) ? me : -1,
            Life = founder.Lives, PactGuildPlusOne = g.Id + 1,
            Text = $"Underhand pact: {names}."
        };
        founder.TakePaper(pact); founder.Touch(); partner?.Touch();
        return (g, pact, "You bind an underhand fellowship off the public rolls and keep the pact ledger hidden.");
    }

    /// <summary>Joins an existing underhand fellowship using its physical pact ledger paper.</summary>
    public Spell JoinUnderhandPact(Settler who, Paper pact)
    {
        if (!_settlers.Contains(who) || GuildOf(who) != null) return new(false, "You are already in a fellowship.");
        if (pact.PactGuildPlusOne <= 0 || _guilds.FirstOrDefault(g => g.Id == pact.PactGuildPlusOne - 1 && g.Underhand) is not { } g)
            return new(false, "That paper binds no underhand fellowship.");
        if (g.Fellows.Any(f => f.Who == who)) return new(false, "Your name is already in the pact.");
        g.Fellows.Add(new Fellow { Who = who, Since = Day });
        string name = PersonOf(who)?.Name ?? "a stranger";
        pact.Text = $"{pact.Text} Joined by {name}.";
        who.Touch();
        return new(true, "You set your name to the secret pact ledger.");
    }
    /// <summary>Moves coins into (`delta > 0`) or out of (`delta < 0`) an underhand fellowship's shared chest, conserving total coins.</summary>
    public Spell MoveUnderhandChest(Settler who, long delta)
    {
        if (!_settlers.Contains(who) || GuildOf(who) is not { Underhand: true } g || g.Fellows.Find(x => x.Who == who) is not { } me)
            return new(false, "You belong to no underhand fellowship.");
        if (delta > 0)
        {
            long put = Math.Min(delta, who.Coins);
            if (put <= 0) return new(false, "You carry no coin to put in.");
            who.Pay(-put); g.Chest += put; me.Paid += put; who.Touch();
            return new(true, $"You slip {put:N0} coins into the fellowship's secret chest ({g.Chest:N0} in all).");
        }
        long draw = Math.Min(-delta, g.Chest);
        if (draw <= 0) return new(false, "The secret chest is empty.");
        g.Chest -= draw; me.Had += draw; who.Pay(draw); who.Touch();
        return new(true, $"You draw {draw:N0} coins from the fellowship's secret chest ({g.Chest:N0} left).");
    }
    bool InTheCraft(Family f, Job job) => f.Members.Exists(i => Souls[i].Calling == job);

    /// <summary>What a coin is worth to them on a bad day beside what it is worth now. Those with a full purse can bear their own troubles.</summary>
    double Dearness(Family f, Market m) => 1 + (0.6 + 1.8 * Head(f)!.Nature.Careful) * Math.Min(2, Comfort * m.DaysPay * Math.Max(1, Adults(f)) / Math.Max(1, f.Coins));

    /// <summary>What being in a guild would bring a family in thirty days, clear of what it puts in, as they see it. <paramref name="part"/> is how much of the craft here is in it.</summary>
    double GuildBrings(Family f, Livelihood c, Market m, long due, double least, double best, double part)
    {
        int hands = f.Members.Count(i => Souls[i].Calling == c.Job); var head = Head(f)!; int w = (int)c.Makes[0].W;
        // Sooner or later somebody is sick or the gear gives out. The chest pays then, and a coin counts for more on that day.
        double loses = Moon * hands * (m.Ailing * m.DaysPay * 0.6 + (c.Kit.Length > 0 ? WearCosts(c, m) * 0.5 : 0)), safe = loses * Dearness(f, m);
        // Selling under each other brings all of them less than the work is worth. It helps only as far as the others hold to it too.
        double sells = m.Sold[w] / Math.Max(1, m.Hands[(int)c.Job]) * hands, holds = Math.Max(0, Math.Max(least, m.Worth[w] * 0.95) - m.Price[w]) * sells * Moon * part * part;
        double skill = f.Members.Where(i => Souls[i].Calling == c.Job).Select(i => Souls[i].SkillAt(c.Job)).DefaultIfEmpty(1).Min(), learns = Math.Max(0, best - skill) * 0.1 * m.DaysPay * hands;
        double company = (head.Nature.Sociable - 0.5) * 0.6 * m.DaysPay;        // an evening among their own kind, or an evening lost
        return safe + holds + learns + company - due;
    }

    void GuildsDay()
    {
        foreach (var g in _guilds) { if (g.Monopoly && Day > g.MonopolyUntilDay) g.Monopoly = false; if (!g.Underhand) ChestPays(g); }
        foreach (var m in Markets)
        {
            if ((Day + m.Id * 11) % Moon != 0) continue;
            int grown = 0, sick = 0; var craft = new Dictionary<Job, List<Family>>();
            foreach (var s in Places) if (s.Living && s.Market == m) foreach (int id in s.Families)
            {
                var f = Families[id]; if (f.Gone) continue; Job seen = Job.None;
                foreach (int i in f.Members) { var p = Souls[i]; if (!p.Grown(Day)) continue; grown++; if (p.Sick) sick++; if (p.Calling != seen && Callings.Of(p.Calling) is { Craft: true, Makes.Length: > 0 }) { seen = p.Calling; if (!craft.TryGetValue(seen, out var all)) craft[seen] = all = new(); if (!all.Contains(f)) all.Add(f); } }
            }
            if (grown == 0) continue; double now = sick / (double)grown; m.Ailing = m.Ailing == 0 ? now : m.Ailing + 0.15 * (now - m.Ailing);
            foreach (var g in _guilds.Where(g => g.Market == m.Id && !g.Underhand).ToList()) Meets(g, m);
            foreach (var c in Callings.All) if (craft.TryGetValue(c.Job, out var them) && them.Count >= Enough) if (_guilds.Find(g => g.Market == m.Id && g.Job == c.Job && !g.Underhand) is { } guild) Welcomes(guild, them, c, m); else Begins(them, c, m, null, out _);
        }
    }

    double BestOf(IEnumerable<Family> all, Job job) => all.SelectMany(f => f.Members).Where(i => Souls[i].Calling == job).Select(i => Souls[i].SkillAt(job)).DefaultIfEmpty(0.6).Max();
    /// <summary>What each would have to put in for the chest to pay what it is likely to be asked for.</summary>
    static long FairDue(Livelihood c, Market m) => Math.Max(1, (long)(Moon * 1.15 * (m.Ailing * m.DaysPay * 0.6 + (c.Kit.Length > 0 ? WearCosts(c, m) * 0.5 : 0))));

    /// <summary>They talk of it when they meet. If enough of them would sooner be in it than not, it begins, and those who would not stay out of it.</summary>
    Guild? Begins(List<Family> them, Livelihood c, Market m, Settler? with, out int would)
    {
        int asks = with != null ? 1 : 0;
        long due = FairDue(c, m); double best = BestOf(them, c.Job); if (with != null) best = Math.Max(best, with.CraftSkill(c.Job)); var able = them.Where(f => f.Guild == null && f.Coins > due * 3 && f.Members.Exists(i => Souls[i].Calling == c.Job && Day - Souls[i].SinceDay > 2 * Moon)).ToList();          // people who have worked beside each other for a while
        // Each counts on those who would come. When somebody falls away, the rest think again.
        for (int before = -1; before != able.Count && able.Count + asks >= Enough;) { before = able.Count; double part = (able.Count + asks) / (double)(them.Count + asks); able.RemoveAll(f => GuildBrings(f, c, m, due, 0, best, part) < 0.1 * m.DaysPay); }
        would = able.Count; if (able.Count + asks < Enough) return null;
        var g = new Guild { Id = GuildsBegun++, Market = m.Id, Job = c.Job, Begun = Day, Due = due, Best = best }; _guilds.Add(g); foreach (var f in able) Enters(g, f);
        if (with != null) { with.Pay(-due); g.Chest += due; g.Fellows.Add(new Fellow { Who = with, Since = Day, Paid = due }); }
        Tell("guild", $"{able.Count + asks} {c.Name}s around {Places[m.Seat].Name} put a chest together and call it their guild."); return g;
    }
    void Enters(Guild g, Family f) { f.Coins -= g.Due; g.Chest += g.Due; f.Guild = g; g.Fellows.Add(new Fellow { Family = f.Id, Since = Day, Paid = g.Due }); }
    void Welcomes(Guild g, List<Family> them, Livelihood c, Market m)
    {
        foreach (var f in them) if (f.Guild == null && f.Coins > g.Due * 3 && GuildBrings(f, c, m, g.Due, g.Least, g.Best, (g.Fellows.Count + 1.0) / them.Count) > 0.1 * m.DaysPay) Enters(g, f);
    }

    /// <summary>Every thirty days they meet: whoever still wants to be in it pays, and they settle what to put in and what to hold out for.</summary>
    void Meets(Guild g, Market m)
    {
        var c = Callings.Of(g.Job)!; int w = (int)c.Makes[0].W, craft = 0; foreach (var s in Places) if (s.Market == m) foreach (int i in s.Families) if (InTheCraft(Families[i], g.Job)) craft++;
        double part = g.Fellows.Count(x => x.Family >= 0) / (double)Math.Max(1, craft);
        foreach (var x in g.Fellows.ToList())
        {
            if (x.Who is { } who) { if (who.Coins < g.Due) Out(g, x); else { who.Pay(-g.Due); x.Paid += g.Due; g.Chest += g.Due; } continue; }
            var f = Families[x.Family]; if (f.Gone || Places[f.Place].Market != m || !InTheCraft(f, g.Job)) { Out(g, x); continue; }
            // Nobody is turned out for being poor. They are let off until they can pay.
            if (f.Coins < g.Due * 2) continue; if (GuildBrings(f, c, m, g.Due, g.Least, g.Best, part) < -0.25 * m.DaysPay) { Out(g, x); continue; }
            f.Coins -= g.Due; x.Paid += g.Due; g.Chest += g.Due;
        }
        // Somebody played who has put their part in is a fellow like any household.
        if (g.Fellows.Count < Enough) { Ends(g, m); return; }
        var host = g.Fellows.FirstOrDefault(x => x.Family >= 0 && !Families[x.Family].Gone); if (host != null) foreach (var x in g.Fellows) if (x.Family >= 0) CallsOn(Head(Families[x.Family]), Families[host.Family], $"Goes to the meeting of the {c.Name}s' guild", 18);
        g.Best = BestOf(g.Fellows.Where(x => x.Family >= 0).Select(x => Families[x.Family]), g.Job);
        // More in the chest than anybody has asked for in a long while, and they put in less. When it has run low they put in more.
        long fair = FairDue(c, m) * g.Fellows.Count; g.Due = Math.Max(1, (long)(g.Chest > 6 * Math.Max(fair, g.Asked) ? g.Due * 0.7 : g.Chest < g.Asked + fair ? Math.Max(g.Due * 1.15, FairDue(c, m)) : g.Due + 0.3 * (FairDue(c, m) - g.Due))); g.Asked = g.PaidOut = 0;
        // They hold out for a little more as long as it goes, and come down when it is left on their hands. Outsiders who sell for less see to that.
        double went = g.Offered > 0 ? g.Sold / g.Offered : 1; g.Offered = g.Sold = 0;
        g.Least = Callings.Service((Ware)w) ? 0 : g.Least <= 0 ? m.Price[w] < m.Worth[w] ? m.Price[w] : 0 : went > 0.3 ? g.Least * 1.05 : went < 0.12 ? g.Least * 0.92 : g.Least; if (g.Least < m.Worth[w] * 0.5) g.Least = 0;
    }
    static void OutOf(Guild g, Fellow x, Family? f) { g.Fellows.Remove(x); if (f != null && f.Guild == g) f.Guild = null; }
    void Out(Guild g, Fellow x) => OutOf(g, x, x.Family >= 0 ? Families[x.Family] : null);
    /// <summary>Too few are left. What is in the chest goes back by what each has put in.</summary>
    void Ends(Guild g, Market m)
    {
        var left = g.Fellows.Where(x => x.Who != null || !Families[x.Family].Gone).ToList(); long all = Math.Max(1, left.Sum(x => x.Paid)), had = g.Chest;
        foreach (var x in left) { long back = (long)(had * (x.Paid / (double)all)); back = Math.Min(back, g.Chest); g.Chest -= back; if (x.Who is { } who) who.Pay(back); else Families[x.Family].Coins += back; }
        Places[m.Seat].Treasury += g.Chest; g.Chest = 0; foreach (var x in g.Fellows.ToList()) Out(g, x); _guilds.Remove(g); GuildsEnded++;
        Tell("guild", $"The guild of {Callings.Of(g.Job)!.Name}s around {Places[m.Seat].Name} is given up.");
    }

    /// <summary>What the chest pays: part of a day's pay while one of them who earns is sick and there is little put by, and what somebody lacks to have gear again.</summary>
    void ChestPays(Guild g)
    {
        var c = Callings.Of(g.Job)!; var m = Markets[g.Market];
        foreach (var x in g.Fellows)
        {
            if (x.Family < 0 || Families[x.Family] is not { Gone: false } f) continue; double safe = Comfort * m.DaysPay * Math.Max(1, Adults(f));
            foreach (int i in f.Members) if (Souls[i] is { Sick: true } p && p.Calling == g.Job && f.Coins < safe * 1.5) Pays(x, f, (long)(m.DaysPay * 0.6));
            if (c.Kit.Length > 0 && (Day + f.Id) % 10 == 0 && f.GearFor(g.Job) is not { Worn: < 0.9 } && f.Coins < safe && f.Gear.Find(k => !k.Ready && k.Job == g.Job) is var made && GearCosts(c, m) - PutBy(made, c, m) is > 1 and var lacks) Pays(x, f, (long)Math.Min(lacks * 0.5, safe - f.Coins));
        }
        void Pays(Fellow x, Family f, long coins)
        {
            if (coins <= 0) return; g.Asked += coins; coins = Math.Min(coins, g.Chest); if (coins <= 0) return; g.Chest -= coins; g.PaidOut += coins; x.Had += coins; f.Coins += coins; GuildHelp += coins;
        }
    }
    /// <summary>What has been got together for a set so far, at today's prices.</summary>
    static double PutBy(Workshop? made, Livelihood c, Market m) { double all = 0; if (made != null) for (int k = 0; k < c.Kit.Length; k++) all += made.In[k] * m.Price[(int)c.Kit[k].W]; return all; }

    // ---- a played person among them ----

    /// <summary>Why a guild will not have them, or null.</summary>
    public string? NotInGuild(Settler who, Guild g)
    {
        if (g.Underhand) return "They meet off the rolls; only their pact ledger admits a fellow.";
        var c = Callings.Of(g.Job)!; if (GuildOf(who) is { } other) return other == g ? "You are one of them." : "You are in another guild already.";
        if (!OwnCrafts.Contains(c)) return "They only take families who live by it.";
        if (!_benches.Exists(x => x.Keeper == who && x.Lent < 0 && x.Job == g.Job && x.Gear.Ready && Places[x.Place].Market.Id == g.Market)) return $"They only take {c.Name}s who work here. You would need {c.KitName} of your own.";
        if (FineOn(who, Markets[g.Market].Seat) > 0) return "They will not have somebody the town is looking for."; return who.Coins < g.Due ? "You cannot pay what each puts in." : null;
    }
    public bool JoinGuild(Settler who, Guild g) { if (!_guilds.Contains(g) || NotInGuild(who, g) != null) return false; who.Pay(-g.Due); g.Chest += g.Due; g.Fellows.Add(new Fellow { Who = who, Since = Day, Paid = g.Due }); who.Touch(); return true; }
    public bool LeaveGuild(Settler who)
    {
        if (GuildOf(who) is not { } g) return false;
        Out(g, g.Fellows.Find(x => x.Who == who)!);
        if (g.Underhand && g.Fellows.Count == 0) { Places[Markets[g.Market].Seat].Treasury += g.Chest; g.Chest = 0; _guilds.Remove(g); }
        who.Touch(); return true;
    }
    /// <summary>What the chest would give a played person now: half of new gear when theirs is worn out, once they have been in it for a round.</summary>
    public long GuildGives(Settler who)
    {
        if (GuildOf(who) is not { Underhand: false } g || g.Fellows.Find(x => x.Who == who) is not { } me || Day - me.Since < Moon) return 0; var c = Callings.Of(g.Job)!; var m = Markets[g.Market]; if (who.Coins > Comfort * m.DaysPay * 2) return 0;
        return _benches.Exists(x => x.Keeper == who && x.Lent < 0 && x.Job == g.Job && x.Gear is { Ready: true, Worn: >= 0.9 }) && me.Had < me.Paid * 4 ? Math.Min(g.Chest, (long)(GearCosts(c, m) * 0.5)) : 0;
    }
    public long AskGuild(Settler who) { long n = GuildGives(who); if (n <= 0) return 0; var g = GuildOf(who)!; g.Chest -= n; g.Asked += n; g.PaidOut += n; GuildHelp += n; g.Fellows.Find(x => x.Who == who)!.Had += n; who.Pay(n); who.Touch(); return n; }
    /// <summary>Whoever undersells the others is not one of them for long; and where a chartered guild holds a monopoly, strangers who stock its wares on a stall answer for it.</summary>
    void Undersells(Booth b)
    {
        EnforceMonopoly(b);
        if (GuildOf(b.Keeper) is not { Least: > 0 } g || Places[b.Place].Market.Id != g.Market) return; var w = Callings.Of(g.Job)!.Makes[0].W; if (b.Has(w) < 1 || b.Ask(w) >= g.Least * 0.95) return;
        LeaveGuild(b.Keeper); Tell("guild", $"The {Callings.Of(g.Job)!.Name}s around {Places[b.Place].Name} put somebody out of their guild for selling under the others.");
    }

    // ---- guild charters & local monopolies ----

    public const long CharterFee = 200, MonopolyFee = 500;
    public const int MonopolyDays = 30;

    Paper? FindPaper(int id)
    {
        if (id <= 0) return null;
        foreach (var s in _settlers) foreach (var p in s.Papers) if (p.Id == id) return p;
        foreach (var c in _chests) foreach (var p in c.Papers) if (p.Id == id) return p;
        foreach (var sp in _spills) if (sp.Papers != null) foreach (var p in sp.Papers) if (p.Id == id) return p;
        foreach (var w in Works) foreach (var p in w.Pinned) if (p.Id == id) return p;
        return null;
    }
    /// <summary>Whether a registered guild's sealed charter paper still exists intact in the land.</summary>
    public bool CharterIntact(Guild g) => g.CharterId > 0 && g.CharterPlacePlusOne > 0 && FindPaper(g.CharterId) is { } p && p.GuildCharterPlusOne == g.Id + 1 && p.Seal == p.Hand && !p.Forged;
    /// <summary>Whether a guild currently holds a valid exclusive right to sell its craft's wares in a settlement.</summary>
    public bool HasMonopoly(Guild g, int place) => g.CharterPlacePlusOne == place + 1 && g.Monopoly && Day <= g.MonopolyUntilDay && CharterIntact(g);

    /// <summary>A guild fellow writes out and seals a physical charter for their guild on a hide or length of cloth.</summary>
    public Spell DraftCharter(Settler who)
    {
        if (!_settlers.Contains(who) || GuildOf(who) is not { Underhand: false } g) return new(false, "You belong to no craft guild.");
        if (who.Papers.Count >= PapersAtMost) return new(false, "You carry as many papers as you can keep in order.");
        if (!who.Spend(Ware.Hide, 1) && !who.Spend(Ware.Cloth, 1)) return new(false, "You have nothing to write on. A hide or length of cloth makes a sheet.");
        int me = _settlers.IndexOf(who); var c = Callings.Of(g.Job)!;
        who.TakePaper(new Paper
        {
            Id = ++_paperIds, Day = Day, Writer = me, Hand = me, Seal = me, Life = who.Lives, Skill = 1,
            GuildCharterPlusOne = g.Id + 1,
            Text = $"Charter of the {c.Name}s' guild around {Places[Markets[g.Market].Seat].Name}, sealed by {Called(me)}."
        });
        who.Penned++; who.Touch();
        return new(true, $"You write out and seal the charter of the {c.Name}s' guild.");
    }

    /// <summary>Presents a carried guild charter at a settlement with a leader or town chest, paying the fee into its chest to register it.</summary>
    public Spell RegisterCharter(Settler who, int place)
    {
        if (!_settlers.Contains(who) || place < 0 || place >= Places.Count || Places[place] is not { Living: true } s) return new(false, "There is no village here.");
        if (IsExiled(who, place)) return new(false, $"{s.Name} has cast you out, and will hear no charter from you.");
        if (s.Leader < 0 && s.ChestDay <= 0) return new(false, $"{s.Name} has neither a leader nor a town chest to register a charter.");
        if (who.Papers.FirstOrDefault(p => p.GuildCharterPlusOne > 0) is not { } paper || _guilds.Find(x => x.Id == paper.GuildCharterPlusOne - 1) is not { } g)
            return new(false, "You carry no guild charter to present.");
        if (s.Market.Id != g.Market) return new(false, $"That guild belongs to another market, not {s.Name}'s.");
        if (GuildOf(who) != g) return new(false, "Only one of the guild's own fellows may register its charter.");
        if (paper.Seal < 0 || paper.Seal != paper.Hand || paper.Forged && paper.Skill <= ClerkSees)
            return new(false, "The charter lacks a true seal or its hand is seen through, and it is refused.");
        if (g.CharterId == paper.Id && g.CharterPlacePlusOne == place + 1) return new(false, $"That charter is registered in {s.Name} already.");
        if (who.Coins < CharterFee) return new(false, $"Registering a charter asks {CharterFee:N0} coins for the chest of {s.Name}.");
        who.Pay(-CharterFee); s.Treasury += CharterFee;
        g.CharterId = paper.Id; g.CharterPlacePlusOne = place + 1; g.Monopoly = false; g.MonopolyUntilDay = 0; who.Touch();
        Tell("guild", $"The {Callings.Of(g.Job)!.Name}s' guild registers its sealed charter at {s.Name}.");
        return new(true, $"You present the sealed charter and pay {CharterFee:N0} coins into the chest of {s.Name}. The {Callings.Of(g.Job)!.Name}s' guild is chartered here.");
    }

    /// <summary>Petitions the leader (or town chest) of the settlement where the guild is chartered for a thirty-day local monopoly on its wares.</summary>
    public Spell GrantMonopoly(Settler who, int place)
    {
        if (!_settlers.Contains(who) || place < 0 || place >= Places.Count || Places[place] is not { Living: true } s) return new(false, "There is no village here.");
        if (IsExiled(who, place)) return new(false, $"{s.Name} has cast you out.");
        if (GuildOf(who) is not { } g || g.CharterPlacePlusOne != place + 1) return new(false, $"Your guild holds no charter registered in {s.Name}.");
        if (!CharterIntact(g)) { g.CharterId = g.CharterPlacePlusOne = g.MonopolyUntilDay = 0; g.Monopoly = false; return new(false, "The sealed charter cannot be produced intact; the registration lapses."); }
        if (s.Leader < 0 && s.ChestDay <= 0) return new(false, $"{s.Name} has nobody to grant a monopoly.");
        if (HasMonopoly(g, place)) return new(false, $"Your guild already holds the sole right to sell its wares openly in {s.Name}.");
        if (who.Coins < MonopolyFee) return new(false, $"A thirty-day monopoly in {s.Name} asks {MonopolyFee:N0} coins.");
        who.Pay(-MonopolyFee);
        long cut = s.Leader >= 0 && !IsPlayed(s.Leader) && Souls[s.Leader].Family is >= 0 and var lf && !Families[lf].Gone ? MonopolyFee / 5 : 0;
        s.Treasury += MonopolyFee - cut; if (cut > 0) Families[Souls[s.Leader].Family].Coins += cut;
        g.Monopoly = true; g.MonopolyUntilDay = Day + MonopolyDays; who.Touch();
        var c = Callings.Of(g.Job)!; Tell("guild", $"{s.Name} grants the {c.Name}s' guild the sole right to sell its wares on stalls there for {MonopolyDays} days.");
        return new(true, $"You pay {MonopolyFee:N0} coins, and {s.Name} grants the {c.Name}s' guild a {MonopolyDays}-day monopoly on stalls here.");
    }

    /// <summary>Revokes or disputes a guild's charter: the settlement's leader may revoke at will, and anybody may dispute a lost, torn, or forged charter (or rival forged paper).</summary>
    public Spell RevokeCharter(Settler actor, int guildId)
    {
        if (!_settlers.Contains(actor) || _guilds.Find(x => x.Id == guildId) is not { CharterPlacePlusOne: > 0 } g) return new(false, "That guild holds no registered charter.");
        int place = g.CharterPlacePlusOne - 1; var s = Places[place];
        bool leader = LedBy(actor) == s;
        bool lost = !CharterIntact(g);
        bool disputed = actor.Papers.Any(p => p.GuildCharterPlusOne == g.Id + 1 && p.Id != g.CharterId);
        if (!leader && !lost && !disputed) return new(false, $"Only who leads {s.Name} may revoke an intact charter without a rival paper.");
        g.CharterId = 0; g.CharterPlacePlusOne = 0; g.Monopoly = false; g.MonopolyUntilDay = 0; actor.Touch();
        var c = Callings.Of(g.Job)!; Tell("guild", $"The charter of the {c.Name}s' guild at {s.Name} is {(leader ? "revoked" : "struck down")}.");
        return new(true, leader ? $"You revoke the charter and monopoly of the {c.Name}s' guild in {s.Name}." : lost ? $"With the sealed charter paper gone, the {c.Name}s' registration in {s.Name} falls." : $"Before two conflicting papers, {s.Name} sets the {c.Name}s' charter aside.");
    }

    /// <summary>The monopolist guild barring a non-guild stranger from openly selling a ware (or any of that craft's wares when null) on a stall in <paramref name="place"/>.</summary>
    public Guild? MonopolyAgainst(Settler who, int place, Ware? ware = null)
    {
        if (place < 0 || place >= Places.Count || OfThePlace(who, place)) return null;
        foreach (var g in _guilds)
        {
            if (!HasMonopoly(g, place) || GuildOf(who) == g) continue;
            var makes = Callings.Of(g.Job)!.Makes;
            if (ware == null || Array.Exists(makes, m => m.W == ware.Value)) return g;
        }
        return null;
    }

    /// <summary>Why a local guild monopoly refuses an outsider's stall or ware in <paramref name="place"/>, or null if permitted.</summary>
    public string? WhyMonopolyBars(Settler who, int place, Ware? ware = null) =>
        MonopolyAgainst(who, place, ware) is { } g
            ? $"The {Callings.Of(g.Job)!.Name}s' guild holds the sole right to sell {(ware is { } w ? Named(w) : "their craft's wares")} on stalls in {Places[place].Name}; outsiders must deal hand to hand or pay the fine."
            : null;

    /// <summary>Stocks a ware on a stall unless a local guild monopoly bars the keeper from openly selling it there.</summary>
    public Spell StockStall(Booth b, Ware w, int count)
    {
        if (!b.Stands) return new(false, "You have no stall standing here.");
        if (IsExiled(b.Keeper, b.Place)) return new(false, $"{Places[b.Place].Name} has cast you out; you cannot keep a stall here.");
        if (WhyMonopolyBars(b.Keeper, b.Place, w) is { } barred) return new(false, barred);
        int n = Shelve(b, w, count);
        return n > 0 ? new(true, $"You set out {n} {Named(w)}.") : new(false, "The stall will not hold any more.");
    }

    /// <summary>Enforces any active guild monopoly in <paramref name="b"/>'s settlement against monopolized wares stocked by a non-guild stranger: clears them from the counter and records a rule fine.</summary>
    public bool EnforceMonopoly(Booth b)
    {
        if (!b.Stands || b.Place < 0 || b.Place >= Places.Count || OfThePlace(b.Keeper, b.Place)) return false;
        var s = Places[b.Place]; bool hit = false; Guild? by = null; long worth = 0;
        for (int i = 0; i < Callings.Wares; i++)
        {
            var w = (Ware)i; int has = b.Has(w); if (has <= 0 || MonopolyAgainst(b.Keeper, b.Place, w) is not { } g) continue;
            by ??= g; hit = true; worth += (long)Math.Ceiling(has * s.Market.Price[i]);
            int back = Unshelve(b, w, has), left = b.Has(w);
            if (left > 0)
            {
                b.Books.Stock[i] = 0;
                var sp = new Spill { Of = b.Keeper, At = b.Plot ?? s.Centre, Day = Day, Free = false }; sp.Goods[i] = left; _spills.Add(sp);
            }
        }
        if (!hit) return false;
        int witness = s.Leader >= 0 && Souls[s.Leader].Alive ? s.Leader : GuardOf(b.Place) is >= 0 and var gd ? gd : s.Families.SelectMany(f => Families[f].Members).FirstOrDefault(m => Souls[m].Alive, -1);
        if (witness >= 0)
        {
            var c = new Wrong { Kind = CrimeKind.Rule, By = b.Keeper, Victim = witness, Family = Souls[witness].Family, Day = Day, Place = b.Place, Look = b.Keeper.Look, Value = Math.Max(10, worth / 2), Witnesses = new[] { witness } };
            c.Knew.Add(witness); c.Told.Add(b.Place); c.Named.Add(b.Place); _wrongs.Add(c);
        }
        b.Keeper.Touch();
        Tell("guild", $"The {Callings.Of(by!.Job)!.Name}s' guild clears an outsider's stall in {s.Name} under its monopoly.");
        return true;
    }
}
