namespace LivingWorld.Sim;

public sealed partial class Land
{
    List<Point>? _standingStones;
    List<Point>? _ritualStones;
    HashSet<int>? _removedStandingStones;
    List<Point>? _drainedStoneSites;

    /// <summary>Ancient standing-stone rings raised on dry high ground long before the first settlers came.</summary>
    public List<Point> StandingStones => _standingStones ??= new();
    /// <summary>Ritual stones raised elsewhere from fragments pried off the ancient monoliths.</summary>
    public List<Point> RitualStones => _ritualStones ??= new();
    /// <summary>Indices into <see cref="StandingStones"/> whose monoliths have been pried apart and disturbed.</summary>
    public HashSet<int> RemovedStandingStones => _removedStandingStones ??= new();
    /// <summary>Original sites where disturbed standing stones drained the surrounding earth.</summary>
    internal List<Point> DrainedStoneSites => _drainedStoneSites ??= new();

    internal void RestoreStandingStones()
    {
        if (StandingStones.Count == 0) PlaceStandingStones();
        if (_drainedStoneSites != null) foreach (var site in _drainedStoneSites) DrainAround(site);
        else if (_removedStandingStones != null) foreach (int idx in _removedStandingStones) if (idx >= 0 && idx < StandingStones.Count) DrainAround(StandingStones[idx]);
    }

    /// <summary>Seeds 7 ancient standing stones deterministically on dry upland clearings and fells away from water.</summary>
    internal void PlaceStandingStones()
    {
        var stones = StandingStones;
        if (stones.Count > 0) return;
        var rng = new Rng((ulong)(uint)Seed * 104729 + 37);
        int target = 7;
        for (int pass = 0; pass < 2 && stones.Count < target; pass++)
        {
            double minApart = pass == 0 ? 1600 : 800;
            float minHeight = pass == 0 ? 24f : 6f;
            for (int i = 0; i < 40_000 && stones.Count < target; i++)
            {
                int c = rng.Next(Side * Side);
                if (Kind[c] is Terrain.Sea or Terrain.River or Terrain.Brook or Terrain.Marsh) continue;
                if (Height[c] < minHeight || pass == 0 && Trees[c] > 140) continue;
                var at = Middle(c);
                if (Math.Abs(at.X) > 7200 || Math.Abs(at.Y) > 7200) continue;
                if (Beside(c).Any(n => Kind[n] <= Terrain.Brook)) continue;
                if (stones.Any(s => Map.Distance(s, at) < minApart) || Seams.Any(s => Map.Distance(s.At, at) < 90)) continue;
                stones.Add(at);
            }
        }
    }

    /// <summary>Permanently drains the soil fertility around a disturbed standing stone, storing the drained cap idempotently.</summary>
    Dictionary<int, byte>? _drainedSoilCap;
    internal void DrainAround(Point at, double radius = 120)
    {
        var cap = _drainedSoilCap ??= new();
        foreach (int c in Round(at, radius))
        {
            if (Kind[c] <= Terrain.Brook) continue;
            if (!cap.TryGetValue(c, out byte target))
            {
                double d = Map.Distance(Middle(c), at);
                double keep = 0.25 + 0.55 * Math.Clamp(d / radius, 0, 1);
                cap[c] = target = (byte)Math.Min(Soil[c], (int)Math.Round(Soil[c] * keep));
            }
            Soil[c] = Math.Min(Soil[c], target);
            if (Soil[c] < 90 && Kind[c] == Terrain.Meadow) Kind[c] = Terrain.Heath;
        }
    }
}

public sealed partial class Settler
{
    /// <summary>Fragments pried from standing stones, carried to raise ritual sites elsewhere.</summary>
    public int StoneShards { get; internal set; }
    /// <summary>The day, plus one, on which they last paid blood for a vision at a standing stone (0 if never).</summary>
    public int LastVisionDayPlusOne { get; internal set; }
}

/// <summary>
/// Standing stones, blood-paid visions, and the draining of the land when ancient stones are disturbed.
/// </summary>
public sealed partial class Realm
{
    public const double StoneReach = 4.0, StoneDrainRadius = 120.0;
    public const int VisionBloodCost = 25, VisionCooldownDays = 7;

    HashSet<int>? _removedStones;
    List<Point>? _raisedStones;
    List<Point>? _drainedSites;

    public IReadOnlyCollection<int> RemovedStones => _removedStones ??= new();
    public IReadOnlyList<Point> RaisedStones => _raisedStones ??= new();

    /// <summary>Syncs removed and raised standing stones onto <see cref="Land"/> and re-applies any soil drain after loading a kept land.</summary>
    internal void SyncStones()
    {
        Land.Whole();
        Land.RemovedStandingStones.Clear();
        if (_removedStones != null) foreach (int idx in _removedStones) Land.RemovedStandingStones.Add(idx);
        Land.RitualStones.Clear();
        if (_raisedStones != null) Land.RitualStones.AddRange(_raisedStones);
        if (_drainedSites != null)
        {
            foreach (var site in _drainedSites) DrainWildAndSoil(site);
        }
        else if (_removedStones is { Count: > 0 })
        {
            foreach (int idx in _removedStones)
                if (idx >= 0 && idx < Land.StandingStones.Count) DrainWildAndSoil(Land.StandingStones[idx]);
        }
    }

