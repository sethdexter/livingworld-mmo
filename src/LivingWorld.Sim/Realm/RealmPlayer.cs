namespace LivingWorld.Sim;

public sealed partial class Settler
{
    [PerWare] readonly int[] _goods = new int[Callings.Wares];
    int GoodsWeight { get { double sum = 0; for (int w = 0; w < _goods.Length; w++) if (w != (int)Ware.Beast) sum += _goods[w] * Callings.Weighs[w]; return (int)Math.Ceiling(sum + PurseWeighs + Packed.Weight); } }
    static Stuff? StuffOf(Ware w) => w switch { Ware.Log => Stuff.Log, Ware.Plank => Stuff.Plank, Ware.Stone => Stuff.Stone, Ware.Ore => Stuff.Ore, Ware.Grain => Stuff.Grain, Ware.Bread => Stuff.Bread, Ware.Iron => Stuff.Tool, Ware.Cloth => Stuff.Cloth, _ => null };
    static Ware? WareOf(Stuff s) => s switch { Stuff.Log => Ware.Log, Stuff.Plank => Ware.Plank, Stuff.Stone => Ware.Stone, Stuff.Ore => Ware.Ore, Stuff.Grain => Ware.Grain, Stuff.Bread => Ware.Bread, Stuff.Tool => Ware.Iron, Stuff.Cloth => Ware.Cloth, _ => null };
    /// <summary>What one of a ware weighs on somebody who carries it. What is gathered and built with weighs as in <see cref="Carries"/>, and a beast walks by itself.</summary>
    public static double Heft(Ware w) => w == Ware.Beast || Callings.Service(w) ? 0 : StuffOf(w) is { } s ? Labour.Weight[(int)s] : Callings.Weighs[(int)w];
    /// <summary>How many of a ware they carry. What can be gathered or built with is the same thing as in <see cref="Carries"/>.</summary>
    public int Has(Ware w) => StuffOf(w) is { } s ? Has(s) : _goods[(int)w];
    public int RoomFor(Ware w) => Callings.Service(w) ? 0 : w == Ware.Beast ? Math.Max(0, OnTheRope - _goods[(int)w]) : StuffOf(w) is { } s ? RoomFor(s) : InSquares(w, Math.Max(0, (int)((Limit - Weight) / Math.Max(0.1, Callings.Weighs[(int)w]))));
    /// <summary>Puts as many in the pack as it will hold. Returns how many went in.</summary>
    public int Take(Ware w, int count) { if (StuffOf(w) is { } s) return Take(s, count); int n = Math.Clamp(count, 0, RoomFor(w)); if (n > 0) { _goods[(int)w] += n; Version++; } return n; }
    /// <summary>False, and nothing is taken, if there are not that many.</summary>
    public bool Spend(Ware w, int count) { if (StuffOf(w) is { } s) return Spend(s, count); if (count < 0 || _goods[(int)w] < count) return false; _goods[(int)w] -= count; Version++; return true; }
}

/// <summary>One thing a family would sell to a settler, or buy from one, today: how many and for how much each.</summary>
public readonly record struct Bargain(Ware What, bool Sells, int Count, int Price);

/// <summary>Bring: goods to where they are wanted. Build: a day's work on something going up. Letter: to kin in another place. Tend: somebody sick. Clear: a road trolls are watching. Field and Craft: a day beside a household on its land or at its bench, a spell at a time.</summary>
public enum TaskKind { Bring, Build, Letter, Tend, Clear, Field, Craft }
/// <summary>Work somebody needs done, and what they will pay for all of it. <paramref name="Client"/> is a family, or -1 for the place itself.</summary>
public sealed record RealmJob(TaskKind Kind, Profession Profession, int Place, int Client, Ware What, int Count, long Pay, Point At, int Target, int Days, string Text, Ware Wages = default, int Measure = 0);

/// <summary>A job somebody has taken on. The pay is set aside until it is done or given up.</summary>
public sealed class Undertaking
{
    public required RealmJob Job { get; set; } public required Settler Who { get; init; } public required int Due { get; init; }
    public long Held { get; internal set; } public int Goods { get; internal set; } public int Did { get; internal set; } public JobState State { get; internal set; } internal int WorkedDay = -1; internal double Had;
    /// <summary>The pieces of a house still to put up for today's building to count, once it is begun.</summary>
    public int Quota { get; internal set; } internal int QuotaDay = -1;
}

/// <summary>A stall kept by a player. While somebody minds it, it sells with everybody else's.</summary>
public sealed partial class Booth
{
    public required int Id { get; init; } public required Settler Keeper { get; set; } public required int Place { get; init; }
    /// <summary>The person hired to stand behind it, or -1.</summary>
    public int Clerk { get; internal set; } = -1;
    public bool Stands { get; internal set; } = true;
    internal readonly Family Books = new() { Id = -1 };
    public long Till => Books.Coins; public int Has(Ware w) => (int)Books.Stock[(int)w]; public int Ask(Ware w) => Books.Ask[(int)w];
    public long TookToday { get; internal set; }
    public const int Holds = 1500;
    /// <summary>What whoever minds it has asked for a day.</summary>
    public int Wage;
    public double Weight { get { double sum = 0; for (int w = 0; w < Callings.Wares; w++) sum += Books.Stock[w] * Callings.Weighs[w]; return sum; } }
    public Point? Plot { get; internal set; }
    public double Facing { get; internal set; }
    public bool Reserved { get; internal set; }
    public bool AtCounter { get; set; }
    /// <summary>Fitted out as a grocer's shop: shelves and barrels behind the counter.</summary>
    public bool Grocer { get; internal set; }
    public bool Manned => Stands && (AtCounter || Clerk >= 0);
}

/// <summary>Something done against the law, who saw it, and where it is known of.</summary>
public sealed partial class Wrong
{
    public required CrimeKind Kind { get; init; } public required Settler By { get; init; } public required int Victim { get; init; } public required int Family { get; init; }
    /// <summary>The player it was done to, if it was not one of the land's own people. Victim and Family are then -1.</summary>
    public Settler? Harmed { get; init; }
    /// <summary>
    /// What the player it was done to can tell of it themselves: whether they were there to see it, and whether they saw a face and not only a
    /// hood. Robbed or struck down they were there; what was taken or broken while they were elsewhere they only found.
    /// </summary>
    public bool HarmedSaw { get; init; } public bool HarmedSawFace { get; init; }
    /// <summary>The places the harmed player has been to with it themselves.</summary>
    public readonly HashSet<int> Complained = new();
    public required int Day { get; init; } public required int Place { get; init; } public required int Look { get; init; } public long Value { get; init; }
    public required IReadOnlyList<int> Witnesses { get; init; } internal readonly HashSet<int> Knew = new();
    /// <summary>The places whose guards have been told, and those that were given a name. News goes with whoever travels.</summary>
    public readonly HashSet<int> Told = new(), Named = new(); public bool Settled { get; internal set; }
    /// <summary>If a disguise framed a villager in place of the real culprit: their soul id plus one, and whether an alibi cleared them.</summary>
    public int FramedSoulPlusOne;
    public bool FrameCleared;
    /// <summary>
    /// The player it was done to has called it settled between the two of them (<see cref="Realm.Forgive"/>). Nothing is owed for the harm any
    /// more. It is only still remembered where people of the land saw it themselves: that is their village's matter, and its own fine stands.
    /// </summary>
    public bool Forgiven { get; internal set; }
    /// <summary>Whether the place has looked over what nobody saw done, and whether that turned up something to know the doer by.</summary>
    public bool Searched { get; internal set; } public bool Clue { get; internal set; }
    /// <summary>The places where a guard was paid to forget it. Nothing more is told of it there.</summary>
    public HashSet<int>? Hushed;
    /// <summary>Whether a place has let it fall or been paid to forget it: it is not raised there again.</summary>
    public bool Quiet(int place) => Hushed?.Contains(place) == true;
    public long Fine => Justice.Fine[(int)Kind] + (Forgiven ? 0 : 2 * Value);
}

