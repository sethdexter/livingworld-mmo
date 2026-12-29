namespace LivingWorld.Sim;

/// <summary>Where a household's water comes from.</summary>
public enum Spring { None, Well, Brook, River }

public sealed partial class Family
{
    /// <summary>Where they fetch their water, how far that is from their door, and the spot they dip or wind it up at.</summary>
    public Spring WaterFrom; public double WaterFar; public Point WaterAt;
    /// <summary>The part of each of their days that goes on carrying it, and how far short of water they have lately been, from 0 to 1.</summary>
    public double Fetching, Thirst;
    /// <summary>The hours a day that a well at the door would have spared them, as they remember it over a year or so.</summary>
    internal double Toil;
    /// <summary>Days running their oxen have not had enough to drink.</summary>
    internal int OxenDry;
    // What they last saw of the water about: looked at again when they move, when a well is dug, and now and then.
    internal int WaterSeen, WellsSeen; internal Point WaterHome; internal Structure? Well; internal double FarWell, FarBrook, FarRiver; internal Point AtBrook, AtRiver;
}

public sealed partial class Settlement
{
    /// <summary>The part of what was asked of its wells today that they gave, 1 when there was enough, and the part of a day its households spend carrying water.</summary>
    public double WellsGave = 1, Fetching;
    /// <summary>The nearest brook and river to the middle of the place, looked for once.</summary>
    internal bool StreamsSeen; internal Point AtBrook, AtRiver; internal bool HasBrook, HasRiver;
}

public sealed partial class Settler
{
    /// <summary>Whole days without a drink, and the days of water in their skin.</summary>
    public int DaysDry { get; internal set; } public double Skin { get; internal set; } = 1;
    public const double SkinHolds = 2;
    /// <summary>Where they were last known to stand, if anybody has said.</summary>
    internal Point? Stood; internal int StoodOn = -1;
}

/// <summary>
/// Water. People and oxen drink every day, and it has to be carried: on a yoke from the well or the brook, so many loads, so far.
/// That time comes off everybody's work. A place far from water costs its people part of every day, a well gives only so much,
/// and in the summer of a poor year the brooks stop and the wells stand low. Whether a well is dug, and where, follows from the
/// carrying it would save those who would do the digging.
/// </summary>
public sealed partial class Realm
{
    /// <summary>What a person and an ox want in a day, in kg; what two buckets on a yoke hold; what a dug well gives in a day; and the hours it takes to wind a load up or to dip it.</summary>
    const double WaterAHead = 12, WaterAnOx = 35, Pails = 24, WellGives = 1500, Winds = 0.05, Dips = 0.02;
    /// <summary>The most of a day anybody gives to carrying water, how far they will go for it at all, how near counts as at the door, and how near a family looks for a stream of its own.</summary>
    const double FetchesAtMost = 0.35, WaterNoFarther = 3000, AtTheDoor = 30, OwnStream = 300;

    /// <summary>In the summer of a poor year the brooks stop running. Rivers do not.</summary>
    public bool BrooksDry(Point at) => Season == 1 && Sky.Kind(Options.Seed, at, Year) < Sky.Dry;
    /// <summary>How much of their water the wells give at this time of year: all of it, but for the summer of a poor year.</summary>
    public double WellsStand(Point at) => Season == 1 ? Math.Clamp(0.4 + 0.6 * (Sky.Kind(Options.Seed, at, Year) - 0.72) / 0.28, 0.4, 1) : 1;

    static double Load(double far, double there) => 2 * far / Walk + there;

