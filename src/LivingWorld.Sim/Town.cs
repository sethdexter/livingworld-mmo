namespace LivingWorld.Sim;

public sealed partial class World
{
    static readonly string[] First = { "Ada","Alric","Bess","Bran","Cate","Col","Dunstan","Edda","Edric","Elspeth","Garrick","Gwen","Hal","Hild","Ivo","Joan","Kit","Leof","Mabel","Maud","Ned","Nell","Osric","Perrin","Quill","Rafe","Rowan","Sib","Tam","Thea","Ulf","Wat","Wynn","Ysolt" };
    static readonly string[] Last = { "Ashdown","Barrow","Blackmere","Brook","Carter","Coldwell","Crane","Dyer","Fenn","Fletcher","Garrow","Hale","Harrow","Holt","Kettle","Marsh","Miller","Mossley","Pike","Reed","Rook","Sedge","Slate","Stone","Tarn","Thatcher","Thorn","Underhill","Vane","Wick","Withy","Yarrow" };
    static readonly string[] TrollFirst = { "Grub","Hod","Murg","Olla","Brakka","Thud","Skarn","Ugga","Morr","Dreg","Holm","Krag","Yurt","Bogg","Marl","Grit" };

    int _startPeople;
    readonly List<House> _sites = new();        // houses still being built or repaired
    readonly List<int> _freeHouses = new();     // finished and empty
    public int WallTier = 1;
    double _wallWork;

    Person NewPerson(Side side, int age)
    {
        var p = new Person
        {
            Id = People.Count, Side = side, Seed = (int)(_rng.NextU64() >> 33), BornDay = Day - age * DaysPerYear - _rng.Next(DaysPerYear),
            Name = side == Side.Town ? $"{First[_rng.Next(First.Length)]} {Last[_rng.Next(Last.Length)]}" : TrollFirst[_rng.Next(TrollFirst.Length)],
            Skill = 0.85 + 0.35 * _rng.Unit(), ToolDays = _rng.Next(Upkeep.ToolLasts), Clothes = 30 + 70 * (float)_rng.Unit(),
        };
        p.Nature = Nature.Of(p.Seed);
        People.Add(p);
        return p;
    }

    Household NewHousehold(long coins)
    {
        var h = new Household { Id = Households.Count, Coins = coins };
        Households.Add(h);
        return h;
    }

    void Join(Person p, Household h)
    {
        if (p.Household >= 0) Households[p.Household].Members.Remove(p.Id);
        p.Household = h.Id;
        h.Members.Add(p.Id);
    }

    void SettleTown(int people)
    {
        _startPeople = people;
        // Rough shares of the working town; people drift to where the money is from here on.
        (Job job, int share)[] shares = { (Job.Farmer, 460), (Job.Baker, 60), (Job.Woodcutter, 85), (Job.Miner, 16), (Job.Smith, 18), (Job.Carter, 25), (Job.Builder, 50), (Job.Guard, 35), (Job.Healer, 15), (Job.Innkeeper, 25) };
        int total = shares.Sum(s => s.share), settled = 0;
        while (settled < people)
        {
            var h = NewHousehold(2000 + _rng.Next(8000));
            h.Bread = 15 + _rng.Next(15); h.Wood = 5 + _rng.Next(8);
            int age = 18 + _rng.Next(42);
            var a = NewPerson(Side.Town, age); Join(a, h); settled++;
            if (settled < people && _rng.Chance(0.8))
            {
                var b = NewPerson(Side.Town, Math.Max(16, age - 4 + _rng.Next(8))); Join(b, h); settled++;
                a.Spouse = b.Id; b.Spouse = a.Id;
                for (int k = _rng.Next(4); k > 0 && settled < people; k--) { Join(NewPerson(Side.Town, _rng.Next(Math.Min(14, Math.Max(1, age - 16)))), h); settled++; }
            }
            var house = new House { Id = Houses.Count, Stage = House.Finished };
            Houses.Add(house);
            MoveIn(h, house);
            foreach (int id in h.Members)
            {
                var p = People[id];
                if (!p.IsAdult(Day)) continue;
                int r = _rng.Next(total), i = 0;
                while (r >= shares[i].share) r -= shares[i++].share;
                p.Job = shares[i].job;
                if (Makes.TryGetValue(p.Job, out var g))
                {
                    p.Sells = g; p.Price = (int)(BasePrice[(int)g] * (0.9 + 0.2 * _rng.Unit()));
                    p.Stock = _rng.Next(StockLimit(p.Job) + (p.Job == Job.Carter ? 10 : 1) + 1) / 2;
                }
                p.Income = 400;
            }
        }
        // The town is still going up. Some households camp in the tent field while builders work on their houses,
        // and there are no empty houses to spare, so newcomers and newlyweds have to build too.
        for (int i = 0; i < Households.Count / HomesUnderWay; i++)
        {
            var h = Households[_rng.Next(Households.Count)];
            if (h.House < 0) continue;
            var site = Houses[h.House];
            site.Stage = _rng.Next(House.Finished); site.Work = _rng.Unit() * House.StageWork * 0.9;
            h.House = -1;
            _sites.Add(site);
        }
    }

