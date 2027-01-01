namespace LivingWorld.Sim;

public sealed class RealmOptions
{
    public int Seed = 1;
    /// <summary>How many places are settled at the start, how far apart at the least, and with how many families.</summary>
    public int Starts = 4, FewestFamilies = 5, MostFamilies = 8;
    public double Apart = 5000;
    /// <summary>Whether the land is one island. See <see cref="Land.Island"/>. Off here so that a seed means the same land it always did; a host turns it on.</summary>
    public bool Island;
    /// <summary>How many of the first families at each place have a house up already.</summary>
    public int FirstHouses = 2;
    /// <summary>Whether there are trolls, and how many come first.</summary>
    public bool Trolls = true; public int FirstTrolls = 22;
    /// <summary>Whether there are wolves and boar to be met with. See <see cref="Realm.Wolves"/>.</summary>
    public bool Wolves, Dark;
    /// <summary>Whether people travel between markets for their own reasons and may live by driving them. See <see cref="Realm.Coaches"/>.</summary>
    public bool Coaches;
}

/// <summary>
/// The wider land and everyone in it. It begins with a few families beside a few streams, most of them in tents.
/// Whatever stands beyond a well and a house or two was built by somebody who needed it, out of what they could reach and pay for. Time passes a day at a time.
/// </summary>
public sealed partial class Realm
{
    public readonly RealmOptions Options;
    public readonly Land Land; public readonly Treading Tread = new(); public readonly Overland Over;
    public readonly List<Soul> Souls = new(); public readonly List<Family> Families = new();
    public readonly List<Settlement> Places = new(); public readonly List<Market> Markets = new(); public readonly List<Structure> Works = new();
    public readonly List<Croft> Fields = new();
    /// <summary>What people would tell a stranger had happened, with the day.</summary>
    public readonly List<WorldEvent> Events = new();
    public int Day { get; private set; }
    public int Season => Day % World.DaysPerYear / 30;      // 0 spring, 1 summer, 2 autumn, 3 winter
    int DayOfYear => Day % World.DaysPerYear;
    public int Year => Day / World.DaysPerYear;
    /// <summary>How kind the weather is to crops this year.</summary>
    public double Weather => Sky.Year(Options.Seed, Year);
    public int People, Births, Deaths, Starved, Came, Left;
    /// <summary>All the coin anybody has brought in, less what was taken away again.</summary>
    public long CoinsBrought;
    Rng _rng;

    public Realm(RealmOptions options)
    {
        Options = options; _rng = new Rng((ulong)(uint)options.Seed * 2654435761 + 11);
        Land = new Land(options.Seed, options.Island, rich: options.Island); Over = new Overland(Land, Tread); WildStock = new WildStock(Land);
        foreach (var at in Beginnings())
        {
            var s = Found(at, null);
            int n = options.FewestFamilies + _rng.Next(options.MostFamilies - options.FewestFamilies + 1);
            for (int i = 0; i < n; i++) Arrive(s, food: 45, quietly: true);
            var well = Start(s, "well", -1, new Plot(s.Centre, 0, 0)); well.Days = well.NeedDays;
            int up = 0; foreach (int id in s.Families) if (up < options.FirstHouses && BeginHome(Families[id], s)) { var h = Families[id].Home!; h.Design = h.Design; h.Stage = House.Finished; up++; }
            Tell("founding", $"{n} families have stopped at {s.Name}. {(up == 0 ? "All" : "All but " + up)} of them live in tents.");
        }
        if (options.Trolls) SettleClan(null, null, options.FirstTrolls);
        CountPeople();
    }