    void WaterDay()
    {
        var asked = new Dictionary<Structure, double>(); var fs = new List<Family>();
        foreach (var s in Places)
        {
            if (!s.Living) continue; bool dry = BrooksDry(s.Centre); double stand = WellsStand(s.Centre); if (dry && DayOfYear == World.DaysPerYear / 4) Tell("drought", $"No rain at {s.Name} for weeks. The brooks have stopped running, and the wells stand low.");
            asked.Clear(); fs.Clear(); int wells = 0; foreach (var w in s.Works) if (w is { Plan: "well", Done: true }) wells++;
            if (!s.StreamsSeen) Streams(s);
            foreach (int i in s.Families)
            {
                var f = Families[i]; if (f.Gone || f.Members.Count == 0) continue; fs.Add(f); Sources(f, s, wells);
                f.WaterFrom = Nearest(f, dry); if (f.WaterFrom == Spring.Well) asked[f.Well!] = asked.GetValueOrDefault(f.Well!) + Wants(f);
            }
            // A played person's oxen stand where their holding is, and drink from the same wells.
            foreach (var h in _holdings) if (h.Place == s.Id && h.Books.Oxen > 0) { var b = h.Books; Sources(b, s, wells, h.At); b.WaterFrom = Nearest(b, dry); if (b.WaterFrom == Spring.Well) asked[b.Well!] = asked.GetValueOrDefault(b.Well!) + WaterAnOx * b.Oxen; }
            double least = 1, carrying = 0;
            foreach (var f in fs)
            {
                double people = WaterAHead * f.Members.Count, oxen = WaterAnOx * f.Oxen, need = people + oxen, hours = 0, got = 0;
                double stream = dry ? f.FarRiver : Math.Min(f.FarBrook, f.FarRiver); bool brook = !dry && f.FarBrook <= f.FarRiver;
                if (f.WaterFrom == Spring.Well)
                {
                    // What the well gives is shared out. People carry theirs home, and the oxen are led to it morning and evening and it is wound up for them.
                    double share = Math.Min(1, WellGives * stand / asked[f.Well!]); least = Math.Min(least, share); got = share;
                    hours += share * (people / Pails * Load(f.FarWell, Winds) + oxen / Pails * Winds) + (oxen > 0 ? 4 * f.FarWell / Walk : 0);
                    f.WaterFar = f.FarWell; f.WaterAt = f.Well!.Place.At;
                }
                if (got < 1 && stream <= WaterNoFarther)
                {
                    // The rest, or all of it, comes from running water, however far that is.
                    hours += (1 - got) * people / Pails * Load(stream, Dips) + (oxen > 0 ? 4 * stream / Walk : 0);
                    if (got < 0.5) { f.WaterFar = stream; f.WaterAt = brook ? f.AtBrook : f.AtRiver; if (f.WaterFrom == Spring.Well) f.WaterFrom = brook ? Spring.Brook : Spring.River; }
                    got = 1;
                }
                if (f.WaterFrom == Spring.None) { f.WaterFar = double.MaxValue; f.WaterAt = f.WaterHome; }
                int carry = 0; foreach (int id in f.Members) if (Souls[id].Years(Day) >= 8) carry++; double day = Math.Max(1, carry) * WorkHours, most = FetchesAtMost * day;
                if (hours > most) { got *= most / hours; hours = most; }
                // People drink before the oxen do.
                double have = got * need, shortP = Math.Max(0, 1 - have / people), shortO = oxen > 0 ? Math.Max(0, 1 - Math.Max(0, have - people) / oxen) : 0;
                f.Fetching = hours / day; f.Thirst += 0.25 * (shortP - f.Thirst); if (f.Thirst < 0.001) f.Thirst = 0; carrying += f.Fetching;
                double atDoor = need / Pails * Winds + people / Pails * 2 * AtTheDoor / Walk + (oxen > 0 ? 4 * AtTheDoor / Walk : 0);
                f.Toil += (Math.Max(0, hours - atDoor) + shortP * day - f.Toil) / World.DaysPerYear;
                f.OxenDry = shortO > 0.5 ? f.OxenDry + 1 : 0;
                if (f.OxenDry > 2) for (int n = f.Oxen; n > 0; n--) if (_rng.Chance(0.2)) { f.Oxen--; f.Stock[(int)Ware.Meat] += (float)MeatAHead; f.Stock[(int)Ware.Hide] += 1; s.Market.MadeToday[(int)Ware.Meat] += MeatAHead; }
            }
            foreach (var h in _holdings) if (h.Place == s.Id) { if (h.Books.Oxen > 0) Waters(h, s, dry, h.Books.Well != null && asked.TryGetValue(h.Books.Well, out double all) ? Math.Min(1, WellGives * stand / all) : 1); else h.Books.OxenDry = 0; }
            s.WellsGave = least; s.Fetching = fs.Count > 0 ? carrying / fs.Count : 0;
            if ((Day + s.Id) % 5 == 0 && s.Project == null) DigsAWell(s, fs);
        }
    }
    double Wants(Family f) => WaterAHead * f.Members.Count + WaterAnOx * f.Oxen;
    /// <summary>Where a household goes for water, of what it knows about: whichever costs the fewest steps for a load.</summary>
    static Spring Nearest(Family f, bool dry)
    {
        double stream = dry ? f.FarRiver : Math.Min(f.FarBrook, f.FarRiver);
        return f.Well != null && Load(f.FarWell, Winds) <= Load(stream, Dips) ? Spring.Well : stream <= WaterNoFarther ? f.FarBrook <= f.FarRiver && !dry ? Spring.Brook : Spring.River : f.Well != null ? Spring.Well : Spring.None;
    }

