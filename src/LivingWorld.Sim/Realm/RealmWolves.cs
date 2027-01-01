namespace LivingWorld.Sim;

/// <summary>One wolf. It is grown the winter after the spring it was born in.</summary>
public sealed class Wolf { public int Id, Born; }

/// <summary>Wolves that hunt together, and the ground they think of as theirs.</summary>
public sealed class Pack
{
    public int Id; public Point Den, At;
    public readonly List<Wolf> Wolves = new();
    /// <summary>How well fed they are, from 0 for starving to 1.</summary>
    public double Fed = 0.8;
    /// <summary>The place whose beasts they last took, and how many they have had from it lately. -1 for none.</summary>
    public int Robbed = -1;
    /// <summary>Where they killed today, if it was somebody's beast.</summary>
    public bool Raids; public Point Kill; internal double Carcass;
    public int MigratedOn = -99;
}

public sealed partial class Settlement
{
    /// <summary>How many beasts wolves have lately had from here. It is forgotten in time.</summary>
    public double Wolfed; internal int WolfTold = -99, WolfPaid = -99;
}
public sealed partial class Settler
{
    /// <summary>How many wolves they have killed that had taken a place's beasts, and not yet been paid for, by the place's number.</summary>
    internal readonly Dictionary<int, int> WolvesFor = new();
}

/// <summary>What there is to be met with in the woods: which it is of its kind, where, and whose.</summary>
/// <param name="Id">Its own number, above those of people. <see cref="Realm.IsWolf"/> and <see cref="Realm.IsBoar"/> tell them apart.</param>
/// <param name="Pack">The pack's number, or for boar the stretch of land they root in.</param>
public readonly record struct Creature(int Id, int Pack, Point At, double Size);

/// <summary>
/// Wolves and boar. A pack lives on the same game as hunters and trolls do. Where there is plenty it stays in its woods, breeds and sends its
/// young off to find woods of their own. Where people and trolls have hunted the game out it goes hungry, and then it goes for the beasts at
/// grass, those nobody minds first. A place that loses beasts will pay to be rid of them. Boar are part of the game itself: one killed is so much less of it.
/// </summary>
public sealed partial class Realm
{
    /// <summary>Whether there are any. A land that was made without them, or before there were such, has them from the day this is set.</summary>
    public bool Wolves { get => Options.Wolves; set => Options.Wolves = value; }
    public IReadOnlyList<Pack> Packs => _packs;
    readonly List<Pack> _packs = new(); int _nextPack, _nextWolf; bool _wolvesCame;
    public int WolfKills, WolvesStarved, WolvesHunted;
    readonly HashSet<int> _boarDown = new(); int _boarOf = -1;

    const int WolfIds = 2_000_000, BoarIds = 3_000_000;
    public static bool IsWolf(int id) => id is >= WolfIds and < BoarIds;
    public static bool IsBoar(int id) => id is >= BoarIds and < DarkIds;

    /// <summary>What a wolf eats in a day, in meat, how far a pack goes from its den for it, how far apart packs live and how near to people they will den.</summary>
    const double WolfEats = 0.4, Ranges = 1500, PacksApart = 3200, FromPeople = 900;
    /// <summary>The game, in meat, that a pack wants about its den, and the most that will stay together.</summary>
    const double PackNeeds = 900; const int PackMost = 7;
    /// <summary>How a winter's hunt goes against one in summer, when the young deer are gone and the rest have gathered where the snow is thin, and how often they take what stands about unminded on their way.</summary>
    const double WinterHunt = 0.5, InPassing = 0.05;
    /// <summary>What a beast killed at grass feeds, in meat, and a boar's meat and hide.</summary>
    const double BeastFeeds = 14; public const int BoarMeat = 7, BoarHide = 2;

    // ---- the year of a pack ----