    /// <summary>News goes round at some hour of the day, or when the thing has happened.</summary>
    void Tell(string kind, string text, int hour = -1, int day = -1) { var e = new WorldEvent(day >= 0 ? day : Day, hour >= 0 ? hour : 7 + Events.Count * 5 % 11, kind, text); Events.Add(e); NewsBreaks(e); }
    static double Own(int a, int b, int c = 0) => World.Own(a, b, c);
    public Soul? Head(Family f) => f.Members.Count == 0 ? null : f.Members.Select(i => Souls[i]).OrderBy(p => p.BornDay).First();
    public string NameOf(Family f) => Head(f)?.Name.Split(' ')[^1] ?? "nobody";
    /// <summary>A household as its neighbours would name it to a stranger: by the family, or by its eldest where two families of the village share the name.</summary>
    public string Household(Family f, bool first = false)
    {
        string name = NameOf(f); bool two = f.Place >= 0 && f.Place < Places.Count && Places[f.Place].Families.Any(i => i != f.Id && !Families[i].Gone && NameOf(Families[i]) == name);
        if (!two || Head(f) is not { } head) return $"{(first ? "The" : "the")} {name} family";
        bool sameHead = Places[f.Place].Families.Any(i => i != f.Id && !Families[i].Gone && NameOf(Families[i]) == name && Head(Families[i])?.Name == head.Name);
        return sameHead ? $"{head.Name}'s household ({f.Id + 1})" : $"{head.Name}'s household";
    }

    /// <summary>Good places to stop for people with carts: water to drink, soil to plough, wood to burn. They do not know of each other.</summary>
    List<Point> Beginnings()
    {
        var found = new List<(Point At, double Good)>();
        for (int i = 0; i < 2500; i++)
        {
            int c = _rng.Next(Land.Side * Land.Side); var at = Land.Middle(c);
            if (Math.Abs(at.X) > 6900 || Math.Abs(at.Y) > 6900 || Land.Kind[c] != Terrain.Meadow) continue;
            double water = double.MaxValue, wood = 0, soil = 0; int n = 0, wet = 0, near = 0;
            foreach (int k in Land.Round(at, 420))
            {
                n++; soil += Land.Soil[k]; double d = Map.Distance(at, Land.Middle(k)); if (d < 160) near++;
                if (Land.Kind[k] is Terrain.Brook or Terrain.River) water = Math.Min(water, d);
                if (Land.Kind[k] <= Terrain.River && d < 160) wet++;
                wood += Land.Trees[k];
            }
            if (water > 300 || water < 45 || wet > near * 0.12) continue;
            wood /= n * 255.0; soil /= n * 255.0;
            double stone = Land.Seams.Where(s => !s.Ore).Min(s => Map.Distance(s.At, at));
            found.Add((at, soil * 2 + Math.Min(wood, 0.35) * 1.5 - water / 900 - stone / 6000 + 0.35 * _rng.Unit()));
        }
        var chosen = new List<Point>();
        for (double apart = Options.Apart; chosen.Count < Options.Starts && apart > 1500; apart *= 0.85)
            foreach (var (at, _) in found.OrderByDescending(f => f.Good))
            {
                if (chosen.Count >= Options.Starts) break;
                if (chosen.Any(o => Map.Distance(o, at) < apart)) continue;
                if (chosen.Count > 0 && Over.Way(chosen[0], at).Path == null) continue;
                chosen.Add(at);
            }
        return chosen;
    }

    static readonly string[] NameA = { "Ash", "Bram", "Cold", "Dun", "Elm", "Fern", "Gar", "Hazel", "Holm", "Kirk", "Lang", "Mar", "Nether", "Oak", "Pen", "Raven", "Sal", "Stan", "Thorn", "Under", "Wether", "Whit", "Wil", "Yar", "Birch", "Crow", "Dray", "Hare", "Mickle", "Old" };
    string NamePlace(Point at)
    {
        int c = Land.At(at); bool water = Land.Round(at, 200).Any(k => Land.Kind[k] is Terrain.Brook or Terrain.River), wood = Land.Round(at, 300).Average(k => Land.Trees[k]) > 70;
        string[] ends = Land.Rock[c] > 60 || Land.Height[c] > 80 ? new[] { "fell", "crag", "law", "moor" } : water && _rng.Chance(0.6) ? new[] { "ford", "brook", "beck", "mere" } : wood && _rng.Chance(0.6) ? new[] { "wood", "ley", "hurst", "shaw" } : new[] { "ton", "ham", "field", "wick", "by", "stead" };
        for (int i = 0; ; i++)
        {
            string name = NameA[_rng.Next(NameA.Length)] + ends[_rng.Next(ends.Length)];
            if (Places.All(p => p.Name != name)) return name; if (i > 200) return "New " + name;
        }
    }