/// <summary>
/// The people who are played, in the wider land. They deal with the same families as everybody else, for the same coin. Nothing here
/// is made for them: the jobs are what somebody needs that day, and a crime matters as far as somebody saw it and told.
/// </summary>
public sealed partial class Realm
{
    readonly List<Settler> _settlers = new(); readonly List<Undertaking> _tasks = new(); readonly List<Booth> _booths = new(); readonly List<Wrong> _wrongs = new();
    public IReadOnlyList<Settler> Settlers => _settlers; public IReadOnlyList<Undertaking> Tasks => _tasks; public IReadOnlyList<Booth> Booths => _booths; public IReadOnlyList<Wrong> Wrongs => _wrongs;
    long PlayersCoins => _settlers.Sum(s => s.Coins) + _tasks.Sum(t => t.Held) + _booths.Sum(b => b.Books.Coins) + _holdings.Sum(h => h.Purse) + _benches.Sum(b => b.Till) + _musters.Sum(m => m.Purse) + _spills.Sum(s => s.Coins) + _chests.Sum(c => c.Coins) + _hostels.Sum(h => h.Books.Coins) + _hoards.Sum(h => h.Coins) + _settlers.Sum(s => s.Refused.Sum(l => l.Count));

    /// <summary>A settler comes into the land with whatever coin they bring.</summary>
    /// <summary>Coin that reaches somebody from beyond the hills. It is counted like what newcomers bring.</summary>
    public void Bring(Settler who, long coins) { if (coins <= 0) return; who.Pay(coins); CoinsBrought += coins; }
    public Settler Settle(long coins = 0) { var who = new Settler(); who.Pay(Math.Max(0, coins)); CoinsBrought += Math.Max(0, coins); _settlers.Add(who); return who; }
    /// <summary>Money from nowhere, for a character that tries things out.</summary>
    public void Endow(Settler who, long coins) { who.Pay(coins); CoinsBrought += coins; }
    /// <summary>Equips a rich test newcomer with hammer, horse, sword and shield, bow and arrows.</summary>
    public void OutfitRich(Settler who) { who.Take(Ware.Hammer, 1); who.HasHorse = true; who.HorseFed = 1; who.HorseDry = 0; who.Gain(Arm.SwordAndShield); who.Gain(Arm.Bow); who.Arrows += 24; who.Touch(); }
    /// <summary>A dealing with a household: they know this one a little better, and its head and they have had a while of each other's company.</summary>
    void Know(Settler who, int family) { if (family < 0) return; who._dealings[family] = who.DealingsWith(family) + 1; if (PersonOf(who) is { } me && Head(Families[family]) is { } head) Together(me, head); }
    public Settlement? PlaceAt(Point p, double within = 60) => Places.Where(s => s.Living && Map.Distance(s.Centre, p) < s.Streets.Reach + within).OrderBy(s => Map.Distance(s.Centre, p)).FirstOrDefault();
    /// <summary>The family that lives in a house, or -1.</summary>
    public int FamilyIn(int house) => house >= 0 && house < Houses.Count ? Houses[house].Household : -1;

    // ---- buying and selling ----

    /// <summary>What a family would sell and buy today, at their stall or their door. They sell what is over and buy what they need, or what they can sell on.</summary>
    public List<Bargain> Dealing(Settler who, int family) => Dealing(who, family, false);
    List<Bargain> Dealing(Settler who, int family, bool barter)
    {
        var all = new List<Bargain>(); if (family < 0 || family >= Families.Count || Families[family] is not { Gone: false } f || Shuns(f, who)) return all;
        var m = Places[f.Place].Market; double eats = Eats(f); bool farms = f.Fields.Count > 0;
        foreach (int w in Callings.Goods)
        {
            int over = (int)(f.Stock[w] - Keep(f, (Ware)w, eats, farms)); int ask = f.Ask[w] > 0 ? f.Ask[w] : Math.Max(1, (int)m.Price[w]);
            if (over >= 1 && !Short(f, (Ware)w)) all.Add(new((Ware)w, true, Share(who, f, over), ask));
            var (room, pays) = Wanted(f, (Ware)w, m, eats); if (!barter) room = Math.Min(room, f.Coins / Math.Max(1.0, pays)); if (room >= 1 && pays > 0 && over < 1) all.Add(new((Ware)w, false, (int)room, pays));
        }
        return all;
    }
    /// <summary>What a stall has to lay out, for <see cref="Counter.On"/>: what it would sell to anybody, the dearest four of them.</summary>
    public long OnShow(int family)
    {
        var all = new List<(long Worth, int Ware, int Count)>();
        if (family < 0) { var b = Booths[-1 - family]; foreach (int w in Callings.Goods) if (b.Has((Ware)w) >= 1) all.Add(((long)b.Has((Ware)w) * Math.Max(1, b.Books.Ask[w]), w, b.Has((Ware)w))); }
        else
        {
            var f = Families[family]; var m = Places[f.Place].Market; double eats = Eats(f); bool farms = f.Fields.Count > 0;
            foreach (int w in Callings.Goods) if ((int)(f.Stock[w] - Keep(f, (Ware)w, eats, farms)) is >= 1 and var over && !Short(f, (Ware)w)) all.Add(((long)over * (f.Ask[w] > 0 ? f.Ask[w] : Math.Max(1, (int)m.Price[w])), w, over));
        }
        long on = 0; int at = 0; foreach (var (_, w, count) in all.OrderByDescending(x => x.Worth).Take(4)) on |= (long)(w | Math.Min(255, count) << 8) << 16 * at++;
        return on;
    }
    (double Room, int Pays) Wanted(Family f, Ware w, Market m, double eats)
    {
        double price = m.Price[(int)w], have = f.Stock[(int)w]; bool dealer = f.Members.Exists(i => Souls[i].Calling == Job.Merchant), grocer = f.Members.Exists(i => Souls[i].Calling == Job.Grocer);
        foreach (int i in f.Members) if (Callings.Of(Souls[i].Calling) is { } c) foreach (var (t, n) in c.Takes) if (t == w) return (n * 6 - have, (int)(price * 0.92));
        if (w == Ware.Plank && f.Home is { Complete: false } home) return (home.PlanksWanted(8) - have, (int)(price * 0.95));
        if (w == Ware.Log && have < 7) return (8 - have, (int)(price * 0.92));
        if (Callings.Food(w) && w != Ware.Flour) { if (grocer && Callings.Raw(w)) return ((m.Sold[(int)w] + m.Unmet[(int)w]) * 5 + 4 - have, (int)(price * 0.8)); double need = eats * 5 - Larder(f); if (need > 0) return (need / Callings.Feeds[(int)w], (int)(price * 0.92)); }
        if (w == Ware.Pot && have < RunsLow) return (1, (int)(price * 0.95));
        if (f.Due[(int)w] >= 1) return (Math.Floor(f.Due[(int)w]), (int)(price * 0.95));
        return dealer && price > 30 ? (300 / Math.Max(1, Callings.Weighs[(int)w]) - have, (int)(price * 0.72)) : (0, 0);
    }
    long Levy(Settlement s, long pay) { long dues = (long)(pay * s.Dues); s.Treasury += dues; return pay - dues; }

