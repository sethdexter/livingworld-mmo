namespace LivingWorld.Sim;

public sealed partial class Settler
{
    readonly HashSet<Arm> _arms = new();
    /// <summary>How many of each clan's trolls they have brought down and not yet been paid for, by the clan's number.</summary>
    internal readonly Dictionary<int, int> Slain = new();
    /// <summary>Whether they have a thing to fight with.</summary>
    public bool Owns(Arm arm) => arm == Arm.None || _arms.Contains(arm);
    public int Trophies => Slain.Values.Sum();
    internal void Gain(Arm arm) { _arms.Add(arm); Version++; }
}

/// <summary>What a household would make to fight with, and for how much.</summary>
public readonly record struct Forging(Arm Arm, int Price);

/// <summary>
/// Trolls and one person on foot. Each troll makes up its own mind: hunger drives it on, the odds and what it has heard of them hold
/// it back, and at its own camp it has nowhere else to go. The blows themselves are in <see cref="Fray"/>.
/// </summary>
/// <summary>What somebody does when their purse is demanded of them.</summary>
public enum Answer { None, Yields, Runs, Fights }

public sealed partial class Realm
{
    /// <summary>With more nerve than the first a troll comes for somebody, and with less than the second it breaks off and goes.</summary>
    const double Comes = 0.42, Breaks = 0.24;

    /// <summary>How ready a troll is to fight somebody just now, from about 0 to 1.</summary>
    /// <param name="whole">How sound it is, from 0 to 1.</param>
    /// <param name="mates">Other trolls about it who would fight, and <paramref name="folk"/> townspeople who stand with the settler.</param>
    public double Nerve(int troll, double whole, int mates, Settler who, Arm arm, int folk, Point at)
    {
        if (troll < 0 || troll >= Souls.Count || Souls[troll] is not { Clan: >= 0 } p) return 0; var clan = Clans[p.Clan];
        double hunger = clan.Living ? Math.Clamp(1 - clan.Food / clan.Members.Count / 18, 0, 1) : 1;
        double ours = TrollStrength * (0.25 + 0.75 * whole) * (1 + 0.7 * mates), theirs = (arm == Arm.None ? 0.3 : 1.1) * (0.4 + 0.6 * who.Health / 100) + folk * FolkStrength;
        double odds = ours * ours / (ours * ours + theirs * theirs), food = 0; for (int w = 0; w < Callings.Wares; w++) if (Callings.Food((Ware)w)) food += who.Has((Ware)w) * Callings.Feeds[w];
        double worth = Math.Min(1, food / 20 + who.Coins / 4000.0);        // what they can see they have on them
        return odds * (0.55 + 0.5 * hunger + 0.25 * p.Nature.Restless - 0.2 * p.Nature.Careful) + 0.15 * worth + (Map.Distance(at, clan.Camp) < 70 ? 0.35 : 0) - 0.3 * clan.Fears.GetValueOrDefault(who);
    }
    public bool ComesFor(int troll, double whole, int mates, Settler who, Arm arm, int folk, Point at) => Nerve(troll, whole, mates, who, arm, folk, at) > Comes;
    public bool LosesHeart(int troll, double whole, int mates, Settler who, Arm arm, int folk, Point at) => Nerve(troll, whole, mates, who, arm, folk, at) < Breaks;

    /// <summary>A settler has struck down a troll. They have what it carried, its clan has one fewer and will think twice, and if it was watching a road the rest may leave it.</summary>
    /// <returns>The coins it had on it, or -1 if there was no such troll.</returns>
    public long Slay(Settler who, int troll)
    {
        if (!_settlers.Contains(who) || troll < 0 || troll >= Souls.Count || Souls[troll] is not { Clan: >= 0 } p || !_downed.Add(troll)) return -1;
        // One that is to fall in today's battle is dead already as far as the day goes. They were only quicker.
        if (!p.Alive && p.FellDay < Day - 1) { return -1; }
        var clan = Clans[p.Clan]; long had = p.Alive && clan.Members.Count > 0 ? clan.Coins / clan.Members.Count : 0; bool lair = clan.Lurk?.Members.Contains(troll) == true;
        clan.Coins -= had; who.Pay(had); who.Slain[clan.Id] = who.Slain.GetValueOrDefault(clan.Id) + 1; who.TrollsKilled++; clan.Fears[who] = Math.Min(1, clan.Fears.GetValueOrDefault(who) + 0.12);
        if (p.Alive)
        {
            p.FellDay = Day - 1; TrollDies(p); Drops(troll);
            if (lair && clan.Lurk is { } l && (l.Members.Count < 3 || _rng.Chance(0.15))) { clan.Lurk = null; clan.StruckDay = Day + 10; Tell("battle", "The trolls have left the road."); }
        }
        who.Touch(); return had;
    }
    readonly HashSet<int> _downed = new();