    void MoveIn(Household h, House house)
    {
        if (h.House >= 0) { var old = Houses[h.House]; old.Household = -1; if (old.Stage == House.Finished) _freeHouses.Add(old.Id); }
        h.House = house.Id; house.Household = h.Id;
        _freeHouses.Remove(house.Id);
    }

    // ---- daily needs ----

    int BreadPerDay(Household h) { int n = 0; foreach (int id in h.Members) n += People[id].IsAdult(Day) ? 2 : 1; return n; }

    void Shop(Person p)
    {
        var h = Households[p.Household];
        int daily = BreadPerDay(h);
        // Some keep a full larder and some live from day to day.
        int days = (h.Coins > 15000 ? 6 : 3) + (p.Nature.Careful > 0.6f ? 1 : p.Nature.Careful < 0.4f ? -1 : 0);
        if (h.Bread < daily * days) { int n = Buy(p, h, Good.Bread, daily * days - h.Bread); h.Bread += n; if (n > 0) Note(p, $"buys {n} bread"); }
        int wood = Season == 3 ? 8 : 4;
        if (h.Wood < wood) { int n = Buy(p, h, Good.Wood, wood - h.Wood, h.Coins > 5000 ? int.MaxValue : BasePrice[(int)Good.Wood] * 3); h.Wood += n; if (n > 0) Note(p, $"buys {n} wood"); }
        if (h.Coins > 7000 && h.Cloth < h.Members.Count * (2 + h.Coins / 8000) && _rng.Chance(Math.Min(0.6, h.Coins / 60000.0))) { int n = Buy(p, h, Good.Cloth, 1); h.Cloth += n; if (n > 0) Note(p, "treats the family to new cloth"); }
        else if (h.Coins > 2 * AveragePrice[(int)Good.Cloth] && NeedsCloth(h)) { int n = Buy(p, h, Good.Cloth, 1); h.Cloth += n; if (n > 0) Note(p, "buys cloth, for someone at home is in rags"); }
        if (h.Bread < daily)
        {
            // No bread to be had: a farmer's own grain, or any grain for sale, makes pottage.
            foreach (int id in h.Members)
            {
                var m = People[id];
                if (m.Job != Job.Farmer) continue;
                int own = Math.Min(m.Stock, daily - h.Bread); m.Stock -= own; h.Bread += own;
            }
            if (h.Bread < daily) { int n = Buy(p, h, Good.Grain, daily - h.Bread); h.Bread += n; if (n > 0) Note(p, $"finds no bread and buys {n} grain for pottage"); }
        }
        if (h.Bread < daily) SeekHelp(p, h, daily);
    }

    /// <summary>A family with no bread asks the town for alms, then a friend, and as a last resort steals.</summary>
    void SeekHelp(Person p, Household h, int daily)
    {
        int lack = daily - h.Bread;
        long need = (long)Math.Ceiling(lack * AveragePrice[(int)Good.Bread] * 1.3);
        if (Treasury > need * 20 && h.Coins < need)
        {
            Treasury -= need; h.Coins += need;
            Note(p, $"takes {need} coins of alms from the town");
            h.Bread += Buy(p, h, Good.Bread, lack);
            if (h.Bread >= daily) return;
        }
        foreach (var m in p.Memories)
        {
            if (m.Kind != MemoryKind.Friend || m.Feeling < 20 || !People[m.Who].Alive || People[m.Who].Household < 0) continue;
            var other = Households[People[m.Who].Household];
            if (other.Id == h.Id || other.Bread < BreadPerDay(other) * 3) continue;
            int given = Math.Min(lack, other.Bread / 2);
            other.Bread -= given; h.Bread += given;
            Remember(p, m.Who, 20, MemoryKind.Friend);
            Note(p, $"is given bread by {People[m.Who].Name}");
            return;
        }
        if (p.HungryDays >= 2 && _stalls[(int)Good.Bread].Count > 0)
        {
            var victim = _stalls[(int)Good.Bread][_rng.Next(_stalls[(int)Good.Bread].Count)];
            int n = Math.Min(lack, victim.Stock);
            if (n == 0) return;
            victim.Stock -= n; h.Bread += n; Today.Thefts++;
            Note(p, $"steals {n} bread from {victim.Name}");
            if (_rng.Chance(ThiefCaught()))
            {
                p.JailDays = 4;
                Remember(victim, p.Id, -60, MemoryKind.Robbed);
                Note(p, "is caught and jailed for four days");
            }
        }
    }