    /// <summary>Buys from a family at its price. Returns how many and what they cost.</summary>
    public (int Count, long Cost) BuyFrom(Settler who, int family, Ware what, int count)
    {
        if (!_settlers.Contains(who) || Dealing(who, family).FirstOrDefault(b => b.What == what && b.Sells) is not { Count: > 0 } b) return (0, 0);
        int n = (int)Math.Min(Math.Min(count, b.Count), Math.Min(who.Coins / b.Price, who.RoomFor(what))); if (n <= 0) return (0, 0);
        var f = Families[family]; var s = Places[Places[f.Place].Market.Seat]; Sold(f, what); long cost = (long)n * b.Price; who.Pay(-cost); long got = Levy(s, cost); f.Coins += got; f.Took += got; f.Stock[(int)what] -= n; who.Take(what, n);
        s.Market.SoldToday[(int)what] += n; s.Market.PaidToday[(int)what] += cost; Know(who, family); return (n, cost);
    }
    /// <summary>Sells to a family at what it gives. Returns how many and what was paid.</summary>
    public (int Count, long Paid) SellTo(Settler who, int family, Ware what, int count)
    {
        if (!_settlers.Contains(who) || Dealing(who, family).FirstOrDefault(b => b.What == what && !b.Sells) is not { Count: > 0 } b) return (0, 0);
        int n = Math.Min(Math.Min(count, b.Count), who.Has(what)); if (n <= 0 || !who.Spend(what, n)) return (0, 0);
        var f = Families[family]; var s = Places[Places[f.Place].Market.Seat]; long cost = (long)n * b.Price, paid = Levy(s, cost); f.Coins -= cost; f.Stock[(int)what] += n; who.Pay(paid);
        if (f.Due[(int)what] >= 1) { f.Due[(int)what] = Math.Max(0, f.Due[(int)what] - n); f.Stock[(int)what] -= n; }       // put on, or to use, at once
        s.Market.SoldToday[(int)what] += n; s.Market.PaidToday[(int)what] += cost; Know(who, family); return (n, paid);
    }
    /// <summary>Fells a tree for logs, out of the same wood everybody lives by. Returns the logs that went in the pack.</summary>
    public int CutTree(Settler who, Point at, int logs) { int c = Land.At(at); if (c < 0) return 0; int n = Math.Min(logs, Land.LogsIn(Land.Trees[c])); if (n <= 0) return 0; Blunts(who, WearsADay, Ware.Axe); Land.Fell(c, n); Give(who, at, Ware.Log, n); return n; }

    // ---- jobs ----

    /// <summary>What a place and its people need done today and can pay for. The same all day, apart from what has been taken on.</summary>
    public List<RealmJob> Board(int place)
    {
        var all = new List<RealmJob>(); if (place < 0 || place >= Places.Count || Places[place] is not { Living: true } s) return all; var m = s.Market;
        // What a thing costs, and the time of whoever fetches it at what the readiest here would ask for a day; more, the worse it is to go without.
        double ask = ClerkAsks(s); long Fetched(Ware w, int n, double keen) => (long)Math.Ceiling((n * m.Price[(int)w] + ask * Math.Clamp(n * Callings.Weighs[(int)w] / 400, 0.1, 1)) * keen);
        foreach (var w in s.Works.Where(w => !w.Done && (w.Owner >= 0 || !Structure.IsByre(w.Plan))))
        {
            long purse = w.Owner >= 0 ? Families[w.Owner].Coins : s.Treasury; string what = w.Plan == "wall" ? "the wall" : "the new " + Structure.Called(w.Plan);
            Lay(Ware.Plank, w.NeedPlanks - w.Planks, 20); Lay(Ware.Stone, w.NeedStone - w.Stone, 12);
            double can = Math.Min(1, w.NeedPlanks == 0 ? 1 : w.Planks / w.NeedPlanks) * w.NeedDays - w.Days; int days = (int)Math.Min(4, can);
            if (days >= 1) Add(new(TaskKind.Build, Profession.Infrastructure, s.Id, w.Owner, Ware.Building, days, (long)(days * m.Price[(int)Ware.Building] * 0.9), w.Plan == "wall" && s.Wall is { } wall ? wall.Runs[Math.Min(wall.Runs.Count - 1, (int)(w.Share * wall.Runs.Count))].A : w.Place.At, w.Id, 6, $"{days} {(days == 1 ? "day" : "days")} of building on {what}."), purse);
            void Lay(Ware ware, double lacks, int most) { int n = (int)Math.Min(most, Math.Ceiling(lacks)); if (n > 0) Add(new(TaskKind.Bring, Profession.Resources, s.Id, w.Owner, ware, n, Fetched(ware, n, 1), w.Place.At, w.Id, 6, $"{n} {Named(ware)} for {what}."), purse); }
        }
        foreach (int i in s.Families)
        {
            var f = Families[i]; if (f.Gone) continue; var door = Roofed(f) ? f.Home!.Pitch.Door : HomeOf(f); string name = $"the {NameOf(f)} family";
            if (f.Home is { Complete: false } home && home.PlanksWanted(6) - f.Stock[(int)Ware.Plank] is >= 2 and var lack) { int n = (int)Math.Min(20, lack); Add(new(TaskKind.Bring, Profession.Resources, s.Id, f.Id, Ware.Plank, n, Fetched(Ware.Plank, n, 1), home.Pitch.Door, -1, 5, $"{n} planks for the house {name} are building."), f.Coins); }
            if (f.Home is { Complete: false, Planks: > 0 } half) { int days = Math.Clamp(half.Planks / 8, 1, 4); Add(new(TaskKind.Build, Profession.Infrastructure, s.Id, f.Id, Ware.Building, days, (long)(days * m.Price[(int)Ware.Building] * 0.9), half.Pitch.Door, -1, 6, $"{days} {(days == 1 ? "day" : "days")} of building on the house {name} are putting up."), f.Coins); }
            int cold = (int)((Season >= 2 ? 8 : 4) - f.Stock[(int)Ware.Log]); if (cold >= 3) Add(new(TaskKind.Bring, Profession.Resources, s.Id, f.Id, Ware.Log, cold, Fetched(Ware.Log, cold, 1 + f.Cold), door, -1, 5, $"{cold} logs for the hearth of {name}{(Season == 3 ? ", who are cold" : "")}."), f.Coins);
            double eats = Eats(f); if (Larder(f) < eats * 1.5) { int n = (int)Math.Ceiling(eats * 4 / Callings.Feeds[(int)Ware.Grain]); Add(new(TaskKind.Bring, Profession.Food, s.Id, f.Id, Ware.Grain, n, Fetched(Ware.Grain, n, 1 + f.Hunger + 0.5 * f.Short), door, -1, 3, $"{n} grain for {name}, whose larder is bare."), f.Coins); }
            DayWork(f, s, ask, door, name, j => Add(j, f.Coins));
            // Up to two things they have gone without the longest of what nobody here has to sell.
            var lacking = Callings.Goods.Where(w => !Callings.Service((Ware)w) && m.OnSale[w] < 1 && f.Due[w] - f.Stock[w] >= 1).OrderByDescending(w => f.Due[w] - f.Stock[w]).Take(2);
            foreach (int none in lacking) { var w = (Ware)none; int n = (int)Math.Min(3, f.Due[none] - f.Stock[none]); Add(new(TaskKind.Bring, Profession.Transportation, s.Id, f.Id, w, n, Fetched(w, n, 1), door, -1, 8, $"{Counted(n, w)} for {name}, who have gone without. There {(n == 1 ? "is" : "are")} none to be had here."), f.Coins); }
            foreach (int k in f.Members)
            {
                var p = Souls[k];
                if (p.Sick) Add(new(TaskKind.Tend, Profession.Medical, s.Id, f.Id, Ware.Herb, 1, (long)(m.DaysPay * (0.2 + 0.6 * (1 - p.Health)) * (0.5 + Math.Min(1.5, f.Coins / (2 * Comfort * m.DaysPay))) + m.Price[(int)Ware.Herb]), door, p.Id, 2, $"{p.Name} lies sick. Herbs, and somebody who knows them."), f.Coins);
                if (Callings.Of(p.Calling) is { Takes.Length: > 0 } c) foreach (var (t, need) in c.Takes) if (f.Stock[(int)t] < need && m.OnSale[(int)t] < need) { int n = Math.Max(1, (int)Math.Min(need * 3, 250 / Math.Max(1, Callings.Weighs[(int)t]))); Add(new(TaskKind.Bring, Callings.Food(t) ? Profession.Food : Profession.Transportation, s.Id, f.Id, t, n, Fetched(t, n, 1.25), door, -1, 8, $"{n} {Named(t)} for {p.Name}, {c.Name}. There is none to be had here."), f.Coins); }
                foreach (int kin in new[] { p.Mother, p.Father })
                    if (kin >= 0 && Souls[kin] is { Alive: true } q && q.Family >= 0 && Families[q.Family] is { Gone: false } g && g.Place != s.Id && Own(p.Id, Day / 5, 32) < 0.35)
                    { double far = Map.Distance(s.Centre, Places[g.Place].Centre); Add(new(TaskKind.Letter, Profession.Communication, s.Id, f.Id, Ware.Writing, 1, (long)Math.Ceiling(ask * (0.1 + 2 * far / (Walk * WorkHours))), Roofed(g) ? g.Home!.Pitch.Door : HomeOf(g), g.Id, 6, $"A letter from {p.Name} to {q.Name} in {Places[g.Place].Name}, {far / 1000:0.0} km."), f.Coins); break; }
            }
        }
        foreach (var clan in Clans) if (clan.Lurk is { } lair && Places[Nearest(lair.At).Market.Seat] == s) Add(new(TaskKind.Clear, Profession.Infrastructure, s.Id, -1, Ware.Iron, lair.Members.Count, (long)Math.Min(s.Treasury, Bounty(s, lair)), lair.At, clan.Id, 12, $"{lair.Members.Count} {They(clan)} hold the road {Map.Distance(lair.At, s.Centre) / 1000:0.0} km out. Drive them off."), s.Treasury);
        return all;

        // A sick person who has had their visit is not offered again while it is remembered, cured or not.
        void Add(RealmJob j, long purse) { if (j.Kind == TaskKind.Bring && j.Client >= 0 && JustSold(Families[j.Client], j.What)) return; j = InGoods(j); if (j.Pay > 0 && (j.Measure > 0 || purse >= j.Pay + 100) && !(j.Kind == TaskKind.Bring && all.Exists(o => o.Kind == j.Kind && o.Client == j.Client && o.Target == j.Target && o.What == j.What)) && !_tasks.Exists(t => (t.State == JobState.Open || t.State == JobState.Done && j.Kind == TaskKind.Tend) && t.Job.Kind == j.Kind && t.Job.Place == j.Place && t.Job.Client == j.Client && t.Job.Target == j.Target && t.Job.What == j.What)) all.Add(j); }
    }
    public static string Named(Ware w) => w switch { Ware.Log => "logs", Ware.Plank => "planks", Ware.Stone => "stones", Ware.Beast => "beasts", Ware.Hide => "hides", Ware.Pot => "pots", Ware.Clay => "lumps of clay", Ware.Herb => "bundles of herbs", Ware.Candle => "candles", Ware.Lantern => "lanterns", Ware.Iron => "bars of iron", Ware.Knife => "knives", Ware.Rod => "fishing rods", Ware.Pestle => "pestles and mortars", Ware.Shears => "shears", Ware.Tongs => "tongs", >= Ware.Axe => w.ToString().ToLowerInvariant() + "s", _ => w.ToString().ToLowerInvariant() };
    /// <summary>So many of a ware, in words: one log, two logs.</summary>
    public static string Counted(double n, Ware w) => $"{n:0} {(n != 1 ? Named(w) : w switch { Ware.Clay => "lump of clay", Ware.Herb => "bundle of herbs", Ware.Shoes => "pair of shoes", Ware.Clothes => "set of clothes", Ware.Iron => "bar of iron", Ware.Knife => "knife", Ware.Pestle => "pestle and mortar", Ware.Shears or Ware.Tongs => "pair of " + Named(w), Ware.Log or Ware.Plank or Ware.Stone or Ware.Beast or Ware.Hide or Ware.Pot or Ware.Candle or >= Ware.Lantern => Named(w)[..^1], _ => Named(w) })}";