    // ---- those who stand beside them ----

    /// <summary>With more heart than the first somebody comes to help, and with less than the second they get away while they can.</summary>
    public const double Helps = 0.5, Falters = 0.3;

    /// <summary>
    /// How much somebody would risk just now to stand beside a settler against trolls, from about 0 to 1: the odds as they see them, their
    /// own door and children near by, kin already in it, what the settler is to them, and what they are like.
    /// </summary>
    /// <param name="whole">How sound they are, from 0 to 1.</param>
    /// <param name="trolls">Trolls in the fight, and <paramref name="beside"/> the people who already stand against them.</param>
    /// <param name="about">Grown neighbours within sight who have not made up their minds. Nobody likes to be first and alone, and in a crowd some are sure to follow.</param>
    public double Heart(int person, double whole, int trolls, IReadOnlyCollection<int> beside, int about, Settler who, Arm arm, Point at)
    {
        if (person < 0 || person >= Souls.Count || Souls[person] is not { Alive: true, Clan: < 0, Sick: false } p || p.Years(Day) is < 16 or > 62) return 0;
        var f = Families[p.Family]; var s = Places[f.Place]; bool guard = p.Calling == Job.Guard; double sound = 0.3 + 0.7 * whole * p.Health;
        double ours = (guard ? p.Armed ? GuardStrength : StaveStrength : FolkStrength) * sound + beside.Sum(i => i == person ? 0 : Strength(Souls[i])) + (arm == Arm.None ? 0.2 : 1) * (who.Health / 100.0) + 0.35 * FolkStrength * Math.Min(12, about), theirs = Math.Max(1, trolls) * TrollStrength, odds = ours * ours / (ours * ours + theirs * theirs);
        double door = Math.Clamp(1 - Map.Distance(at, HomeOf(f)) / 220, 0, 1), young = f.Members.Count(i => Souls[i].Years(Day) < 14); bool alone = young > 0 && Adults(f) == 1, kin = beside.Any(i => i != person && Souls[i].Family == p.Family);
        return 0.5 * odds + door * (0.15 + 0.05 * Math.Min(4, young)) + (kin ? 0.25 : 0) - (alone ? 0.15 : 0) + Math.Min(0.2, 0.03 * who.DealingsWith(f.Id)) - (Shuns(f, who) ? 0.4 : 0)
            // A guard lives by this, as long as it is the place that pays them.
            + (guard && Map.Distance(at, s.Centre) < s.Streets.Reach + 300 ? 0.3 : 0) + 0.2 * p.Nature.Restless - 0.3 * p.Nature.Careful - 0.35 * (1 - sound);
    }
    public bool StandsBy(int person, double whole, int trolls, IReadOnlyCollection<int> beside, int about, Settler who, Arm arm, Point at) => Heart(person, whole, trolls, beside, about, who, arm, at) > Helps;
    public bool Falter(int person, double whole, int trolls, IReadOnlyCollection<int> beside, int about, Settler who, Arm arm, Point at) => Heart(person, whole, trolls, beside, about, who, arm, at) < Falters;