    void WolvesDay()
    {
        if (!Options.Wolves) return; if (!_wolvesCame) { _wolvesCame = true; Settle(); }
        foreach (var s in Places) { s.Wolfed *= 0.985; if (s.Wolfed > 0.5) HuntsWolves(s); }
        foreach (var p in _packs.ToArray()) if (p.Wolves.Count > 0) Lives(p); _packs.RemoveAll(p => p.Wolves.Count == 0);
        // Wolves come in over the hills to woods that have none.
        if (DayOfYear == 100 && _packs.Count < 3 && Dens().FirstOrDefault() is { Room: > PackNeeds } den) Den(den.At, 3);
    }
    void Settle() { while (_packs.Count < 16 && Dens().FirstOrDefault() is { Room: > PackNeeds } den) Den(den.At, 3 + (int)(4 * Own(_packs.Count, Options.Seed, 201))); }
    Pack Den(Point at, int wolves) { var p = new Pack { Id = _nextPack++, Den = at, At = at }; for (int i = 0; i < wolves; i++) p.Wolves.Add(new Wolf { Id = WolfIds + _nextWolf++, Born = Day - 200 - 100 * i }); _packs.Add(p); return p; }

    /// <summary>Woods where another pack could live, those with the most game first.</summary>
    IEnumerable<(Point At, double Room)> Dens()
    {
        const int n = WildStock.Side; var all = new List<(Point At, double Room)>();
        for (int i = 0; i < n * n; i++)
        {
            if (WildStock.Left(Wild.Game, i) < 60) continue; double room = 0; foreach (int k in Around(i, 2)) room += WildStock.Left(Wild.Game, k); if (room < PackNeeds) continue;
            if (Thicket(i, 7) is not { } at || _packs.Exists(p => Map.Distance(p.Den, at) < PacksApart) || Places.Exists(s => s.Living && Map.Distance(s.Centre, at) < FromPeople) || Clans.Exists(c => c.Living && Map.Distance(c.Camp, at) < 700)) continue;
            all.Add((at, room));
        }
        return all.OrderByDescending(d => d.Room);
    }
    static IEnumerable<int> Around(int stretch, int reach)
    {
        const int n = WildStock.Side; int x = stretch % n, y = stretch / n;
        for (int j = Math.Max(0, y - reach); j <= Math.Min(n - 1, y + reach); j++) for (int i = Math.Max(0, x - reach); i <= Math.Min(n - 1, x + reach); i++) yield return j * n + i;
    }
    /// <summary>A spot under the trees in a stretch of land, away from where people live, or null if there is none to speak of.</summary>
    Point? Thicket(int stretch, int seed)
    {
        const int n = WildStock.Cells; int x0 = stretch % WildStock.Side * n, y0 = stretch / WildStock.Side * n;
        for (int k = 0; k < 14; k++)
        {
            int c = (y0 + (int)(n * Own(stretch, seed + k * 131, 202))) * Land.Side + x0 + (int)(n * Own(stretch, seed + k * 131, 203)); if (Land.Trees[c] < 70 || !Untilled(Land.Kind[c])) continue;
            var at = Land.Middle(c); bool near = false; foreach (var s in Places) if (s.Living && Map.Distance(s.Centre, at) < s.Streets.Reach + 80) { near = true; break; } if (!near) return at;
        }
        return null;
    }