    public bool TakeUp(Settler who, Profession p) { if (!_settlers.Contains(who) || !who.Career.TakeUp(p, Day)) return false; who.Touch(); return true; }
    /// <summary>Why a settler cannot have a job, or null if they can. Say <paramref name="listed"/> for one read off the <see cref="Board"/> this moment, which saves reading it again.</summary>
    public string? WhyNot(Settler who, RealmJob j, bool listed = false)
    {
        if (!_settlers.Contains(who)) return "Nobody knows you here."; if (!listed && !Board(j.Place).Contains(j)) return "That has been seen to.";
        if (_tasks.Count(t => t.Who == who && t.State == JobState.Open) >= who.Career.JobsAtOnce(Day)) return "You have as many jobs in hand as you can see to.";
        if (j.Client >= 0 && who.Career.RefusedBy(j.Client, Day)) return "You let them down, and they have not forgotten.";
        return j.Client >= 0 && Shuns(Families[j.Client], who) || j.Client < 0 && FineOn(who, j.Place) > 0 ? "They want nothing to do with you." : null;
    }
    public Undertaking? TakeJob(Settler who, RealmJob j)
    {
        if (WhyNot(who, j) != null) return null;
        if (j.Measure > 0) { if (Families[j.Client].Stock[(int)j.Wages] < j.Measure) return null; Families[j.Client].Stock[(int)j.Wages] -= j.Measure; }
        else if (j.Client >= 0) Families[j.Client].Coins -= j.Pay; else Places[j.Place].Treasury -= j.Pay;
        var t = new Undertaking { Job = j, Who = who, Due = Day + j.Days, Held = j.Measure > 0 ? 0 : j.Pay, Goods = j.Measure, Had = j.Client >= 0 ? Have(Families[j.Client], j.What) : 0 }; _tasks.Add(t); who.Touch(); return t;
    }
    /// <summary>Does what can be done for a job where the settler stands: hands over goods, puts in a day's work, delivers, tends. Trolls count as driven off once <see cref="Slay"/> or fear has emptied the place.</summary>
    public JobStep Work(Undertaking t, Point at)
    {
        var j = t.Job; var who = t.Who; if (t.State != JobState.Open) return No("That job is over."); if (Overtaken(t)) return NoMore(t); if (j.Kind is TaskKind.Field or TaskKind.Craft) return WorkBeside(t, at); if (j.Kind != TaskKind.Clear && Map.Distance(at, j.At) > HireBoard.Near) return No("Not here.");
        var client = j.Client >= 0 ? Families[j.Client] : null; var w = j.Target >= 0 && j.Kind is TaskKind.Bring or TaskKind.Build ? Works.Find(x => x.Id == j.Target) : null;
        switch (j.Kind)
        {
            case TaskKind.Bring:
                int n = Math.Min(who.Has(j.What), j.Count - t.Did); if (n <= 0) return No($"You have no {Named(j.What)} with you."); who.Spend(j.What, n); t.Did += n;
                if (w != null) { if (j.What == Ware.Stone) w.Stone = Math.Min(w.NeedStone, w.Stone + n); else w.Planks = Math.Min(w.NeedPlanks, w.Planks + n); w.Version++; } else if (client != null) client.Stock[(int)j.What] += n; break;
            case TaskKind.Build:
                if (t.WorkedDay == Day) return No("You have done a day's work here. Come back tomorrow.");
                // On a house a day's building is so many pieces of it, each put up by hand where it is wanted: the day counts when the last of them stands.
                // shortcut: a mill, a wall or a house whose old work must come down first is still a day at a stroke; give those pieces when they are drawn piece by piece.
                if (w == null && client?.Home is { Complete: false } site)
                {
                    BeginDay(t, site);
                    // Where neither the household nor the builder has the planks for any piece marked, the day counts with what stands.
                    if (t.Quota > 0 && site.Marked(Day).Exists(p => PlanksFor(p) <= Math.Max(site.Planks, who.Has(Ware.Plank)))) return No("Put up what is marked by hand: B, pick the piece, and click where it goes.");
                    t.Quota = 0;
                }
                t.WorkedDay = Day; t.Did++; if (w != null) { w.Days = Math.Min(w.NeedDays, w.Days + 1); w.Version++; } break;
            case TaskKind.Letter: t.Did = 1; Know(who, j.Target); break;
            case TaskKind.Tend:
                if (!who.Spend(Ware.Herb, 1)) return No("You need a bundle of herbs."); t.Did = 1; var p = Souls[j.Target]; if (p.Alive && _rng.Chance(HireBoard.Cures(who.Career.WorksAt(Profession.Medical, Day), who.Career.Practises(Profession.Medical, Day)))) p.Sick = false; p.Health = Math.Min(1, p.Health + 0.15); break;
            case TaskKind.Clear: if (Clans[j.Target].Lurk != null) return No("They are still there."); t.Did = j.Count; Soothe(Places[j.Place], 0.1); break;
        }
        if (t.Did < j.Count) { who.Touch(); return new(true, false, 0, 0, false, j.Kind == TaskKind.Build ? $"{j.Count - t.Did} more to go." : $"{j.Count - t.Did} more {Named(j.What)}."); }
        var end = Finish(t);
        return j.Kind != TaskKind.Tend ? end : end with { Say = (Souls[j.Target].Sick ? "They are easier, but still ill. " : "The fever breaks. ") + end.Say };
        static JobStep No(string say) => new(false, false, 0, 0, false, say);
    }
    JobStep Finish(Undertaking t)
    {
        var j = t.Job; var who = t.Who; long paid = t.Held; t.Held = 0; who.Pay(paid); t.State = JobState.Done; who.Career.Done++; Know(who, j.Client);
        bool own = who.Career.Practises(j.Profession, Day); if (t.Goods > 0) { Give(who, j.At, j.Wages, t.Goods); t.Goods = 0; } int xp = own ? 12 + (int)Math.Min(60, (j.Measure > 0 ? j.Pay : paid) / 25) : 0; bool up = own && who.Career.Gain(j.Profession, xp); who.Touch(); return new(true, true, paid, xp, up, j.Measure > 0 ? $"Done. They give you {Wage(j)}." : $"Done. {paid} coins.");
    }
    /// <summary>The pieces a day's building on this job still asks today, each put up by hand. None where the work is not on a house with its timber by it: there a day is a day.</summary>
    public int PiecesToday(Undertaking t) => t is { State: JobState.Open, Job: { Kind: TaskKind.Build, Target: < 0, Client: >= 0 } } && t.WorkedDay != Day && Families[t.Job.Client].Home is { Complete: false } h ? t.QuotaDay == Day ? Math.Min(t.Quota, h.Marked(Day).Count) : h.Marked(Day).Count : 0;