    /// <summary>
    /// How much somebody would risk to strike back at a settler who sets about people here, from about 0 to 1: the odds as they see them, whether
    /// it was they who were struck or one of their own, their own door near by, what the settler is to them, and what they are like. Alone they
    /// mostly run. Among neighbours they mostly do not.
    /// </summary>
    /// <param name="struck">Everybody the settler has struck in this fight.</param>
    /// <param name="with">Others with something in hand who stand with the settler.</param>
    public double Spite(int person, IReadOnlyCollection<int> struck, IReadOnlyCollection<int> beside, int about, Settler who, Arm arm, int with, Point at)
    {
        if (person < 0 || person >= Souls.Count || Souls[person] is not { Alive: true, Clan: < 0, Family: >= 0, Sick: false } p || p.Years(Day) is < 16 or > 62) return 0;
        var f = Families[p.Family]; double sound = 0.3 + 0.7 * p.Health; bool kin = struck.Any(i => i != person && Souls[i].Family == p.Family);
        double ours = FolkStrength * sound + beside.Sum(i => i == person ? 0 : Strength(Souls[i])) + 0.35 * FolkStrength * Math.Min(12, about), theirs = Math.Max(0.1, (arm == Arm.None ? 0.3 : 1.1) * (0.4 + 0.6 * who.Health / 100.0) + 0.9 * with), odds = ours * ours / (ours * ours + theirs * theirs);
        double door = Math.Clamp(1 - Map.Distance(at, HomeOf(f)) / 220, 0, 1); bool alone = f.Members.Any(i => Souls[i].Years(Day) < 14) && Adults(f) == 1;
        return 0.5 * odds + 0.15 * door + (struck.Contains(person) ? 0.2 : 0) + (kin ? 0.3 : 0) - (alone ? 0.15 : 0) - Math.Min(0.2, 0.03 * who.DealingsWith(f.Id)) + (Shuns(f, who) ? 0.1 : 0) + 0.2 * p.Nature.Restless - 0.3 * p.Nature.Careful - 0.35 * (1 - sound);
    }
    public bool StrikesBack(int person, IReadOnlyCollection<int> struck, IReadOnlyCollection<int> beside, int about, Settler who, Arm arm, int with, Point at) => Spite(person, struck, beside, about, who, arm, with, at) > Helps;
    public bool GivesOver(int person, IReadOnlyCollection<int> struck, IReadOnlyCollection<int> beside, int about, Settler who, Arm arm, int with, Point at) => Spite(person, struck, beside, about, who, arm, with, at) < Falters;
    /// <summary>
    /// What somebody does when a settler with a weapon in hand demands their purse. They fight if they have the heart for it. Otherwise they run or
    /// give it up: whoever has little can spare it least, whoever is restless would sooner chance it, and whoever is careful or hurt would not.
    /// </summary>
    public Answer AnswerTo(Settler who, int person, int about, Arm arm, int with, Point at)
    {
        if (person < 0 || person >= Souls.Count || Souls[person] is not { Alive: true, Clan: < 0, Family: >= 0 } p) return Answer.None; if (p.Calling == Job.Guard) return Answer.Fights;
        if (StrikesBack(person, new[] { person }, Array.Empty<int>(), about, who, arm, with, at)) return Answer.Fights; var f = Families[p.Family];
        double little = Math.Clamp(1 - f.Coins / (30 * Math.Max(1.0, Places[f.Place].Market.DaysPay)), 0, 1), near = Math.Clamp(1 - Map.Distance(at, HomeOf(f)) / 220, 0, 1);
        return 0.25 + 0.3 * little + 0.2 * near + 0.3 * p.Nature.Restless - 0.4 * p.Nature.Careful - 0.4 * (1 - p.Health) - 0.1 * with > Bolts ? Answer.Runs : Answer.Yields;
    }
    /// <summary>With more against giving in than this, somebody runs.</summary>
    const double Bolts = 0.4;
    /// <summary>People have beaten a settler down and have hold of them. Their place knows now who it was that did what they saw, hood or no hood, and deals with it.</summary>
    public (Settlement Where, long Paid, int Days) HandedOver(Settler who, int by)
    {
        var place = Places[Families[Souls[by].Family].Place]; foreach (var c in _wrongs) if (c.By == who && !c.Settled && !c.Quiet(place.Id) && (c.Victim >= 0 && Families[c.Family].Place == place.Id || c.Witnesses.Contains(by))) c.Named.Add(place.Id);
        var (paid, days) = Arrest(who, place.Id); return (place, paid, days);
    }

    /// <summary>Somebody who stood with a settler has brought a troll down. What it had on it is theirs.</summary>
    public void SlainBy(int person, int troll, Settler who)
    {
        if (person < 0 || troll < 0 || Souls[troll] is not { Clan: >= 0 } p || !_downed.Add(troll) || !p.Alive) return;
        var clan = Clans[p.Clan]; var f = Families[Souls[person].Family]; long had = clan.Members.Count > 0 ? clan.Coins / clan.Members.Count : 0; clan.Coins -= had; if (f.Gone) Places[f.Place].Treasury += had; else f.Coins += had;
        clan.Wary[f.Place] = Math.Min(1, clan.Wary.GetValueOrDefault(f.Place) + 0.05); p.FellDay = Day - 1; TrollDies(p); Drops(troll); Tell("battle", $"{Souls[person].Name} of {Places[f.Place].Name} brings down a troll.", -1, Day - 1); Know(who, f.Id);
    }
    /// <summary>Trolls have struck down somebody who stood with a settler. Most are carried home; as in any battle, about one in three is not. True if they died.</summary>
    public bool Struck(int person, Settler who)
    {
        if (person < 0 || Souls[person] is not { Alive: true, Clan: < 0 } p) return false; Know(who, p.Family); Alarm(Places[Families[p.Family].Place], 0.03);
        if (!_rng.Chance(0.35)) { p.Health = Math.Min(p.Health, 0.35); return false; }
        p.FellDay = Day - 1; Killed++; Die(p, "fighting trolls"); return true;
    }