    /// <summary>How near their holding a played person has to be for the watering to be theirs to do.</summary>
    public const double WatersWithin = 400;
    /// <summary>
    /// A played person's oxen are led to water morning and evening like anybody's. If the one they belong to is about and has that much of
    /// the day left, it comes off their day. If not, a neighbour's child leads them with their own, for what that part of a day is worth
    /// here, and that is owed like the hay. With no water in reach they go dry, and after some days they die of it.
    /// </summary>
    void Waters(Holding h, Settlement s, bool dry, double share)
    {
        var b = h.Books; var who = h.Keeper; double oxen = WaterAnOx * b.Oxen, hours = 0, got = 0, stream = dry ? b.FarRiver : Math.Min(b.FarBrook, b.FarRiver); bool brook = !dry && b.FarBrook <= b.FarRiver;
        if (b.WaterFrom == Spring.Well) { got = share; hours += share * oxen / Pails * Winds + 4 * b.FarWell / Walk; b.WaterFar = b.FarWell; b.WaterAt = b.Well!.Place.At; }
        if (got < 1 && stream <= WaterNoFarther) { hours += 4 * stream / Walk; if (got < 0.5) { b.WaterFar = stream; b.WaterAt = brook ? b.AtBrook : b.AtRiver; b.WaterFrom = brook ? Spring.Brook : Spring.River; } got = 1; }
        if (b.WaterFrom == Spring.None) { b.WaterFar = double.MaxValue; b.WaterAt = h.At; }
        double part = hours / WorkHours; h.Watering = part; h.Led = false;
        if (part > 0)
        {
            if (who.Stood is { } stood && who.StoodOn == Day && Map.Distance(stood, h.At) <= WatersWithin && who.DayLeft(Day) >= part) { if (who.WorkedOn != Day) { who.WorkedOn = Day; who.Worked = 0; } who.Worked += part; h.Led = true; }
            else { h.Owes += part * s.Market.DaysPay; if (part > 0.05) h.Word = $"{h.Word} Your oxen were led {b.WaterFar:N0} m to water for you. That is owed.".Trim(); }
        }
        b.OxenDry = got < 0.5 ? b.OxenDry + 1 : 0; if (b.OxenDry == 0) return;
        int died = 0; if (b.OxenDry > 2) for (int n = b.Oxen; n > 0; n--) if (_rng.Chance(0.2)) { b.Oxen--; died++; b.Stock[(int)Ware.Meat] += (float)MeatAHead; b.Stock[(int)Ware.Hide] += 1; s.Market.MadeToday[(int)Ware.Meat] += MeatAHead; }
        h.Word = $"{h.Word} {(died == 0 ? "Your oxen have had nothing to drink." : died == 1 ? "An ox of yours has died of thirst." : $"{died} oxen of yours have died of thirst.")}".Trim();
    }

    /// <summary>The nearest brook and the nearest river to the middle of a place, within the farthest anybody would carry.</summary>
    void Streams(Settlement s)
    {
        s.StreamsSeen = true; double brook = double.MaxValue, river = double.MaxValue;
        foreach (int c in Land.Round(s.Centre, WaterNoFarther))
        {
            var kind = Land.Kind[c]; if (kind is not (Terrain.Brook or Terrain.River)) continue; var p = Land.Middle(c); double d = Map.Distance(p, s.Centre);
            if (kind == Terrain.Brook) { if (d < brook) { brook = d; s.AtBrook = p; s.HasBrook = true; } } else if (d < river) { river = d; s.AtRiver = p; s.HasRiver = true; }
        }
    }
    /// <summary>What water there is about a household's door: the nearest well of the place that is dug, and the nearest brook and river.</summary>
    void Sources(Family f, Settlement s, int wells, Point? door = null)
    {
        var home = door ?? HomeOf(f); if (f.WaterSeen > 0 && Day + 1 - f.WaterSeen < 20 && f.WellsSeen == wells && f.WaterHome == home) return;
        var was = f.Well; bool moved = f.WaterHome != home;
        f.WaterSeen = Day + 1; f.WellsSeen = wells; f.WaterHome = home; f.Well = null; f.FarWell = f.FarBrook = f.FarRiver = double.MaxValue;
        foreach (var w in s.Works) if (w is { Plan: "well", Done: true } && Map.Distance(w.Place.At, home) is var d && d < f.FarWell) { f.FarWell = d; f.Well = w; }
        // With a new door or a new well what they remember of the carrying no longer tells them anything.
        if (moved || f.Well != was) f.Toil = 0;
        foreach (int c in Land.Round(home, OwnStream))
        {
            var kind = Land.Kind[c]; if (kind is not (Terrain.Brook or Terrain.River)) continue; var p = Land.Middle(c); double d = Map.Distance(p, home);
            if (kind == Terrain.Brook) { if (d < f.FarBrook) { f.FarBrook = d; f.AtBrook = p; } } else if (d < f.FarRiver) { f.FarRiver = d; f.AtRiver = p; }
        }
        if (f.FarBrook == double.MaxValue && s.HasBrook) { f.AtBrook = s.AtBrook; f.FarBrook = Map.Distance(home, s.AtBrook); }
        if (f.FarRiver == double.MaxValue && s.HasRiver) { f.AtRiver = s.AtRiver; f.FarRiver = Map.Distance(home, s.AtRiver); }
        // They stand on the bank, not in the middle of the stream.
        f.AtBrook = Shore(f.AtBrook, home, ref f.FarBrook); f.AtRiver = Shore(f.AtRiver, home, ref f.FarRiver);
    }
    Point Shore(Point water, Point home, ref double far)
    {
        if (far == double.MaxValue || far < 1) return water;
        for (double back = Land.Cell * 0.5; back <= Math.Min(far, 3 * Land.Cell); back += Land.Cell * 0.25)
        {
            var p = new Point(water.X + (home.X - water.X) * back / far, water.Y + (home.Y - water.Y) * back / far);
            if (!Land.Wet(p)) { far = Math.Max(1, far - back); return p; }
        }
        return water;
    }