    static int PlanksFor(in Laid p) => Lots.PartOf(p.Piece)?.Planks ?? 0;
    void BeginDay(Undertaking t, House site) { if (t.QuotaDay == Day) return; t.QuotaDay = Day; site.Mark(Day); t.Quota = site.Marked(Day).Count; if (t.Quota == 0) site.Build(1, Roofed(Families[t.Job.Client])); }
    /// <summary>The pieces marked on the house of a job, any of which may go up next.</summary>
    public List<Laid> PiecesWanted(Undertaking t) => PiecesToday(t) > 0 ? Families[t.Job.Client].Home!.Marked(Day) : new();
    /// <summary>Whether there are planks for any of them, the household's or the builder's own.</summary>
    public bool CanPutUp(Undertaking t) => PiecesWanted(t).Exists(p => PlanksFor(p) <= Math.Max(Families[t.Job.Client].Home!.Planks, t.Who.Has(Ware.Plank)));

    /// <summary>How far from their own feet somebody puts a piece up, as on a house of their own.</summary>
    public const double PieceReach = 14;
    /// <summary>
    /// Puts a piece up by hand on the house of a job, aimed as on a house of the builder's own. It goes up only where the drawing has one
    /// marked for today: of the household's planks if they lie on the plot, else of the builder's own, which the household pays for at the
    /// going price as far as its coins go. So a household with its timber by it pays less. The day counts with the last of them.
    /// </summary>
    public JobStep PutUpFor(Undertaking t, string piece, Point spot, int floor, int turns, Point from)
    {
        static JobStep No(string say) => new(false, false, 0, 0, false, say);
        if (PiecesToday(t) <= 0 || Lots.PartOf(piece) is not { } part) return No("Nothing is wanted here today."); var who = t.Who; var client = Families[t.Job.Client]; var site = client.Home!;
        if (Map.Distance(spot, from) > PieceReach || Map.Distance(from, t.Job.At) > HireBoard.Near) return No("Too far away. Walk closer.");
        var (goes, match, why) = Raising.Aim(site.Pitch.Place, site.Standing(), site.Marked(Day), part, spot, floor, turns); if (match < 0) return No(why!);
        // A wall put up through the builder would leave them stuck in it.
        if (part.Role == Role.Wall && goes.Y < 1) { var (x, z) = site.Pitch.Of(from); bool eastWest = goes.Turn % 180 == 0; if (Math.Abs((eastWest ? z : x) - (eastWest ? goes.Z : goes.X)) < 0.6 && Math.Abs((eastWest ? x : z) - (eastWest ? goes.X : goes.Z)) < 1.4) return No("You are standing in the way."); }
        int needs = PlanksFor(goes); long pay = 0; bool theirs = site.Planks >= needs;
        if (!theirs && who.Has(Ware.Plank) < needs) return No($"It takes {needs} planks. They have {site.Planks} by the house and you carry {who.Has(Ware.Plank)}.");
        BeginDay(t, site); if (!site.PutUp(goes, Roofed(client))) return No("Something stands there already.");
        if (theirs) site.Planks -= needs; else { pay = Math.Min(client.Coins, (long)Math.Ceiling(needs * Places[t.Job.Place].Market.Price[(int)Ware.Plank])); who.Spend(Ware.Plank, needs); client.Coins -= pay; who.Pay(pay); }
        who.Touch(); string paid = pay > 0 ? $" They pay you {pay} coins for your planks." : "";
        if (--t.Quota > 0) return new(true, false, pay, 0, false, $"That one stands. {t.Quota} more {(t.Quota == 1 ? "piece" : "pieces")} today.{paid}");
        var done = Work(t, t.Job.At); return done with { Say = done.Say + paid };
    }
    public void GiveUp(Undertaking t) { if (t.State != JobState.Open) return; t.State = JobState.Failed; Back(t); t.Who.Career.Failed++; if (t.Job.Client >= 0) t.Who.Career.LetDown(t.Job.Client, Day); t.Who.Touch(); }
    void Back(Undertaking t) { if (t.Goods > 0) { Families[t.Job.Client].Stock[(int)t.Job.Wages] += t.Goods; t.Goods = 0; } if (t.Job.Client >= 0 && !Families[t.Job.Client].Gone) Families[t.Job.Client].Coins += t.Held; else Places[t.Job.Place].Treasury += t.Held; t.Held = 0; }