    Settlement Found(Point at, Settlement? parent)
    {
        var s = new Settlement { Id = Places.Count, FoundedDay = Day, Parent = parent?.Id ?? -1, Name = NamePlace(at), Streets = new Streets(Land, Tread, at, (int)(_rng.NextU64() >> 34)) };
        if (parent != null) s.Market = parent.Market; else { s.Market = new Market { Id = Markets.Count, Seat = s.Id }; Markets.Add(s.Market); }
        Places.Add(s); Survey(s);
        return s;
    }

    // ---- people ----

    Soul Born(string family, int age, Family f, bool woman)
    {
        var p = new Soul { Id = Souls.Count, Seed = (int)(_rng.NextU64() >> 33), Woman = woman, BornDay = Day - age * World.DaysPerYear - _rng.Next(World.DaysPerYear), Family = f.Id };
        p.Name = World.First[_rng.Next(World.First.Length)] + " " + family; p.Nature = Nature.Of(p.Seed); p.ThinkDay = Day + _rng.Next(4);
        Souls.Add(p); f.Members.Add(p.Id); return p;
    }

    /// <summary>A family comes from beyond the hills with what is on its cart.</summary>
    Family Arrive(Settlement s, double food, bool quietly = false)
    {
        var f = new Family { Id = Families.Count, Place = s.Id, MovedDay = Day }; Families.Add(f); s.Families.Add(f.Id);
        string name = World.Last[_rng.Next(World.Last.Length)];
        int age = 19 + _rng.Next(16);
        var a = Born(name, age, f, false); var b = Born(name, Math.Max(World.OfAge, age - 3 + _rng.Next(6)), f, true); a.Spouse = b.Id; b.Spouse = a.Id;
        int children = Math.Min(_rng.Next(5), Math.Max(0, age - 18));
        for (int i = 0; i < children; i++) { var c = Born(name, _rng.Next(Math.Max(1, Math.Min(13, age - 18))), f, _rng.Chance(0.5)); c.Father = a.Id; c.Mother = b.Id; }
        // Most have worked the land. Some learned a trade where they come from, and hope to live by it.
        foreach (var p in new[] { a, b })
        {
            p.Skills[Job.Farmer] = 0.8f + 0.3f * (float)_rng.Unit(); p.Skills[Job.Woodcutter] = 0.7f;
            if (_rng.Chance(0.55)) p.Skills[Callings.Learned[_rng.Next(Callings.Learned.Length)].Job] = 0.9f + 0.4f * (float)_rng.Unit();
        }
        f.Coins = 2500 + (long)(9000 * Math.Pow(_rng.Unit(), 1.6)); BringsTools(f, s); CoinsBrought += f.Coins;
        double eats = Eats(f);
        f.Stock[(int)Ware.Grain] = (float)(eats * food * 1.15); f.Stock[(int)Ware.Cheese] = (float)(eats * 4); f.Stock[(int)Ware.Log] = 3;
        if (quietly) { StartingTools(f); f.Stock[(int)Ware.Pot] = 1; }
        f.Herd = (quietly ? 8 : 2) + (quietly ? 12 : 9) * Own(f.Id, 0, 94); f.HasCart = true; f.Oxen = quietly ? 2 : 1; ComesOnHorse(f); PitchTent(f, s);
        if (!quietly) { Came += f.Members.Count; Tell("arrival", $"The {name} family, {f.Members.Count} of them, come to {s.Name}."); }
        return f;
    }

    void PitchTent(Family f, Settlement s)
    {
        for (int i = 0; i < 60; i++)
        {
            double a = 2 * Math.PI * _rng.Unit(), r = s.Streets.SquareAt(a) + 3 + (18 + i * 2) * _rng.Unit();
            Point at = new(s.Centre.X + r * Math.Cos(a), s.Centre.Y + r * Math.Sin(a));
            f.Tent = new Plot(at, a + Math.PI + (_rng.Unit() - 0.5) * 1.5, r);
            if (s.Streets.Open(at) && !Land.Wet(at) && !s.Streets.OnPlot(at, 2) && s.Families.All(o => o == f.Id || Families[o].Tent.At is var q && Map.Distance(q, at) > 6)) return;
        }
    }