    void DrainWildAndSoil(Point at)
    {
        Land.DrainAround(at, StoneDrainRadius);
        WildStock.Carry(Fields);
        foreach (int c in Land.Round(at, StoneDrainRadius))
        {
            int stretch = WildStock.Of(c);
            if (stretch >= 0)
            {
                WildStock.Take(Wild.Greens, stretch, WildStock.Left(Wild.Greens, stretch) * 0.45);
                WildStock.Take(Wild.Game, stretch, WildStock.Left(Wild.Game, stretch) * 0.45);
            }
        }
        foreach (var x in Fields)
            if (Map.Distance(x.At, at) <= StoneDrainRadius) x.Soil = Math.Min(x.Soil, Math.Max(0.15, Land.Soil[Land.At(x.At)] / 255.0));
    }

    /// <summary>Finds an intact ancient standing stone or a raised ritual stone within reach. Ancient stones return <c>Index &gt;= 0</c>; ritual stones return <c>-1</c>.</summary>
    public (Point At, int AncientIndex, bool Ritual)? StandingStoneAt(Point at, double within = StoneReach)
    {
        SyncStonesLite();
        (Point At, int AncientIndex, bool Ritual)? best = null;
        double nearest = within;
        for (int i = 0; i < Land.StandingStones.Count; i++)
        {
            if (_removedStones?.Contains(i) == true) continue;
            double d = Map.Distance(Land.StandingStones[i], at);
            if (d <= nearest) { nearest = d; best = (Land.StandingStones[i], i, false); }
        }
        if (_raisedStones != null)
            for (int i = 0; i < _raisedStones.Count; i++)
            {
                double d = Map.Distance(_raisedStones[i], at);
                if (d <= nearest) { nearest = d; best = (_raisedStones[i], -1, true); }
            }
        return best;
    }

    void SyncStonesLite()
    {
        if (Land.StandingStones.Count == 0) Land.PlaceStandingStones();
        if ((_removedStones?.Count ?? 0) != Land.RemovedStandingStones.Count)
        {
            Land.RemovedStandingStones.Clear();
            if (_removedStones != null) foreach (int idx in _removedStones) Land.RemovedStandingStones.Add(idx);
        }
        if ((_raisedStones?.Count ?? 0) != Land.RitualStones.Count)
        {
            Land.RitualStones.Clear();
            if (_raisedStones != null) Land.RitualStones.AddRange(_raisedStones);
        }
    }

    static string CompassWay(Point from, Point to)
    {
        double dx = to.X - from.X, dy = to.Y - from.Y;
        if (Math.Abs(dx) < 25 && Math.Abs(dy) < 25) return "overhead";
        double a = Math.Atan2(dy, dx) * 180 / Math.PI;
        return a switch
        {
            >= -22.5 and < 22.5 => "to the east",
            >= 22.5 and < 67.5 => "to the north-east",
            >= 67.5 and < 112.5 => "to the north",
            >= 112.5 and < 157.5 => "to the north-west",
            >= -67.5 and < -22.5 => "to the south-east",
            >= -112.5 and < -67.5 => "to the south",
            >= -157.5 and < -112.5 => "to the south-west",
            _ => "to the west"
        };
    }

    /// <summary>Pays blood at a standing stone or ritual stone to receive a private, ambiguous omen grounded in the world's real state.</summary>
    public Spell SeekVision(Settler who, Point at)
    {
        if (!_settlers.Contains(who) || StandingStoneAt(at) is not { } stone)
            return new(false, "No standing stone rises within reach.");
        if (who.LastVisionDayPlusOne > 0 && Day - (who.LastVisionDayPlusOne - 1) < VisionCooldownDays)
            return new(false, "The cold stone drinks nothing more from you yet; the last vision still rings behind your eyes.");
        if (who.Health <= VisionBloodCost + 5)
            return new(false, "You have too little blood left in you to pay what the stone asks.");

        Hurt(who, VisionBloodCost);
        who.LastVisionDayPlusOne = Day + 1;
        who.Touch();

        string omen = ReadStoneOmen(stone.At);
        return new(true, $"Your palm opens against the lichened edge; dark blood runs into the groove, and for a breath the air goes still. {omen}");
    }