    // ---- a stall ----

    public static long PlotPrice(Settlement s) => 30L * RentAt(s);
    public bool CanPlot(Settler who, Settlement s, Point at) =>
        s.Living && s.Market.Seat == s.Id && PlaceAt(at) == s &&
        Map.Distance(at, s.Centre) <= s.Streets.SquareAt(Math.Atan2(at.Y - s.Centre.Y, at.X - s.Centre.X)) &&
        !_booths.Any(b => (b.Stands || b.Reserved) && b.Place == s.Id && b.Keeper == who);

    public string? BuyPlot(Settler who, Settlement s, Point at, double facing)
    {
        if (!CanPlot(who, s, at) || !_settlers.Contains(who) || FineOn(who, s.Id) > 0 || _booths.Count(b => (b.Stands || b.Reserved) && b.Keeper == who) >= Shopkeeping.ShopsAtOnce(who.Career.WorksAt(Profession.Commerce, Day))) return "You cannot take another plot here.";
        if (WhyNoStall(who, s.Id) is { } barred) return barred;
        if (LacksLeave(who, at) is { } village && !who.Papers.Any(p => p.BuildsIn == village.Id + 1)) return $"Ask the leader of {village.Name} for leave to build here.";
        long price = PlotPrice(s); if (who.Coins < price) return "You have not enough for the plot.";
        if (s.Streets.OnPlot(at, 1.6) || Land.Wet(at) || _booths.Any(b => (b.Stands || b.Reserved) && b.Plot is { } p && Map.Distance(p, at) < RealmFrames.StallApart)) return "There is no room for a stall here.";
        if (BeginsPlot(who, at) is { } no) return no;
        who.Pay(-price); s.Treasury += price;
        var b = new Booth { Id = _booths.Count, Keeper = who, Place = s.Id, Plot = at, Facing = facing, Stands = false, Reserved = true }; b.Books.Place = s.Id; _booths.Add(b); who.Touch(); return null;
    }
    public bool BuildStall(Settler who, Booth b, Point at)
    {
        if (b.Keeper != who || !b.Reserved || b.Plot is not { } plot || Map.Distance(at, plot) > 2.8 || !Places[b.Place].Living || !who.Spend(Ware.Plank, StallPlanks)) return false;
        b.Reserved = false; b.Stands = true; who.Touch(); return true;
    }
    public const int ShopPlanks = 6;
    public bool FitGrocer(Booth b)
    {
        if (!b.Stands || b.Grocer || !b.Keeper.Spend(Ware.Plank, ShopPlanks)) return false;
        b.Grocer = true; b.Keeper.Touch(); return true;
    }
    /// <summary>Ground by the square costs a thirtieth part of what a stall there takes.</summary>
    public static int RentAt(Settlement s) => 1 + (int)(s.Market.Turnover / Math.Max(3, s.Market.Stalls.Count) / 30);
    /// <summary>About what somebody would want for a day at a stall here: what the readiest of them asks.</summary>
    public int ClerkAsks(Settlement s) => (int)Math.Ceiling(Able(s).Where(p => p.Calling is not Job.Guard && Callings.Of(p.Calling) is not { Craft: true }).Select(Asks).DefaultIfEmpty(s.Market.DaysPay).Min());
    /// <summary>Who in a place could do with a day's work minding something for somebody, whoever asks least first.</summary>
    IEnumerable<Soul> WouldMind(Settlement s, Settler keeper) => Able(s).Where(p => p.Calling is not Job.Guard && !Shuns(Families[p.Family], keeper) && Families[p.Family].Trip?.Who != p.Id && Callings.Of(p.Calling) is not { Craft: true } && !KeepsFor(p.Id)).OrderBy(Asks);
    /// <summary>Hires somebody who could do with the work, or the one named. False if nobody will.</summary>
    public bool HireClerk(Booth b, int soul = -1)
    {
        if (!b.Stands || b.Clerk >= 0) return false; var who = WouldMind(Places[b.Place], b.Keeper).FirstOrDefault(p => soul < 0 || p.Id == soul);
        if (who == null) return false; b.Clerk = who.Id; b.Wage = (int)Math.Ceiling(Asks(who)); who.Doing = Doing.Work; Know(b.Keeper, who.Family); b.Keeper.Touch(); return true;
    }
    public int Shelve(Booth b, Ware w, int count) { if (!b.Stands || Callings.Service(w)) return 0; int n = Math.Min(Math.Min(count, b.Keeper.Has(w)), (int)((Booth.Holds - b.Weight) / Math.Max(0.1, Callings.Weighs[(int)w]))); if (n <= 0 || !b.Keeper.Spend(w, n)) return 0; b.Books.Stock[(int)w] += n; if (b.Books.Ask[(int)w] == 0) b.Books.Ask[(int)w] = GoesFor(Places[b.Place].Market, w); return n; }
    public int Unshelve(Booth b, Ware w, int count) { int n = b.Keeper.Take(w, Math.Min(count, b.Has(w))); b.Books.Stock[(int)w] -= n; return n; }
    public bool SetAsk(Booth b, Ware w, int price) { if (!b.Stands || price < 1 || price > 1_000_000) return false; b.Books.Ask[(int)w] = price; b.Keeper.Touch(); return true; }
    /// <summary>Puts coins in the till, or takes them out if the number is negative. Returns what was moved.</summary>
    public long MoveCoins(Booth b, long coins) { long n = coins > 0 ? Math.Min(coins, b.Keeper.Coins) : -Math.Min(-coins, b.Books.Coins); b.Keeper.Pay(-n); b.Books.Coins += n; return n; }
    public void CloseBooth(Booth b)
    {
        if (b.Reserved) { b.Reserved = false; b.Keeper.Touch(); return; }
        if (!b.Stands) return; MoveCoins(b, -b.Books.Coins);
        var left = new Spill { Of = b.Keeper, At = b.Plot ?? Places[b.Place].Centre, Day = Day, Free = false };
        b.Books.Stock[(int)Ware.Plank] += StallPlanks;
        for (int w = 0; w < Callings.Wares; w++) { var what = (Ware)w; Unshelve(b, what, b.Has(what)); left.Goods[w] = b.Has(what); b.Books.Stock[w] = 0; }
        if (left.Goods.Any(n => n > 0)) _spills.Add(left);
        b.Stands = b.AtCounter = false; b.Clerk = -1;
        foreach (var x in _benches) if (x.ShopBooth == b.Id) { x.Shop = false; x.ShopBooth = -1; x.Most = 0; if (x.Till > 0) { x.Keeper.Pay(x.Till); x.Till = 0; } }
        b.Keeper.Touch();
    }

    // ---- the law ----