    void Eat(Household h, Person cook)
    {
        int need = BreadPerDay(h);
        bool fed = h.Bread >= need;
        h.Bread -= Math.Min(h.Bread, need);
        foreach (int id in h.Members)
        {
            var p = People[id];
            if (p.TripDays > 0) continue;       // carters eat on the road
            p.HungryDays = fed ? 0 : p.HungryDays + 1;
        }
        Note(cook, fed ? $"serves supper for {h.Members.Count}" : "has too little to put on the table");
    }

    void Meet(Person p, int otherId)
    {
        var o = People[otherId];
        if (!o.Alive || o.Side != p.Side || o.Household == p.Household || !o.IsAdult(Day)) return;
        Remember(p, o.Id, 10, MemoryKind.Friend);
        Remember(o, p.Id, 10, MemoryKind.Friend);
        if (p.Spouse < 0 && o.Spouse < 0 && Math.Abs(p.BornDay - o.BornDay) < 8 * DaysPerYear && _rng.Chance(0.35)) Marry(p, o);
    }

    void Marry(Person a, Person b)
    {
        a.Spouse = b.Id; b.Spouse = a.Id;
        Household from = Households[a.Household], other = Households[b.Household];
        var h = NewHousehold(0);
        foreach (var (p, old) in new[] { (a, from), (b, other) })
        {
            long gift = old.Coins / Math.Max(2, old.Members.Count);
            old.Coins -= gift; h.Coins += gift;
            // A widow or widower brings any children who would be left without an adult.
            Join(p, h);
            if (!old.Members.Any(id => People[id].IsAdult(Day)))
                foreach (int id in old.Members.ToArray()) Join(People[id], h);
            if (old.Members.Count == 0) CloseHousehold(old, h);
        }
        FindHouse(h);
        Note(a, $"marries {b.Name}"); Note(b, $"marries {a.Name}");
    }

    void CloseHousehold(Household h, Household? heir)
    {
        if (heir != null) { heir.Coins += h.Coins; heir.Bread += h.Bread; heir.Wood += h.Wood; }
        else Treasury += h.Coins;
        h.Coins = 0; h.Bread = h.Wood = h.Cloth = 0;
        if (h.House < 0) return;
        var house = Houses[h.House];
        house.Household = -1; h.House = -1;
        if (house.Stage == House.Finished) _freeHouses.Add(house.Id);
    }

    void FindHouse(Household h)
    {
        if (h.House >= 0) return;
        if (_freeHouses.Count > 0) { MoveIn(h, Houses[_freeHouses[^1]]); return; }
        if (h.Coins < 3000 || _sites.Any(s => s.Household == h.Id)) return;
        var site = new House { Id = Houses.Count, Household = h.Id };
        Houses.Add(site); _sites.Add(site);
    }

    // ---- building ----

    const int BuilderFee = 550, HomesUnderWay = 60;
    /// <summary>A builder takes the next plot whose owner can pay, or works on the town wall for wages.</summary>
    void Build(Person p, double effort)
    {
        for (int tries = 0; tries < 4 && _sites.Count > 0; tries++)
        {
            var site = tries == 0 && p.BuildSite >= 0 && _sites.Contains(Houses[p.BuildSite]) ? Houses[p.BuildSite] : _sites[_rng.Next(_sites.Count)];
            if (site.Household >= 0 && Households[site.Household].Members.Count == 0) site.Household = -1;
            if (site.Household < 0) { Finish(site); continue; }         // owner gone: the plot is left as a ruin
            var owner = Households[site.Household];
            if (owner.Coins < BuilderFee + 2 * AveragePrice[(int)Good.Wood]) continue;
            if (Buy(p, owner, Good.Wood, 2) == 0 || owner.Coins < BuilderFee) continue;     // wood can cost more than the going rate
            owner.Coins -= BuilderFee; PayWithTax(p, BuilderFee);
            site.Work += effort;
            Note(p, $"works on {People[owner.Members[0]].Name}'s house, stage {site.Stage + 1} of 4");
            if (site.Work < House.StageWork) return;
            site.Work = 0;
            if (++site.Stage == House.Finished) Finish(site);
            return;
        }
        if (Treasury > 1_500_000L * _startPeople / 10_000)
        {
            Treasury -= 350; PayWithTax(p, 350);
            _wallWork += effort;
            Note(p, "works on the town wall");
        }
    }