    string ReadStoneOmen(Point at)
    {
        // 1. Check upcoming storms over nearby settlements or this stone today or tomorrow.
        foreach (int d in new[] { Day, Day + 1 })
        {
            if (StormOn(at, d) != null)
                return d == Day ? "You glimpse black wind bowing the grass flat before nightfall, and thatch lifting under iron rain overhead." : "You glimpse a wall of black cloud gathering beyond the ridge to flatten corn and loosen timber before tomorrow is out.";
            if (Places.Where(p => p.Living).OrderBy(p => Map.Distance(p.Centre, at)).FirstOrDefault(p => StormOn(p.Centre, d) != null) is { } stormed)
                return $"You glimpse black wind and driving rain tearing at roofs and standing corn {CompassWay(at, stormed.Centre)}.";
        }

        // 2. Check active or hungry troll/robber threats nearest the stone.
        if (Clans.Where(c => c.Living && c.Members.Count > 0).OrderBy(c => Map.Distance(c.Lurk?.At ?? c.Camp, at)).FirstOrDefault() is { } clan)
        {
            var threatAt = clan.Lurk?.At ?? clan.Camp;
            string way = CompassWay(at, threatAt);
            if (clan.Lurk is { Members.Count: > 0 })
                return $"You glimpse watched ruts and iron waiting beside a lonely track {way}, where wheels turn and do not come home.";
            if (clan.Food / Math.Max(1, clan.Members.Count) < 12)
                return $"You glimpse hollow-bellied shadows sharpening clubs around cold ash {way}, looking toward the folds.";
        }

        // 3. Check nearest settlement's hunger, sickness, or sharpest shortage.
        if (Places.Where(p => p.Living).OrderBy(p => Map.Distance(p.Centre, at)).FirstOrDefault() is { } town)
        {
            string way = CompassWay(at, town.Centre);
            int sick = town.Families.Sum(i => Families[i].Members.Count(m => Souls[m] is { Alive: true, Sick: true }));
            double hungry = town.Families.Count == 0 ? 0 : town.Families.Average(i => Families[i].Hunger);
            if (hungry > 0.2)
                return $"You glimpse scraped meal-bins and cold hearths {way}, where hands reach into empty sacks.";
            if (sick > 0)
                return $"You glimpse fevered sleepers turning behind shut shutters {way}, and bitter stalks steeped too thin.";
            int shortWare = -1; double worst = 0.2;
            for (int w = 0; w < Callings.Wares; w++)
                if (!Callings.Service((Ware)w) && town.Market.Unmet[w] * town.Market.Price[w] > worst)
                { worst = town.Market.Unmet[w] * town.Market.Price[w]; shortWare = w; }
            if (shortWare >= 0)
                return $"You glimpse empty stalls {way}, and hands offering coin in vain for {Named((Ware)shortWare)}.";
            return $"You glimpse smoke rising straight from roofs {way}, while old stones keep their silence beneath the turf.";
        }

        return "You glimpse grey grass bending over empty hills where no hearth burns.";
    }

    /// <summary>Pries a stone shard/monolith loose with a pick or crowbar, removing the ancient stone and permanently draining the land around its original site.</summary>
    public Spell PryStandingStone(Settler who, Point at)
    {
        if (!_settlers.Contains(who) || StandingStoneAt(at) is not { AncientIndex: >= 0 } stone)
            return new(false, "There is no ancient standing stone here to pry loose.");
        if (!who.HasTool(Ware.Pick) && !who.Owns(Arm.Pick) && !who.HasTool(Ware.Crowbar))
            return new(false, "You need a pick or a crowbar to quarry into a standing stone.");
        if (who.DayLeft(Day) < 0.2 || Strength(who, 0.25, who.HasTool(Ware.Pick) || who.Owns(Arm.Pick) ? Ware.Pick : Ware.Crowbar) <= 0)
            return new(false, "You are too exhausted to heave the stone from its socket.");

        (_removedStones ??= new()).Add(stone.AncientIndex);
        Land.RemovedStandingStones.Add(stone.AncientIndex);
        (_drainedSites ??= new()).Add(stone.At);
        Land.DrainedStoneSites.Add(stone.At);
        DrainWildAndSoil(stone.At);

        who.StoneShards++;
        who.Touch();
        return new(true, "With iron and leverage the ancient stone groans and splits from its socket. You take a carved fragment, and the grass round the hollow turns grey and thin.");
    }

    /// <summary>Erects a new ritual standing stone at the chosen dry spot using a pried stone fragment.</summary>
    public Spell RaiseRitualStone(Settler who, Point at)
    {
        if (!_settlers.Contains(who) || who.StoneShards <= 0)
            return new(false, "You carry no fragment of a standing stone to set up.");
        if (Land.Wet(at)) return new(false, "A stone cannot be set up in the water.");
        if (StandingStoneAt(at, 8) != null) return new(false, "A standing stone rises here already.");
        if (who.DayLeft(Day) < 0.15 || Strength(who, 0.2) <= 0)
            return new(false, "You are too exhausted to set the stone upright.");

        who.StoneShards--;
        (_raisedStones ??= new()).Add(at);
        Land.RitualStones.Add(at);
        who.Touch();
        return new(true, "You lever the carved stone fragment upright into the earth. It holds the cold of the old ring.");
    }
}