    /// <summary>What a settler was seen or not seen to do. A view gives the people who could see it; <see cref="RealmFrames"/> works that out.</summary>
    internal Deed Wronged(CrimeKind kind, Settler who, int victim, long value, long coins, int goods, List<int> saw)
    {
        var v = Souls[victim]; int place = Families[v.Family].Place; if (kind == CrimeKind.Killing) saw.Remove(victim);
        var c = new Wrong { Kind = kind, By = who, Victim = victim, Family = v.Family, Day = Day, Place = place, Look = who.Look, Value = value, Witnesses = saw }; int guards = 0;
        var framed = TakenFor(who); bool anyFooled = false;
        foreach (int id in saw)
        {
            var p = Souls[id];
            if (framed != null && framed.Family != p.Family) anyFooled = true;
            else if (PutsANameTo(who, p)) c.Knew.Add(id);
            if (p.Calling == Job.Guard) { guards++; c.Told.Add(place); if (c.Knew.Contains(id)) c.Named.Add(place); }
        }
        if (framed != null && anyFooled)
        {
            c.FramedSoulPlusOne = framed.Id + 1;
            foreach (int id in saw) if (Souls[id].Family != framed.Family) Moves(Souls[id], framed.Id, -0.25);
        }
        _wrongs.Add(c); HeldAgainst(c); Catches(who, saw, kind, but: kind == CrimeKind.Robbery ? victim : -1);      // whoever has a purse asked of them has answered already
        who.Touch(); return new(true, saw.Count == 0 ? "Nobody saw." : guards > 0 ? "A guard saw you." : saw.Count == 1 ? "Somebody saw you." : $"{saw.Count} people saw you.", coins, goods, saw.Count, guards);
    }
    internal Deed TakeGoods(Settler who, int victim, int count, List<int> saw, Ware? only = null)
    {
        var f = Families[Souls[victim].Family]; int best = -1; foreach (int w in Callings.Goods) if ((only == null || (int)only == w) && f.Stock[w] >= 1 && who.RoomFor((Ware)w) > 0 && (best < 0 || f.Stock[w] * Callings.Remembered[w] > f.Stock[best] * Callings.Remembered[best])) best = w;
        if (best < 0) return new(false, "There is nothing here worth taking, or your pack is full.", 0, 0, 0, 0); int n = who.Take((Ware)best, (int)Math.Min(count, f.Stock[best])); f.Stock[best] -= n;
        Places[f.Place].Stolen += 0.015 * n * Places[f.Place].Market.Price[best];
        return Wronged(CrimeKind.Theft, who, victim, (long)(n * Places[f.Place].Market.Price[best]), 0, n, saw);
    }
    internal Deed TakePurse(Settler who, int victim, List<int> saw)
    {
        var f = Families[Souls[victim].Family]; long coins = Math.Min(f.Coins / Justice.PurseShare, Justice.MostInPurse); if (coins <= 0) return new(false, "They have nothing on them.", 0, 0, 0, 0);
        f.Coins -= coins; who.Pay(coins); return Wronged(CrimeKind.Robbery, who, victim, coins, coins, 0, saw);
    }
    /// <summary>Wounds one of the land's people by hand, and says whether they died of it and what of it was a wrong.</summary>
    /// <summary>What is left of somebody beaten as far as they can be without dying of it.</summary>
    public const double BeatenDown = 0.05;
    internal (bool Died, Deed? Deed) Beats(Settler who, int victim, int harm, bool first, List<int> saw)
    {
        // Like anybody, they are beaten down before they are killed: the blow that would end them leaves them at the edge, and only one more finishes it.
        var p = Souls[victim]; p.Health = p.Health <= BeatenDown && harm > 0 ? 0 : p.Health - harm / 100.0 <= 0 ? BeatenDown : p.Health - harm / 100.0; if (p.Health > 0) return (false, first ? Wronged(CrimeKind.Blows, who, victim, 0, 0, 0, saw) : null);
        // Whoever saw the blows it began with sees the killing too, and tells of that. Whoever saw only the blows still knows of those.
        _wrongs.RemoveAll(o => o.Kind == CrimeKind.Blows && o.By == who && o.Victim == victim && Day - o.Day <= 1 && !o.Settled && o.Witnesses.All(id => id == victim || saw.Contains(id)));
        return (true, Murder(who, victim, saw));
    }
    internal Deed Murder(Settler who, int victim, List<int> saw)
    {
        var p = Souls[victim]; string where = Places[Families[p.Family].Place].Name; var deed = Wronged(CrimeKind.Killing, who, victim, 0, 0, 0, saw); p.FellDay = Day; Die(p, "by violence"); Tell("crime", $"{p.Name} of {where} has been murdered."); return deed;
    }