    /// <summary>Where a family sleeps: its own house, the house it lodges in, or its tent.</summary>
    public Point HomeOf(Family f)
    {
        for (int i = 0; i < 6; i++)
        {
            if (Roofed(f)) return f.Home!.Pitch.Place.At;
            if (f.LodgesWith < 0 || Families[f.LodgesWith].Gone) break;
            f = Families[f.LodgesWith];
        }
        return f.Tent.At;
    }
    public static bool Roofed(Family f) => f.Home is { Stage: House.Finished };
    public bool InATent(Family f) => !Roofed(f) && (f.LodgesWith < 0 || Families[f.LodgesWith].Gone || !Roofed(Families[f.LodgesWith]));

    double Eats(Family f) { double sum = 0; foreach (int i in f.Members) { if (Away(Souls[i])) continue; int y = Souls[i].Years(Day); sum += y < 3 ? 0.3 : y < 14 ? 0.65 : 1; } return Math.Max(0.3, sum); }
    static double Larder(Family f) { double sum = 0; for (int w = 0; w <= (int)Ware.Cheese; w++) sum += f.Stock[w] * Callings.Feeds[w]; return sum; }
    int Adults(Family f) => f.Members.Count(i => Souls[i].Grown(Day) && !Away(Souls[i]));

    void CountPeople()
    {
        People = 0; foreach (var s in Places) s.People = 0;
        foreach (var f in Families) { People += f.Members.Count; Places[f.Place].People += f.Members.Count; }
    }

    public long CountCoins() => Families.Sum(f => f.Coins) + Places.Sum(s => s.Treasury) + Clans.Sum(c => c.Coins + c.Shares.Values.Sum()) + PlayersCoins + CoachCoins + _guilds.Sum(g => g.Chest);

    // ---- a day ----

    /// <summary>One day, from before dawn to midnight.</summary>
    public void StepDay()
    {
        _calls.Clear(); EndStrikes();
        if (DayOfYear == 40) Neglect();
        if (DayOfYear == 0) { TiesYear(); foreach (var x in Fields) { if (Day > 0) Spend(x); x.Sown = x.Tended = x.Reaped = x.Dunged = 0; } }
        foreach (var m in Markets) Array.Clear(m.Hands);
        // Whoever stands an unpaid turn at the watch is counted at their own trade, which they still follow: the market reckons guards as those it pays.
        foreach (var f in Families) if (!f.Gone) foreach (int i in f.Members) { var p = Souls[i]; if (Away(p)) continue; Places[f.Place].Market.Hands[(int)(p.Calling == Job.Guard && p.Pay == 0 ? p.Before : p.Calling)]++; }
        Outspan();
        WaterDay();
        foreach (var s in Places) if (s.Living) Drive(s);
        GangsRise(); KnowsKin(); RoadsDay();
        HireOut(); Barters();
        foreach (var f in Families) if (!f.Gone) Work(f);
        foreach (var f in Families) if (f.Trip != null) Travel(f);
        foreach (var s in Places) if (s.Living) Beasts(s);
        HorsesDay(); CoachHorsesEat();
        WildStock.Grow(Season); GardensGrow(); WolvesDay(); DarkDay();
        PlayersDay();
        foreach (var m in Markets) { Trade(m); HorseFair(m); }
        CoinageDay();
        Trolls(); if (Options.Trolls) MustersDay();
        GuildsDay(); FaithsDay(); ByresDay(); GrudgesDay(); Clues();
        if (DayOfYear == 90) foreach (var f in Families) if (!f.Gone) LookBack(f);
        Thieves();
        foreach (var f in Families) if (!f.Gone) { Pilfer(f); Evening(f); }
        Drinking();
        foreach (var s in Places) if (s.Living) Affairs(s);
        Lives();
        Weathers(); SkyDay();
        Wear();
        BeastsTally();
        CountPeople();
        Day++;
    }
    public void RunDays(int days) { for (int i = 0; i < days; i++) StepDay(); }
}