    /// <summary>Trolls have struck a settler down. They take food as they are hungry, and coin, and leave them. Somebody from the nearest place finds them.</summary>
    public (Settlement Where, long Coins, int Food) Beaten(Settler who, int troll, Point at)
    {
        var clan = Clans[Souls[troll].Clan]; double hunger = clan.Living ? Math.Clamp(1 - clan.Food / clan.Members.Count / 18, 0, 1) : 0; int taken = 0; long coins = 0;
        if (clan.Living)
        {
            coins = (long)(who.Coins * (0.15 + 0.25 * hunger)); who.Pay(-coins); clan.Coins += coins;
            for (int w = 0; w < Callings.Wares; w++) if (Callings.Food((Ware)w) && (int)Math.Ceiling(who.Has((Ware)w) * (0.4 + 0.6 * hunger)) is > 0 and var n && who.Spend((Ware)w, n)) { clan.Food += n * Callings.Feeds[w]; taken += n; }
            clan.Fears[who] = clan.Fears.GetValueOrDefault(who) * 0.5;
        }
        who.ComeRound(); return (Nearest(at), coins, taken);
    }

    // ---- what a place gives for a dead troll ----

    /// <summary>What a place would pay for the trolls somebody has brought down near it: more the more afraid it is, and no more than it has.</summary>
    public long RewardIn(Settler who, int place)
    {
        var s = Places[place]; int n = Near(who, s).Sum(k => who.Slain[k]);
        return Math.Min(s.Treasury, (long)(n * TrollStrength / FolkStrength * 0.5 * s.Market.DaysPay * (0.15 + s.Dread)));
    }
    IEnumerable<int> Near(Settler who, Settlement s) => who.Slain.Keys.Where(k => Map.Distance(Clans[k].Camp, s.Centre) < Strikes);
    public long ClaimReward(Settler who, int place)
    {
        long pay = RewardIn(who, place); if (pay <= 0 || !_settlers.Contains(who)) return 0; var s = Places[place]; int n = 0;
        foreach (int k in Near(who, s).ToList()) { n += who.Slain[k]; who.Slain.Remove(k); }
        s.Treasury -= pay; who.Pay(pay); Soothe(s, Math.Min(0.4, 0.04 * n)); Tell("battle", $"{s.Name} pays for {n} dead {(n == 1 ? "troll" : "trolls")}."); return pay;
    }

    // ---- arms ----

    /// <summary>What goes into each: bars of iron, logs, and the smith's time in days.</summary>
    static readonly (Arm Arm, int Iron, int Wood, double Days)[] Forged = { (Arm.Axe, 1, 1, 0.15), (Arm.Spear, 1, 1, 0.25), (Arm.Hammer, 1, 0, 0.15), (Arm.Pick, 1, 1, 0.15), (Arm.Maul, 2, 1, 0.3), (Arm.SwordAndShield, 3, 2, 1), (Arm.Dagger, 1, 0, 0.15) };
    IEnumerable<(Arm Arm, Handwork? Recipe, Soul Maker, int Price)> Commissions(Settler who, int family)
    {
        if (family < 0 || family >= Families.Count || Families[family] is not { Gone: false } f || Shuns(f, who)) yield break;
        var m = Places[f.Place].Market;
        Soul? Maker(Job job) => f.Members.Select(i => Souls[i]).FirstOrDefault(p => p.Calling == job && !p.Sick && who.Serving(p.Id));
        if (Maker(Job.Smith) is { } smith)
            foreach (var (arm, iron, wood, days) in Forged) if (!who.Owns(arm) && f.Stock[(int)Ware.Iron] >= iron && f.Stock[(int)Ware.Log] >= wood)
                yield return (arm, null, smith, (int)Math.Ceiling(iron * Math.Max(f.Ask[(int)Ware.Iron], m.Price[(int)Ware.Iron]) + wood * m.Price[(int)Ware.Log] + days * Asks(smith)));

        foreach (var h in Handworks)
        {
            if (h.Makes is not (Arm.Bow or Arm.Longbow) && h.Arrows == 0 && h.Wears == Armour.None) continue;
            if (h.Makes != Arm.None && who.Owns(h.Makes)) continue;
            if (h.Wears != Armour.None && (who.Armour != Armour.None || who.Packed.Suits.Any(a => a.Armour == h.Wears))) continue;
            if (Maker(h.Craft) is not { } maker || h.Takes.Any(t => f.Stock[(int)t.W] < t.N)) continue;
            double materials = h.Takes.Sum(t => t.N * Math.Max(f.Ask[(int)t.W], m.Price[(int)t.W]));
            // Scale labour from the spear's ten strokes for a quarter day.
            yield return (h.Makes, h, maker, (int)Math.Ceiling(materials + h.Parts.Sum(p => p.Needs) / 40.0 * Asks(maker)));
        }
    }