    void Lives(Pack p)
    {
        double wants = p.Wolves.Count * WolfEats, hunger = 1 - p.Fed, got = 0; p.Raids = false;
        // They go where there is game, and not twice running where they have just been. Woods near people they leave alone until they are hungry.
        // A beast that size lasts them for days, and as long as there is some of it left they lie up and hunt nothing.
        if (p.Carcass > 0) { double eats = Math.Min(p.Carcass, wants * 1.15); p.Carcass -= eats; got = eats; p.Raids = p.Carcass > 0; }
        int best = -1; double most = 0; if (got < wants)
        foreach (int k in Around(WildStock.Of(p.Den), (int)(Ranges / (WildStock.Cells * 20.0))))
        {
            if (WildStock.Left(Wild.Game, k) < 8) continue; double worth = WildStock.Finds(Wild.Game, k) * (0.7 + 0.6 * Own(p.Id * 1600 + k, Day / 2, 204));
            foreach (var s in Places) if (s.Living && Map.Distance(s.Centre, StretchAt(k)) < 700) worth *= 0.3 + 0.7 * hunger; if (worth > most) { most = worth; best = k; }
        }
        if (best >= 0) { got += WildStock.Take(Wild.Game, best, wants * Math.Min(1.3, 1.4 * WildStock.Finds(Wild.Game, best) * (Season == 3 ? WinterHunt : 1))); p.At = Thicket(best, Day / 2) ?? p.Den; }
        if (p.Carcass <= 0 && (got < wants * 0.95 || hunger > 0.3 || Own(p.Id, Day, 219) < InPassing) && Raid(p, hunger) is > 0 and var beast) { got += Math.Min(beast, wants * 1.15); p.Carcass = Math.Max(0, beast - wants * 1.15); }
        p.Fed = Math.Clamp(p.Fed + 0.09 * (Math.Min(1.15, got / wants) - p.Fed), 0, 1);
        if (p.Fed < 0.45 && (p.MigratedOn < 0 || Day - p.MigratedOn >= 15)) MigratePack(p);

        // Age, hunger, and the young of the year.
        foreach (var w in p.Wolves.ToArray())
        {
            double dies = (Day - w.Born < World.DaysPerYear ? 0.35 : Day - w.Born > 7 * World.DaysPerYear ? 0.6 : 0.12) / World.DaysPerYear + (p.Fed < 0.35 ? 0.05 * (0.35 - p.Fed) / 0.35 : 0);
            if (Own(w.Id, Day, 205) < dies) { p.Wolves.Remove(w); if (p.Fed < 0.35) WolvesStarved++; }
        }
        if (DayOfYear == 12 && p.Fed > 0.6 && p.Wolves.Count(w => Day - w.Born > World.DaysPerYear) >= 2) { int young = (int)Math.Round(5 * (p.Fed - 0.4) * (0.6 + 0.8 * Own(p.Id, Year, 206))); for (int i = 0; i < young; i++) p.Wolves.Add(new Wolf { Id = WolfIds + _nextWolf++, Born = Day }); }
        // When there are too many for one den some go to look for woods of their own. Most who go alone are not heard of again.
        if (DayOfYear == 95 && p.Wolves.Count > (p.Fed > 0.7 ? PackMost : 5))
        {
            int go = Math.Max(2, p.Wolves.Count / 3); var gone = p.Wolves.OrderBy(w => w.Born).Skip(1).Take(go).ToList(); p.Wolves.RemoveAll(gone.Contains);
            if (Dens().FirstOrDefault(d => Map.Distance(d.At, p.Den) < 7000) is { Room: > PackNeeds } den) { var q = Den(den.At, 0); q.Wolves.AddRange(gone); q.Fed = p.Fed; }
        }
    }
    static Point StretchAt(int k) => Land.Middle((k / WildStock.Side * WildStock.Cells + WildStock.Cells / 2) * Land.Side + k % WildStock.Side * WildStock.Cells + WildStock.Cells / 2);

    void MigratePack(Pack p)
    {
        int here = WildStock.Of(p.Den); double local = 0; if (here >= 0) foreach (int k in Around(here, 2)) local += WildStock.Left(Wild.Game, k);
        if (local >= PackNeeds * 0.5 && Season != 3) return;
        Point? to = null; double best = local * 1.3 + 80;
        if (here >= 0)
            foreach (int k in Around(here, 9))
            {
                Point spot = Thicket(k, Day + p.Id * 17) ?? StretchAt(k);
                double d = Map.Distance(p.Den, spot); if (d is < 1200 or > 3500 || Land.Wet(spot) || _packs.Exists(o => o != p && Map.Distance(o.Den, spot) < 1800)) continue;
                double room = 0; foreach (int s in Around(k, 1)) room += WildStock.Left(Wild.Game, s);
                if (room > best) { best = room; to = spot; }
            }
        Settlement? target = null;
        if (to == null)
        {
            double nearScore = 0;
            foreach (var s in Places)
            {
                if (!s.Living) continue;
                double herds = s.Out.Sum(x => x.Head) + s.Families.Sum(i => Families[i].Herd);
                if (herds < 1) continue;
                Point graze = s.Out.Count > 0 ? s.Out[0].At : s.Centre;
                double dist = Map.Distance(p.Den, graze); if (dist < 400) continue;
                double score = (2 + herds) / (1 + dist / 2500);
                if (score <= nearScore) continue;
                double a = Math.Atan2(graze.Y - p.Den.Y, graze.X - p.Den.X);
                for (int t = 0; t < 16; t++)
                {
                    double step = dist > 1600 ? Math.Clamp(dist - 700, 1200, 3500) : 1200 + 1800 * Own(p.Id, Day + t, 220);
                    double ang = a + (t == 0 ? 0 : (Own(p.Id, Day + t, 221) - 0.5) * 1.8);
                    Point cand = new(p.Den.X + step * Math.Cos(ang), p.Den.Y + step * Math.Sin(ang));
                    int c = Land.At(cand);
                    if (c < 0 || Land.Wet(cand) || Math.Abs(cand.X) > 7700 || Math.Abs(cand.Y) > 7700) continue;
                    if (Map.Distance(p.Den, cand) is < 1200 or > 3500) continue;
                    if (Places.Exists(x => x.Living && Map.Distance(x.Centre, cand) < x.Streets.Reach + 120)) continue;
                    if (Map.Distance(s.Centre, cand) >= Ranges * 2 + s.Streets.Reach) continue;
                    to = cand; target = s; nearScore = score; break;
                }
            }
        }
        if (to is not { } next) return;
        p.Den = next; p.At = next; p.MigratedOn = Day;
        var close = target ?? Places.Where(s => s.Living && Map.Distance(s.Centre, next) < 2600).OrderBy(s => Map.Distance(s.Centre, next)).FirstOrDefault();
        if (close != null) Tell("wolves", $"Hungry wolves have come down into the country near {close.Name}, looking for meat.");
    }