    void Finish(House site)
    {
        _sites.Remove(site);
        if (site.Household < 0) { if (site.Stage == House.Finished) _freeHouses.Add(site.Id); return; }
        var owner = Households[site.Household];
        if (owner.House >= 0 && owner.House != site.Id) { site.Household = -1; if (site.Stage == House.Finished) _freeHouses.Add(site.Id); return; }
        owner.House = site.Id;
    }

    void DamageHouses(int count)
    {
        for (int i = 0; i < count; i++)
        {
            var h = Houses[_rng.Next(Houses.Count)];
            if (h.Stage != House.Finished) continue;
            h.Stage = 1; h.Work = 0;
            _freeHouses.Remove(h.Id);
            if (h.Household >= 0) Households[h.Household].House = -1;
            _sites.Add(h);
        }
    }

    // ---- health, families and the town purse ----

    void MorningRounds()
    {
        if (_healers.Count > 0)
            foreach (var p in People)
            {
                if (!p.Alive || p.Side != Side.Town || (!p.Sick && p.Health > 60) || _healerSlots <= 0) continue;
                var h = Households[p.Household];
                bool own = h.Coins >= HealerFee;
                if (!own && Treasury < 25000) continue;
                _healerSlots--;
                if (own) h.Coins -= HealerFee; else Treasury -= HealerFee;
                var healer = _healers[_rng.Next(_healers.Count)];
                PayWithTax(healer, HealerFee);
                p.Health = Math.Min(100, p.Health + 25);
                if (_rng.Chance(0.6)) p.Sick = false;
                Remember(p, healer.Id, 15, MemoryKind.Friend);
                Note(p, $"is treated by {healer.Name}");
            }
        if (_trollsEnabled) TownCouncil();
    }

    void HouseholdsEndDay()
    {
        int n = Households.Count;
        for (int i = 0; i < n; i++)
        {
            var h = Households[i];
            if (h.Members.Count == 0) continue;
            bool cold = false;
            if (Season == 3 || (Season != 1 && Day % 2 == 0)) { if (h.Wood > 0) h.Wood--; else cold = Season == 3; }
            KeepClothes(h);
            if (h.House < 0) FindHouse(h);
            if (h.Coins > 30000) { long rate = h.Coins / 500; h.Coins -= rate; Treasury += rate; }   // property tax

            int worstHunger = 0;
            foreach (int id in h.Members.ToArray())
            {
                var p = People[id];
                worstHunger = Math.Max(worstHunger, p.HungryDays);
                Age(p, h, cold);
            }
            if (h.Members.Count == 0) { CloseHousehold(h, null); continue; }
            if (!h.Members.Any(id => People[id].IsAdult(Day))) { Foster(h); continue; }
            h.BrokeDays = worstHunger > 0 ? h.BrokeDays + 1 : Math.Max(0, h.BrokeDays - 1);
            if (h.BrokeDays > 12 && _rng.Chance(0.15)) Leave(h);
        }
        Newcomers();
    }