    public List<Forging> Forges(Settler who, int family) => Commissions(who, family).Where(x => x.Arm != Arm.None).Select(x => new Forging(x.Arm, x.Price)).ToList();
    public bool Forge(Settler who, int family, Arm arm) => arm != Arm.None && Commission(who, family, arm, null);

    bool Commission(Settler who, int family, Arm arm, Handwork? recipe)
    {
        if (!_settlers.Contains(who)) return false;
        var x = Commissions(who, family).FirstOrDefault(o => o.Arm == arm && (arm != Arm.None || o.Recipe == recipe));
        if (x.Price <= 0 || who.Coins < x.Price) return false;
        var f = Families[family];
        if (x.Recipe is { } h)
        {
            foreach (var (w, n) in h.Takes) f.Stock[(int)w] -= n;
            if (h.Wears != Armour.None) PutOn(who, h.Wears, 0);
            if (h.Arrows > 0) { who.Arrows += h.Arrows; who.Touch(); }
        }
        else
        {
            var (_, iron, wood, _) = Forged.First(q => q.Arm == arm); f.Stock[(int)Ware.Iron] -= iron; f.Stock[(int)Ware.Log] -= wood;
        }
        who.Pay(-x.Price); long got = Levy(Places[Places[f.Place].Market.Seat], x.Price); f.Coins += got; f.Took += got;
        if (arm != Arm.None) GiveArm(who, who.Stood ?? Places[f.Place].Centre, arm, Made(x.Maker, f, arm, who));
        Know(who, family); return true;
    }

    /// <summary>Bags from a tanner or shoemaker and a cart from a joiner, out of the household's own leather and planks.</summary>
    IEnumerable<(string Id, string Name, int Price, Func<bool> Do)> Outfitting(Settler who, int family)
    {
        if (family < 0 || family >= Families.Count || Families[family] is not { Gone: false } f || Shuns(f, who)) yield break;
        var m = Places[f.Place].Market;
        Soul? Maker(params Job[] jobs) => f.Members.Select(i => Souls[i]).FirstOrDefault(p => jobs.Contains(p.Calling) && !p.Sick && who.Serving(p.Id));
        int Price(Ware w, int n, Soul maker) => (int)Math.Ceiling(n * Math.Max(f.Ask[(int)w], m.Price[(int)w]) + 0.25 * Asks(maker));
        bool Buys(Ware w, int n, int price)
        {
            if (!_settlers.Contains(who) || who.Coins < price || f.Stock[(int)w] < n) return false;
            f.Stock[(int)w] -= n; who.Pay(-price); long got = Levy(Places[Places[f.Place].Market.Seat], price); f.Coins += got; f.Took += got; Know(who, family); return true;
        }
        if (Maker(Job.Tanner, Job.Shoemaker) is { } leather)
            foreach (var one in Bags.Each)
            {
                int n = Bags.Leather(one);
                if (who.On.HasFlag(one) || one == Slings.Saddlebags && !who.HorseWith || f.Stock[(int)Ware.Leather] < n) continue;
                int price = Price(Ware.Leather, n, leather);
                yield return ($"bag.{(int)one}", one.ToString(), price, () => { if (who.On.HasFlag(one) || !Buys(Ware.Leather, n, price)) return false; who.Wear(one, true); who.Touch(); return true; });
            }
        if (Maker(Job.Joiner) is { } joiner && !who.HasCart && f.Stock[(int)Ware.Plank] >= PlanksForACart)
        {
            int price = Price(Ware.Plank, PlanksForACart, joiner);
            yield return ("cart", "Cart", price, () => { if (who.HasCart || !Buys(Ware.Plank, PlanksForACart, price)) return false; who.HasCart = true; StandCart(who, who.Stood ?? Places[f.Place].Centre, 0); who.Touch(); return true; });
        }
    }
}