    /// <summary>Hungry wolves among the beasts at grass. What nobody minds is easily had. With a herder by it takes a worse hunger.</summary>
    double Raid(Pack p, double hunger)
    {
        foreach (var s in Places) if (s.Living && Map.Distance(s.Centre, p.Den) < Ranges * 2 + s.Streets.Reach) foreach (var (herder, head, at) in s.Out)
        {
            if (head < 1 || Map.Distance(at, p.Den) > Ranges * 2 || Own(p.Id * 97 + s.Id, Day, 207) > (herder < 0 ? 0.15 + 0.6 * hunger : hunger > 0.45 ? 0.35 * hunger : 0)) continue;
            double takes = Math.Min(head, p.Wolves.Count > 6 ? 2 : 1), loose = s.Families.Sum(i => Math.Max(0, Families[i].Herd - Yard(Families[i]))); if (loose < takes) continue;
            foreach (int i in s.Families) { var f = Families[i]; double out_ = Math.Max(0, f.Herd - Yard(f)); f.Herd = Math.Max(0, f.Herd - takes * out_ / loose); }
            s.Wolfed += takes; WolfKills += (int)takes; p.Robbed = s.Id; p.Raids = true; p.Kill = at;
            if (Day - s.WolfTold > 25) { s.WolfTold = Day; Tell("wolves", $"Wolves have had {(takes > 1 ? "two" : "one")} of the beasts at {s.Name}{(herder < 0 ? ", with nobody by them" : ", from under the herder's nose")}.", 5); }
            return takes * BeastFeeds;
        }
        return 0;
    }

    /// <summary>Where a place has lost beasts its hunters go after the pack, for what the place will give for a wolf.</summary>
    void HuntsWolves(Settlement s)
    {
        int hunters = s.Families.Sum(i => Families[i].Members.Count(m => Souls[m].Alive && !Souls[m].Sick && Souls[m].Calling is Job.Hunter)); if (hunters == 0) return;
        if (_packs.Where(p => p.Robbed == s.Id && p.Wolves.Count > 0).OrderBy(p => Map.Distance(p.At, s.Centre)).FirstOrDefault() is not { } pack || Map.Distance(pack.At, s.Centre) > 2500 || Own(s.Id, Day, 208) > Math.Min(0.12, 0.012 * hunters * Math.Min(4, s.Wolfed))) return;
        var who = s.Families.Select(i => Families[i]).Where(f => f.Members.Exists(m => Souls[m].Calling == Job.Hunter)).OrderBy(f => Own(f.Id, Day, 209)).First(); long pay = WolfPay(s); s.Treasury -= pay; who.Coins += pay; who.Stock[(int)Ware.Hide] += 1;
        pack.Wolves.RemoveAt((int)(Own(pack.Id, Day, 210) * pack.Wolves.Count)); WolvesHunted++; s.Wolfed = Math.Max(0, s.Wolfed - 1);
        if (Day - s.WolfPaid > 40) { s.WolfPaid = Day; Tell("wolves", $"The {NameOf(who)} hunters bring a wolf's skin to {s.Name}."); }
    }
    /// <summary>What a place gives for one wolf of a pack that has been at its beasts: a share of what it stands to lose, and no more than it can spare.</summary>
    long WolfPay(Settlement s) => (long)Math.Max(0, Math.Min(s.Treasury * 0.15, s.Market.Price[(int)Ware.Beast] * 0.35 * Math.Min(3, s.Wolfed)));

    // ---- one person on foot among them ----

    /// <summary>
    /// Everything wild within so many metres of a point, at an hour. By day a pack lies up under the trees. By night it is about, and where it has killed
    /// a beast it is by that until the morning.
    /// </summary>
    public List<Creature> Creatures(Point at, double within, int hour)
    {
        var all = new List<Creature>(); if (!Options.Wolves) return all;
        foreach (var p in _packs)
        {
            var where = PackAt(p, hour); if (Map.Distance(where, at) > within) continue; int k = 0;
            foreach (var w in p.Wolves) { double a = 2.4 * k + Own(w.Id, Day, 211) * 1.5, r = k == 0 ? 0 : 2.5 + 1.8 * Math.Sqrt(k) + 2 * Own(w.Id, Day * 24 + hour, 212); k++; all.Add(new(w.Id, p.Id, new Point(where.X + r * Math.Cos(a), where.Y + r * Math.Sin(a)), Day - w.Born < 60 ? 0.6 : Day - w.Born < 120 ? 0.85 : 1)); }
        }
        int root = Day / 2; if (_boarOf != root) { _boarOf = root; _boarDown.Clear(); } int mid = WildStock.Of(at); if (mid < 0) return all;
        foreach (int s in Around(mid, Math.Max(1, (int)Math.Ceiling(within / 400))))
        {
            int n = (int)Math.Min(4, WildStock.Left(Wild.Game, s) / 30); if (n == 0 || Own(s, root, 213) > 0.75 || Thicket(s, 5000 + root) is not { } den || Map.Distance(den, at) > within) continue;
            for (int i = 0; i < n; i++) { int id = BoarIds + s * 8 + i; if (_boarDown.Contains(id)) continue; double a = 2 * Math.PI * Own(id, root, 214), r = i == 0 ? 0 : 3 + 7 * Own(id, root, 215); all.Add(new(id, s, new Point(den.X + r * Math.Cos(a), den.Y + r * Math.Sin(a)), i == 0 ? 1.05 : 0.8 + 0.2 * Own(id, root, 216))); }
        }
        return all;
    }
    static Point PackAt(Pack p, int hour) => hour is >= 8 and < 17 ? p.Den : p.Raids && hour is < 6 or >= 22 && p.Raids ? p.Kill : p.At;
    Pack? PackOf(int wolf) => _packs.Find(p => p.Wolves.Exists(w => w.Id == wolf));

    /// <summary>
    /// How ready a wolf is to go for somebody, from about 0 to 1. Fed wolves keep away from people. Hunger, the dark, blood, and young in the den
    /// bring them on, and each one down makes the rest think again.
    /// </summary>
    /// <param name="whole">How sound it is, and <paramref name="mates"/> how many others of its pack are about it.</param>
    public double WolfNerve(int wolf, double whole, int mates, Settler who, Arm arm, int folk, Point at, int hour)
    {
        if (PackOf(wolf) is not { } p) return 0; double ours = 0.4 * (1 + mates) * (0.3 + 0.7 * whole), theirs = (arm == Arm.None ? 0.4 : 1) * (0.3 + 0.7 * who.Health / 100.0) + folk * 0.8, odds = ours * ours / (ours * ours + theirs * theirs);
        bool night = hour is < 6 or >= 20, young = p.Wolves.Exists(w => Day - w.Born < 60);
        if (_fires.Exists(f => Burns(f, hour) && Map.Distance(f.At, at) < FireFrightens)) odds *= 0.35;        // they mind a fire
        return odds * (0.05 + 0.8 * (1 - p.Fed) + (night ? 0.2 : 0) + (who.Health < 50 ? 0.15 : 0) + 0.15 * Own(wolf, 0, 217)) + (young && Map.Distance(at, p.Den) < 70 ? 0.3 : 0);
    }
    public bool WolfComes(int wolf, double whole, int mates, Settler who, Arm arm, int folk, Point at, int hour) => WolfNerve(wolf, whole, mates, who, arm, folk, at, hour) > 0.35;
    public bool WolfGoes(int wolf, double whole, int mates, Settler who, Arm arm, int folk, Point at, int hour) => WolfNerve(wolf, whole, mates, who, arm, folk, at, hour) < 0.16;
    /// <summary>Whether a boar stands its ground when somebody comes near: most do. One that is hurt always turns.</summary>
    public bool BoarStands(int boar) => Own(boar, Day / 2, 218) < 0.7;

    /// <summary>What somebody has off a wolf or a boar they have killed.</summary>
    public readonly record struct Spoils(int Meat, int Hide, int Place, int Level);
    /// <summary>A settler has killed one. A boar is so much game out of these woods. A wolf leaves its pack one fewer, and a place that has lost beasts to them will want to hear of it.</summary>
    /// <returns>What they have of it, or null if there was no such creature.</returns>
    public Spoils? Kill(Settler who, int id)
    {
        if (!_settlers.Contains(who)) return null;
        if (IsBoar(id))
        {
            int s = (id - BoarIds) / 8; if (s >= WildStock.Side * WildStock.Side || !_boarDown.Add(id)) return null; int meat = (int)Math.Round(WildStock.Take(Wild.Game, s, BoarMeat)); who.BoarKilled++;
            return new(Give(who, Ware.Meat, meat), Give(who, Ware.Hide, BoarHide), -1, who.Practise(Job.Hunter, Mastery.PerFind * 3));
        }
        if (PackOf(id) is not { } p) return null; p.Wolves.RemoveAll(w => w.Id == id); who.WolvesKilled++; int place = p.Robbed >= 0 && Places[p.Robbed] is { Living: true, Wolfed: > 0.3 } ? p.Robbed : -1; if (place >= 0) who.WolvesFor[place] = who.WolvesFor.GetValueOrDefault(place) + 1;
        return new(0, Give(who, Ware.Hide, 1), place, who.Practise(Job.Hunter, Mastery.PerFind * 2));
    }
    /// <summary>Somebody who came to stand by the player has killed one: the skin is theirs.</summary>
    public void KilledBy(int person, int id)
    {
        if (person < 0 || person >= Souls.Count) return; var f = Families[Souls[person].Family]; if (IsBoar(id)) { int s = (id - BoarIds) / 8; if (s < WildStock.Side * WildStock.Side && _boarDown.Add(id)) f.Stock[(int)Ware.Meat] += (float)WildStock.Take(Wild.Game, s, BoarMeat); return; }
        if (PackOf(id) is not { } p) return; p.Wolves.RemoveAll(w => w.Id == id); f.Stock[(int)Ware.Hide] += 1;
    }
    /// <summary>How far off the nearest pack is at an hour, in metres: near enough, and people hear them at night.</summary>
    public double NearestPack(Point at, int hour) { double d = double.MaxValue; if (Options.Wolves) foreach (var p in _packs) d = Math.Min(d, Map.Distance(PackAt(p, hour), at)); return d; }
    public long WolfReward(Settler who, int place) => who.WolvesFor.GetValueOrDefault(place) is > 0 and var n ? Math.Min(Places[place].Treasury / 2, n * WolfPay(Places[place])) : 0;
    public long ClaimWolves(Settler who, int place)
    {
        long pay = WolfReward(who, place); if (pay <= 0 || !_settlers.Contains(who)) return 0; var s = Places[place]; int n = who.WolvesFor[place]; who.WolvesFor.Remove(place); s.Treasury -= pay; who.Pay(pay); s.Wolfed = Math.Max(0, s.Wolfed - n);
        Tell("wolves", $"{s.Name} pays for {n} dead {(n == 1 ? "wolf" : "wolves")}."); return pay;
    }
    /// <summary>Pulled down by a beast. Wolves have the meat they were carrying, and nothing else that they own is any use to one.</summary>
    public (Settlement Where, int Meat) Mauled(Settler who, int by, Point at)
    {
        int meat = 0; if (IsWolf(by)) foreach (var w in new[] { Ware.Meat, Ware.Fish }) if (who.Has(w) is > 0 and var n && who.Spend(w, n)) meat += n; if (meat > 0 && PackOf(by) is { } p) p.Fed = Math.Min(1, p.Fed + 0.02 * meat);
        who.ComeRound(); return (Nearest(at), meat);
    }
    /// <summary>What a hunter reads off the ground: the nearest boar that is worth following up, or null where there is no sign of any.</summary>
    public Creature? Tracks(Point at, int hour, double within = 700) { Creature? got = null; foreach (var c in Creatures(at, within, hour)) if (IsBoar(c.Id) && (got == null || Map.Distance(c.At, at) < Map.Distance(got.Value.At, at))) got = c; return got; }
}