    /// <summary>What has been done to somebody played by others who are played, and is not settled or forgotten.</summary>
    public IEnumerable<Wrong> WrongsDoneTo(Settler harmed) => _wrongs.Where(c => c.Harmed == harmed && !c.Settled && !c.Forgiven);
    /// <summary>What one who is played has taken from another or broken of theirs, as far as it is not settled: what would make the harm good.</summary>
    public long HarmDoneTo(Settler harmed, Settler by) => WrongsDoneTo(harmed).Where(c => c.By == by).Sum(c => c.Value);
    /// <summary>
    /// The one it was done to stands by the one who did it and calls it settled between them, for whatever has passed from hand to hand
    /// (<see cref="GiveCoins"/>, <see cref="Give"/>): that is theirs to agree. What the land knew of only through them is over: no village
    /// looks for the other any more or keeps away from them for it. What people of the land saw with their own eyes stays their village's
    /// matter: its fine for the peace broken stands, but nothing is owed for the harm, and nothing comes back to the harmed from an arrest.
    /// </summary>
    /// <returns>How many wrongs are over, how many stay a village's matter, and words for the one who forgave.</returns>
    public (int Over, int Stays, string Say) Forgive(Settler harmed, Settler by)
    {
        if (!Beside(harmed, by)) return (0, 0, "Stand by them to say it."); int over = 0, stays = 0;
        foreach (var c in _wrongs) { if (c.Harmed != harmed || c.By != by || c.Settled || c.Forgiven) continue; c.Forgiven = true; if (c.Witnesses.Count == 0) { c.Settled = true; over++; } else stays++; }
        if (over + stays == 0) return (0, 0, "You have nothing against them that is not settled or forgotten."); _wrongs.RemoveAll(c => c.Settled); harmed.Touch(); by.Touch();
        return (over, stays, stays == 0 ? "It is settled between you. Nobody looks for them on your word any more." : $"It is settled between you.{(over > 0 ? " What only you could tell of is over." : "")} {(stays == 1 ? "One thing was" : $"{stays} things were")} seen by people of the land: that stays between them and the village, though nothing is owed for your loss.");
    }
    /// <summary>
    /// Somebody played tells the village they stand in what was done to them. What they saw themselves the place is told of as by any witness:
    /// the clothes if the face was hidden, the face too if it was not, and then guards know the one who did it whatever they wear. What they
    /// only found done, a door broken or a chest emptied while they were away, they can describe nobody for. Returns how many wrongs each was
    /// true of, and words for them; nothing at all away from a village or where the village will not hear them.
    /// </summary>
    public (int Named, int Described, int Unseen, string Say) TellOf(Settler harmed, Point at)
    {
        if (!_settlers.Contains(harmed) || PlaceAt(at) is not { } s) return (0, 0, 0, "There is nobody here to tell."); if (Shuns(s, harmed)) return (0, 0, 0, $"Nobody at {s.Name} will hear you while you are wanted here yourself.");
        int named = 0, described = 0, unseen = 0;
        foreach (var c in WrongsDoneTo(harmed))
        {
            if (!c.HarmedSaw || c.Quiet(s.Id)) { unseen++; c.Complained.Add(s.Id); continue; }
            bool news = c.Complained.Add(s.Id); c.Told.Add(s.Id); if (c.HarmedSawFace) { c.Named.Add(s.Id); named++; } else described++; if (news) harmed.Touch();
        }
        string say = named + described + unseen == 0 ? "You have nothing to tell that is not settled or forgotten."
            : string.Join(" ", new[] { named > 0 ? $"{s.Name} knows now who did {(named == 1 ? "it" : $"{named} of these things")} to you, by their face." : "", described > 0 ? $"You could only say what {(described == 1 ? "the one who did it" : "they")} had on: {s.Name} will look for the clothes for {Justice.DescriptionFades} days." : "", unseen > 0 ? $"{(unseen == 1 ? "One thing was" : $"{unseen} things were")} done while you were away. You saw nobody, and can only say that it happened." : "" }.Where(x => x != ""));
        return (named, described, unseen, say);
    }
    /// <summary>
    /// News of a wrong goes where people go: with a carter to the far market and home again, and with a household that walks in to market and
    /// back. Of any one wrong a quarter of them have something to say, more of them the graver it is; those tell it wherever they come, the
    /// name where a name is known and the clothes where only those are.
    /// </summary>
    void WrongsWith(Family f, int from, int to)
    {
        foreach (var c in _wrongs) if (!c.Settled && Own(f.Id, c.Day, 34) < 0.25 + 0.25 * Justice.Weighs[(int)c.Kind]) { if (c.Quiet(to)) continue; if (c.Named.Contains(from) && c.Named.Add(to)) c.By.Touch(); if (c.Told.Contains(from)) c.Told.Add(to); }
    }
    /// <summary>What the guards of a place want of somebody they have a name for.</summary>
    public long FineOn(Settler who, int place) => _wrongs.Where(c => c.By == who && !c.Settled && c.Named.Contains(place)).Sum(c => c.Fine);
    /// <summary>Whether the guards of a place would stop them: for a name and a face they can see, or for clothes they were told of.</summary>
    public bool LookedFor(Settler who, int place) => _wrongs.Exists(c => c.By == who && !c.Settled && (c.Named.Contains(place) && (!who.Hooded || GuardsLook(who, place)) || c.Told.Contains(place) && c.Look == who.Look && Day - c.Day <= Justice.DescriptionFades));
    /// <summary>The guards of a place have them. They pay, or work off what they cannot in gaol, and whoever was robbed gets it back.</summary>
    public (long Paid, int Days) Arrest(Settler who, int place) => Arrest(who, place, null);
    /// <summary>The same, with the place's own part of what is paid going to whoever brought them in (<see cref="BringIn"/>).</summary>
    (long Paid, int Days) Arrest(Settler who, int place, Settler? broughtBy)
    {
        var mine = _wrongs.Where(c => c.By == who && !c.Settled && (c.Named.Contains(place) || c.Told.Contains(place) && c.Look == who.Look)).ToList(); Hear(who, place, mine); long owed = mine.Sum(c => c.Fine), paid = Math.Min(owed, who.Coins), left = paid; if (owed == 0) return (0, 0); who.Pay(-paid);
        left = Settle(mine, left);
        if (broughtBy != null) broughtBy.Pay(left); else Places[place].Treasury += left; _wrongs.RemoveAll(c => c.Settled); who.Touch(); return (paid, (int)Math.Min(Justice.MostDays, (owed - paid + Justice.DayWorksOff - 1) / Justice.DayWorksOff));
    }
    /// <summary>Those who were harmed have back what they lost, as far as the coins go. Returns what is left of them.</summary>
    long Settle(List<Wrong> all, long left)
    {
        foreach (var c in all) { c.Settled = true; if (c.Harmed == null && Families[c.Family].Gone) continue; long back = c.Forgiven ? 0 : Math.Min(left, c.Value); if (c.Harmed is { } h) h.Pay(back); else Families[c.Family].Coins += back; left -= back; }
        return left;
    }
    /// <summary>They come of their own accord and pay all that a place holds against them by name, before a guard has them. It is settled everywhere then. False if there is nothing, or not coins enough.</summary>
    public bool PayFine(Settler who, int place)
    {
        var mine = _wrongs.Where(c => c.By == who && !c.Settled && c.Named.Contains(place)).ToList(); long owed = mine.Sum(c => c.Fine); if (owed <= 0 || who.Coins < owed) return false;
        who.Pay(-owed); Places[place].Treasury += Settle(mine, owed); _wrongs.RemoveAll(c => c.Settled); who.Touch(); return true;
    }
    /// <summary>Whether a family will have nothing to do with a settler.</summary>
    public bool Shuns(Family f, Settler who)
    {
        if (Grudge(f, who)) return true; if (PersonOf(who) is { } me && Head(f) is { } head && FeelingAbout(head, me.Id) < -Friend) return true;
        foreach (var c in _wrongs)
        {
            if (c.By != who || c.Settled) continue; if (c.Named.Contains(f.Place) && (!who.Hooded || who.DealingsWith(f.Id) >= Justice.KnowsWell)) return true;
            foreach (int id in c.Knew) if (Souls[id].Family == f.Id) return true; if (c.Look == who.Look) foreach (int id in c.Witnesses) if (Souls[id].Family == f.Id) return true;
        }
        return Wary(f, who);
    }

    // ---- a day of it ----

    void PlayersDay()
    {
        if (_settlers.Count == 0) return;
        foreach (var who in _settlers.ToArray()) { Sup(who); Drinks(who); Stables(who); GoesOff(who); Sleep(who); Longs(who); }
        FiresDay(); KinDay(); HoldingsDay(); LentBack(); WaysDay(); GroundDay(); ChestsDay(); GuestsDay();
        foreach (var b in _booths)
        {
            if (b.Reserved && !Places[b.Place].Living) CloseBooth(b); if (!b.Stands) continue; for (int w = 0; w <= (int)Ware.Cheese; w++) b.Books.Stock[w] *= (float)Callings.Lasts[w];
            var s = Places[b.Place]; b.TookToday = b.Books.Took; b.Books.Took = 0; long rent = Math.Min(b.Books.Coins, RentAt(s)); b.Books.Coins -= rent; s.Treasury += rent; if (!s.Living) { CloseBooth(b); continue; }
            Undersells(b); if (b.Clerk < 0) continue; var p = Souls[b.Clerk]; if (!p.Alive || Families[p.Family].Place != b.Place || b.Books.Coins < b.Wage) { b.Clerk = -1; b.Wage = 0; continue; } b.Books.Coins -= b.Wage; Families[p.Family].Coins += b.Wage; Families[p.Family].Took += b.Wage;
        }
        foreach (var t in _tasks) if (t.State == JobState.Open) { if (Overtaken(t)) NoMore(t); else if (Day > t.Due) GiveUp(t); else if (t.Job.Client >= 0 && Families[t.Job.Client].Gone || t.Job.Kind is TaskKind.Bring or TaskKind.Build && t.Job.Target >= 0 && Works.Find(w => w.Id == t.Job.Target) is null or { Done: true } || t.Job.Kind == TaskKind.Build && t.Job.Target < 0 && Families[t.Job.Client].Home is null or { Complete: true }) 
            {
                // Seen to by others before they were through: what they did is paid for, and the rest of the money goes back.
                long earned = t.Held * t.Did / Math.Max(1, t.Job.Count); t.Held -= earned; t.Who.Pay(earned); t.Who.Touch(); t.State = JobState.Off; Back(t);
            } }
        _tasks.RemoveAll(t => t.State != JobState.Open && Day - t.Due > 5);
        foreach (var c in _wrongs)
        {
            // Those who saw it decide whether to tell. The one it was done to does.
            if (Day - c.Day <= 3 && !c.Named.Contains(c.Place) && !c.Quiet(c.Place)) foreach (int id in c.Witnesses) { var p = Souls[id]; if (!p.Alive) continue; bool knew = c.Knew.Contains(id); if (!_rng.Chance(id == c.Victim ? 1 : 0.15 + 0.35 * Justice.Weighs[(int)c.Kind] - (knew ? 0.05 * c.By.DealingsWith(p.Family) : 0))) continue; c.Told.Add(c.Place); if (knew) c.Named.Add(c.Place); }
        }
        _wrongs.RemoveAll(c => c.Settled || c.Named.Count == 0 && Day - c.Day > Justice.DescriptionFades);
    }
}