    void Age(Person p, Household h, bool cold)
    {
        if (p.JailDays > 0) p.JailDays--;
        if (p.TripDays > 0 && --p.TripDays == 0) Note(p, $"is home with {p.Stock} {p.Sells.ToString().ToLower()} to sell");
        int age = p.AgeYears(Day);
        if (!p.Sick && _rng.Chance(0.0015 * (cold ? 3 : 1) * (h.House < 0 ? 2 : 1) * (p.HungryDays > 0 ? 2 : 1) * ColdInRags(p))) { p.Sick = true; Note(p, "falls ill"); }
        else if (p.Sick) { p.Health -= 5; if (_rng.Chance(0.12)) p.Sick = false; }
        if (p.HungryDays > 4) p.Health -= 8;
        else if (!p.Sick && p.Health < 100) p.Health = Math.Min(100, p.Health + 3);
        double yearly = age < 5 ? 0.02 : age < 50 ? 0.004 : age < 65 ? 0.03 : age < 75 ? 0.1 : 0.3;
        if (p.Health <= 0) { if (p.HungryDays > 4) Today.Starved++; Die(p, p.HungryDays > 4 ? "starves" : "dies of illness"); return; }
        if (_rng.Chance(yearly / DaysPerYear)) { Die(p, "dies of old age or misfortune"); return; }
        if (p.Spouse > p.Id && age is >= 18 and <= 42 && p.HungryDays == 0 && h.Members.Count < 7 && h.House >= 0 && h.Coins > 1000 && _rng.Chance(0.0021))
        {
            var child = NewPerson(Side.Town, 0);
            child.Nature = Nature.Child(p.Nature, People[p.Spouse].Nature, child.Seed);
            child.BornDay = Day; Join(child, h); Today.Births++;
            Note(p, $"has a child, {child.Name}");
        }
    }

    void Die(Person p, string how)
    {
        p.Alive = false; Today.Deaths++;
        Note(p, how);
        if (p.Spouse >= 0) { People[p.Spouse].Spouse = -1; p.Spouse = -1; }
        if (p.Household >= 0) Households[p.Household].Members.Remove(p.Id);
    }

    void Foster(Household orphans)
    {
        for (int i = 0; i < 40; i++)
        {
            var h = Households[_rng.Next(Households.Count)];
            if (h == orphans || h.Members.Count is 0 or > 5 || !h.Members.Any(id => People[id].IsAdult(Day))) continue;
            foreach (int id in orphans.Members.ToArray()) Join(People[id], h);
            CloseHousehold(orphans, h);
            return;
        }
    }

    void Leave(Household h)
    {
        foreach (int id in h.Members.ToArray())
        {
            var p = People[id];
            if (p.Spouse >= 0 && People[p.Spouse].Household != h.Id) { People[p.Spouse].Spouse = -1; p.Spouse = -1; }
            p.Alive = false; Today.Left++;
            Note(p, "leaves town to look for a better life");
        }
        h.Members.Clear();
        OutsideCoins += h.Coins; h.Coins = 0;
        CloseHousehold(h, null);
    }

    /// <summary>Settlers come when there are empty houses and the town is eating well.</summary>
    void Newcomers()
    {
        if (_freeHouses.Count < 20 || History.Count == 0 || History[^1].Hungry > History[^1].Population / 50 || Held(Site.NorthBridge)) return;
        for (int i = 0; i < 2; i++)
        {
            if (!_rng.Chance(0.5)) continue;
            long coins = Math.Min(OutsideCoins, 3000); OutsideCoins -= coins;
            var h = NewHousehold(coins); h.Bread = 15; h.Wood = 5;
            int age = 18 + _rng.Next(15);
            var a = NewPerson(Side.Town, age); var b = NewPerson(Side.Town, age);
            Join(a, h); Join(b, h); a.Spouse = b.Id; b.Spouse = a.Id;
            Today.Arrived += 2;
            FindHouse(h);
        }
    }

    const int GuardWage = 425;
    void TownEndDay()
    {
        var guards = People.Where(p => p.Alive && p.Side == Side.Town && p.Job == Job.Guard).ToList();
        foreach (var g in guards)
        {
            if (Treasury < GuardWage) { TakeJob(g, OpenJobs[_rng.Next(OpenJobs.Length)]); continue; }
            Treasury -= GuardWage; Households[g.Household].Coins += GuardWage; g.EarnedToday += GuardWage;
        }
        // Keep as many guards as the purse can carry for a season.
        int wanted = (int)Math.Clamp(Treasury / (GuardWage * 30), 40, _startPeople / 45);
        for (int i = guards.Count; i < Math.Min(wanted, guards.Count + 5); i++)
        {
            var p = People[_rng.Next(People.Count)];
            if (p.Alive && p.Side == Side.Town && p.IsAdult(Day) && p.AgeYears(Day) < 45 && p.Job != Job.Guard && p.TripDays == 0) TakeJob(p, Job.Guard);
        }
        for (int i = wanted; i < guards.Count - 10; i++) TakeJob(guards[i], Job.Farmer);
        if (WallTier < 3 && _wallWork > 3000 * WallTier) { _wallWork = 0; WallTier++; Log("town", $"The town finishes its wall to tier {WallTier}."); }
    }
}