    /// <summary>
    /// Whether a well is worth digging, and where. Each household remembers the hours a well at its door would have spared it,
    /// so one near them spares part of that. They dig it themselves, so the hours spared over the years they look ahead are set
    /// against the days and stuff it takes. A place by a brook does without, until a summer the brook stops.
    /// </summary>
    bool DigsAWell(Settlement s, List<Family> fs)
    {
        if (fs.Count == 0 || s.Works.Exists(w => w.Plan == "well" && !w.Done)) return false; var m = s.Market;
        bool none = !s.Works.Exists(w => w.Plan == "well"); var spots = none ? new List<Point> { s.Centre } : fs.OrderByDescending(f => f.Toil).ThenBy(f => f.Id).Take(8).Select(f => f.WaterHome).Where(p => !TooNearAWell(s, p, WellsApart)).ToList();
        Point? best = null; double most = 0;
        foreach (var at in spots)
        {
            double saves = 0; foreach (var f in fs) { double d = Map.Distance(f.WaterHome, at); if (d < WellServes) saves += f.Toil * (1 - d / WellServes); }
            if (saves > most) { most = saves; best = at; }
        }
        const double Ahead = 3 * World.DaysPerYear;
        if (best is not { } spot || most / WorkHours * m.DaysPay * Ahead < 1.5 * CostOf("well", m)) return false;
        if (none) { Start(s, "well", -1, new Plot(s.Centre, 0, 0)); return true; }
        if (s.Streets.Look(ref _rng, Nature.Middling, new[] { spot }, null, 2, 2, false, p => 4 * Map.Distance(p, spot)) is not { } pitch || Map.Distance(pitch.Middle, spot) > 90 || TooNearAWell(s, pitch.Middle, WellsApart * 0.75)) return false;
        TakeGround(pitch, s); Start(s, "well", -1, new Plot(pitch.Middle, pitch.Place.Facing, 0)); return true;
    }
    /// <summary>No well is dug this near another: a second one goes where the first does not reach, and whoever is between carries from the river or the brook if that is nearer.</summary>
    const double WellsApart = 90;
    static bool TooNearAWell(Settlement s, Point at, double within) => s.Works.Exists(x => x.Plan == "well" && Map.Distance(x.Place.At, at) < within);
    /// <summary>How far round a well it spares people their carrying.</summary>
    const double WellServes = 160;

    // ---- the player ----

    /// <summary>They drink where they stand and fill their skin, if there is a brook, a river or a dug well within reach of that spot. True if they had any need of it.</summary>
    public bool Drink(Settler who, Point at)
    {
        who.Stood = at; who.StoodOn = Day; if (who.DaysDry == 0 && who.Skin > Settler.SkinHolds - 0.5 || !FreshWater(at, DrinksWithin)) return false;
        who.Skin = Settler.SkinHolds; who.DaysDry = 0; who.Touch(); return true;
    }
    /// <summary>
    /// A day's drink. Where water is a short walk off they go to it in the evening, as their horse does, and an inn has it on the table.
    /// Out in the dry it comes out of the skin, or a mug of ale from the pack. After a day without they work badly, and after two they weaken fast.
    /// Somebody nobody is walking about as, or whose whereabouts nobody has told, is taken to look after themselves.
    /// </summary>
    void Drinks(Settler who)
    {
        if (who.Lodges || who.Stood is not { } at) { who.DaysDry = 0; return; }
        if (who.Slept == Night.Bed || FreshWater(at, StraysToDrink)) who.DaysDry = 0;
        else if (who.Skin >= 1) { who.Skin -= 1; who.DaysDry = 0; }
        else if (who.Spend(Ware.Ale, 1)) who.DaysDry = 0;
        else { who.DaysDry++; if (who.DaysDry > 1) who.Weaken(10, 15); }
        who.Touch();
    }
}
