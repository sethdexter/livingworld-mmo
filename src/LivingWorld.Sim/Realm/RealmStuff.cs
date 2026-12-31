namespace LivingWorld.Sim;

public sealed partial class Family
{
    /// <summary>Planks' worth of their house that weather and use have spoiled and nobody has made good yet.</summary>
    public double Worn;
    /// <summary>Whether they have a cart, how far gone it is, and whether they have boards to sell from.</summary>
    public bool HasCart; internal double CartWorn; public bool HasStall;
}

public sealed partial class Settler
{
    /// <summary>Days of food still in them, and how many days they have gone without.</summary>
    internal double Fed = 2; public int DaysHungry { get; internal set; }
    /// <summary>True while nobody is walking about as them: they are taken to look after themselves.</summary>
    public bool Lodges = false;
}

/// <summary>
/// What things take to keep, not only to make: a roof needs planks now and then, a field needs seed, a guard needs a spear. All of it
/// comes out of somebody's store or off the market, so somebody has felled, dug or grown it first.
/// </summary>
public sealed partial class Realm
{
    /// <summary>The share of its timber and of its stone that a building loses in a year to weather and use.</summary>
    const double RotsAYear = 0.04, CrumblesAYear = 0.008;
    /// <summary>A building that has lost this share of its timber, and nobody has mended, is no longer fit for anything.</summary>
    const double FallsIn = 0.3;
    /// <summary>The most of a house's timber that weather spoils while people still live under it.</summary>
    const double SpoilsAtMost = 0.6;
    /// <summary>Grain that goes into the ground for each measure of land, about an eighth of what a middling harvest gives back.</summary>
    internal const double SeedCorn = 30;
    /// <summary>What a cart is made of, and how many metres of road wear one out.</summary>
    const double CartPlanks = 10, CartLasts = 500_000, PackLoad = Bags.OnFoot;
    /// <summary>What a stall's boards take, and a troll's hut.</summary>
    public const int StallPlanks = 8; const double StallLogs = 2, HutLogs = 6;

    // ---- roofs, walls and bridges ----

    /// <summary>A day of weather on everything that stands.</summary>
    void Weathers()
    {
        foreach (var f in Families) if (!f.Gone && f.Home is { Complete: true } h) f.Worn = Math.Min(h.Timber * SpoilsAtMost, f.Worn + h.Timber * RotsAYear / World.DaysPerYear * (0.7 + 0.6 * Own(h.Id, Year, 81)));
        EmptyHousesWeather();
        SteadsWeather();
        foreach (var w in Works)
        {
            if (!w.Done) continue; w.Rotten += w.NeedPlanks * RotsAYear / World.DaysPerYear * (0.6 + 0.8 * Own(w.Id, Year, 83)); w.Cracked += w.NeedStone * CrumblesAYear / World.DaysPerYear;
            if (w.Rotten < w.NeedPlanks * FallsIn || w.NeedPlanks <= 0) continue;
            // Nobody has seen to it for years. What was spoiled has to be made anew before it is any use.
            w.Planks = Math.Max(0, w.Planks - w.Rotten); w.Stone = Math.Max(0, w.Stone - w.Cracked); w.Days = Math.Max(0, w.Days - w.NeedDays * FallsIn); w.Rotten = w.Cracked = 0; w.Version++;
            if (Places[w.Settlement].Living) Tell("building", $"{(w.Plan == "wall" ? "The wall" : "The " + Structure.Called(w.Plan))} of {Places[w.Settlement].Name} has fallen into ruin.");
        }
    }
    /// <summary>How many houses have fallen into ruin with nobody living in them, and how many ruins a household has taken to build up again.</summary>
    public int HousesFallen, RuinsTaken;
    /// <summary>How many ruins are gone altogether, their ground free again, and how many planks neighbours have carried off from ruins for their own houses.</summary>
    public int RuinsGone, TimberTaken;
    /// <summary>A ruin is left standing this long for somebody to make a home of before its neighbours take timber from it.</summary>
    public const int RuinLeftAlone = World.DaysPerYear;
    /// <summary>
    /// A house nobody lives in weathers like any other, and nobody sets a plank in it. Whoever moves in finds it as it is by then. When as
    /// much of its timber is gone as ruins any building nobody mends, the roof comes down with the floors upstairs and what stood under
    /// them is spoiled: the walls that still stand are a start for a household that builds there again, and no home for anybody until
    /// then. A ruin goes on weathering, and after as long again nothing stands and the ground is anybody's. A house left half built
    /// goes the same way.
    /// </summary>
    void EmptyHousesWeather()
    {
        foreach (var s in Places) for (int n = s.Vacant.Count - 1; n >= 0; n--)
        {
            var h = s.Vacant[n]; if (h.Timber <= 0) continue;
            h.Worn += h.Timber * RotsAYear / World.DaysPerYear * (0.7 + 0.6 * Own(h.Id, Year, 81));
            if (h.Worn < h.Timber * FallsIn) continue;
            h.Worn = 0;
            if (h.FellOn >= 0) { h.Crumble(); Cleared(h, s); if (s.Living) Tell("building", $"Nothing stands any more of a ruin at {s.Name}. The ground is anybody's again."); continue; }
            bool whole = h.Complete; if (h.Unroof() == 0 && whole) h.RaisedTo(1 - FallsIn);
            h.FellOn = Day; HousesFallen++;
            if (s.Living) Tell("building", whole ? $"A house at {s.Name} that stood empty for years has fallen into ruin." : $"A house at {s.Name} that was never finished has fallen into ruin.");
        }
    }
    /// <summary>Nothing stands of it: it is no house of the village any more, and people walk and build over the ground.</summary>
    void Cleared(House h, Settlement s) { s.Vacant.Remove(h); h.Gone = true; s.Streets.Leave(h.Pitch); RuinsGone++; }
    /// <summary>What the village asks for a plank out of a ruin: the rate at which it would sell the ruin whole.</summary>
    static double OldTimber(House ruin, Settlement s) => Architect.Cost(ruin.Design) * 0.25 * s.Market.Level / Math.Max(1, ruin.Timber);
    /// <summary>
    /// A household that wants planks for its own house and has none goes to a ruin of its village that nobody has made a home of, if
    /// the village asks less for old timber than the market does for new: a day taking it apart from the top, seven planks in ten
    /// still sound. When the last piece is down the ground is free. Returns the planks brought away.
    /// </summary>
    int Salvage(Soul p, Family f, Settlement s, double rate, int want)
    {
        if (want <= 0 || s.Vacant.Count == 0) return 0;
        House? ruin = null; double near = double.MaxValue; var from = f.Home?.Pitch.Middle ?? s.Centre;
        foreach (var h in s.Vacant) if (h.FellOn >= 0 && Day - h.FellOn >= RuinLeftAlone && Map.Distance(h.Pitch.Middle, from) is var d && d < near) { ruin = h; near = d; }
        if (ruin == null) return 0;
        double ask = OldTimber(ruin, s); if (ask >= s.Market.Price[(int)Ware.Plank] || f.Coins < ask * 2) return 0;
        int most = (int)Math.Min(want / (1 - FallsIn) + 1, f.Coins / ask), sound = (int)Math.Round(ruin.TakeDown(rate, most) * (1 - FallsIn));
        long price = (long)Math.Ceiling(sound * ask); f.Coins -= price; s.Treasury += price; TimberTaken += sound;
        p.AtHome = false; p.At = ruin.Pitch.On(3 * (Own(p.Id, Day, 4) - 0.5), Pitch.Front + 1); p.Doing = Doing.Build; p.Acting = Job.Builder;
        if (ruin.Standing().Count == 0) { Cleared(ruin, s); if (s.Living) Tell("building", $"The last of a ruin at {s.Name} has been carried off for its timber. The ground is anybody's again."); }
        return sound;
    }
    // ---- somebody played at a ruin ----

    /// <summary>The ruin somebody stands at: on its plot or a few steps from it. Null where there is none.</summary>
    public House? RuinBy(Point at) { House? best = null; double near = double.MaxValue; foreach (var s in Places) foreach (var h in s.Vacant) if (h.FellOn >= 0 && h.Pitch.Covers(at, RuinNear) && Map.Distance(h.Pitch.Middle, at) is var d && d < near) { best = h; near = d; } return best; }
    /// <summary>How many steps from a ruin's plot one can still work on it.</summary>
    public const double RuinNear = 4;
    Settlement PlaceOf(House ruin) => Places.First(s => s.Vacant.Contains(ruin));
    /// <summary>What a plank out of that ruin costs: what its village asks, or nothing where nobody lives any more.</summary>
    public int OldTimberAsks(House ruin) => PlaceOf(ruin) is { Living: true } s ? Math.Max(1, (int)Math.Ceiling(OldTimber(ruin, s))) : 0;
    /// <summary>Days until its village lets anybody take timber from a ruin: none once it has stood its year, or where nobody lives any more.</summary>
    public int DaysUntilTimber(House ruin) => PlaceOf(ruin).Living ? Math.Max(0, ruin.FellOn + RuinLeftAlone - Day) : 0;
    /// <summary>Why somebody cannot take timber from a ruin where they stand, in words for them. Null if they can.</summary>
    public string? WhyNotTakeTimber(Settler who, Point at)
    {
        if (!_settlers.Contains(who)) return ""; if (RuinBy(at) is not { } ruin) return "There is no ruin here.";
        var s = PlaceOf(ruin); if (s.Living && Shuns(s, who)) return $"{s.Name} wants nothing to do with you.";
        if (DaysUntilTimber(ruin) is > 0 and var days) return $"{s.Name} leaves a ruin standing a year for somebody to make a home of. {days} {(days == 1 ? "day" : "days")} more.";
        if (!who.HasTool(Ware.Crowbar)) return "You need a crowbar to take it apart."; if (who.RoomFor(Ware.Plank) < 1) return "You cannot carry another plank.";
        if (who.Coins < OldTimberAsks(ruin)) return $"{s.Name} asks {OldTimberAsks(ruin)} for a plank of it, and you have not got that.";
        if (who.DayLeft(Day) < 0.01) return "You are exhausted."; return null;
    }
    /// <summary>
    /// Somebody played takes a ruin apart for a spell, as its neighbours do: from the top down, seven planks in ten still sound, as many as
    /// they can carry and pay its village for. Stone on top comes down first and gives no timber. With the last piece down the ground is
    /// anybody's. Returns the planks got, what was paid and how many pieces came down.
    /// </summary>
    public (int Planks, long Paid, int Down) TakeTimber(Settler who, Point at)
    {
        if (WhyNotTakeTimber(who, at) != null || RuinBy(at) is not { } ruin) return (0, 0, 0); var s = PlaceOf(ruin); int ask = OldTimberAsks(ruin);
        int most = Math.Min(who.RoomFor(Ware.Plank), ask > 0 ? (int)(who.Coins / ask) : int.MaxValue); double hand = Strength(who, tool: Ware.Crowbar); if (hand <= 0 || most < 1) return (0, 0, 0);
        int stood = ruin.Standing().Count, sound = Math.Min(most, (int)Math.Round(ruin.TakeDown(hand, (int)Math.Ceiling(most / (1 - FallsIn))) * (1 - FallsIn))), got = who.Take(Ware.Plank, sound); long price = (long)got * ask;
        who.Pay(-price); s.Treasury += price; TimberTaken += got; who.Touch(); int left = ruin.Standing().Count;
        if (left == 0) { Cleared(ruin, s); if (s.Living) Tell("building", $"The last of a ruin at {s.Name} has been carried off for its timber. The ground is anybody's again."); }
        return (got, price, stood - left);
    }
    static double SoundShare(House h) => h.FellOn >= 0 || !h.Complete ? h.StandingShare : h.Timber > 0 ? Math.Clamp(1 - h.Worn / h.Timber, 0, 1) : 1;
    /// <summary>How badly a family's roof lets the weather in, from 0 to 1.</summary>
    static double Leaks(Family f) => f.Home is { Complete: true, Timber: > 0 } h ? Leaking(f.Worn, h.Timber) : 0;

    /// <summary>One of them spends the day on the roof, if it is bad enough to bother them and there is timber. Careful people do not let it come to much.</summary>
    bool Patches(Soul p, Family f)
    {
        if (f.Home is not { Complete: true } h || f.Worn < 3 + 9 * (1 - Head(f)!.Nature.Careful)) return false;
        double most = Math.Min(f.Worn, Settler.ADay * Carpentry.PlanksPerDay * Math.Max(0.45, p.SkillAt(Job.Builder))), sawn = Math.Min(most, f.Stock[(int)Ware.Plank]), logs = Math.Min((most - sawn) / Labour.PlanksPerLog, Math.Max(0, f.Stock[(int)Ware.Log] - (Season == 3 ? 3 : 1)));
        double done = sawn + logs * Labour.PlanksPerLog;
        if (done < 2) { int got = Salvage(p, f, Places[f.Place], Math.Max(0.45, p.SkillAt(Job.Builder)) * Math.Clamp(p.Health, 0.3, 1), (int)Math.Ceiling(f.Worn)); if (got <= 0) return false; f.Stock[(int)Ware.Plank] += got; WearTool(f, Job.Builder); return true; }
        f.Stock[(int)Ware.Plank] -= (float)sawn; f.Stock[(int)Ware.Log] -= (float)logs; f.Worn -= done; h.Iron = Math.Max(0, h.Iron - done / House.PlanksABar * 0.5); WearTool(f, Job.Builder); Learn(p, Job.Builder);
        p.Doing = Doing.Build; p.Acting = Job.Builder; p.AtHome = false; p.At = h.Pitch.On(3 * (Own(p.Id, Day, 4) - 0.5), Pitch.Front + 1); return true;
    }

    /// <summary>Whoever a building belongs to pays to have it kept up.</summary>
    void Upkeep_(Structure w, Market m)
    {
        if (w.Rotten < Math.Min(w.NeedPlanks * 0.12, Math.Max(2, w.NeedPlanks * 0.03))) return;          // a well has only a few boards, and wants them seen to before they are all gone
        Family? f = w.Owner >= 0 ? Families[w.Owner] : null; var s = Places[w.Settlement]; if (f is { Gone: true } || f == null && Structure.IsByre(w.Plan)) return;          // a shed nobody keeps is nobody's to mend
        if ((f?.Coins ?? s.Treasury) < m.DaysPay * 2) return; var basket = new float[Callings.Wares]; long chest = s.Treasury;
        Buy(f, s, m, Ware.Plank, Math.Min(12, w.Rotten), m.Worth[(int)Ware.Plank] * 1.6, into: basket); if (w.Cracked >= 1) Buy(f, s, m, Ware.Stone, Math.Min(6, w.Cracked), m.Worth[(int)Ware.Stone] * 1.6, into: basket);
        w.Rotten -= basket[(int)Ware.Plank]; w.Cracked = Math.Max(0, w.Cracked - basket[(int)Ware.Stone]);
        double days = basket[(int)Ware.Plank] / Carpentry.PlanksPerDay; if (days > 0.05) Buy(f, s, m, Ware.Building, days, m.Worth[(int)Ware.Building] * 1.6, from: (b, _) => SendTo(b, w.Place.At));
        if (f == null) s.Keeps += 0.01 * (chest - s.Treasury);
    }

    // ---- seed ----

    /// <summary>How much of a strip they have the seed for, out of what they mean to sow. The seed goes into the ground.</summary>
    static double Seeds(Family f, Croft x, double part)
    {
        double needs = part * x.Size * SeedCorn, has = f.Stock[(int)Ware.Grain]; if (needs > has) { part *= has / needs; needs = has; }
        f.Stock[(int)Ware.Grain] -= (float)needs; return part;
    }
    /// <summary>The grain they must not eat or sell if they are to sow what they have next spring.</summary>
    double SeedKept(Family f) { double all = 0; foreach (var x in f.Fields) if (!x.Tired) all += x.Size * (Season == 0 ? 1 - x.Sown : Season == 1 ? 0 : 1); return all * SeedCorn; }

    // ---- arms, carts and boards ----

    /// <summary>What a guard needs to be worth their pay: iron for a spear and a shield, and wood for both. The chest buys it.</summary>
    void Arms(Settlement s, Market m)
    {
        foreach (int i in s.Families) foreach (int k in Families[i].Members)
        {
            var p = Souls[k]; if (p.Calling != Job.Guard) continue;
            if (p.Armed) { if (_rng.Chance(1.0 / (3 * World.DaysPerYear))) p.Armed = false; continue; }
            if (s.Racked > 0) { s.Racked--; p.Armed = true; continue; }
            if (s.Rack[0] < 2) { var got = new float[Callings.Wares]; Buy(null, s, m, Ware.Iron, 2 - s.Rack[0], m.Worth[(int)Ware.Iron] * 2, into: got); s.Rack[0] += got[(int)Ware.Iron]; }
            if (s.Rack[1] < 3) { var got = new float[Callings.Wares]; Buy(null, s, m, Ware.Plank, 3 - s.Rack[1], m.Worth[(int)Ware.Plank] * 2, into: got); s.Rack[1] += got[(int)Ware.Plank]; }
            if (s.Rack[0] >= 1.98 && s.Rack[1] >= 2.98) { s.Rack[0] = s.Rack[1] = 0; p.Armed = true; }
        }
    }

    /// <summary>A trader, or whoever would have used one lately, without a cart makes one as soon as there is the wood for it, and until then goes with a pack.</summary>
    static void Carts(Family f)
    {
        if (f.HasCart || f.Stock[(int)Ware.Plank] < CartPlanks || f.Stock[(int)Ware.Iron] < 1) return;
        f.Stock[(int)Ware.Plank] -= (float)CartPlanks; f.Stock[(int)Ware.Iron] -= 0.5f; f.HasCart = true; f.CartWorn = 0;
    }
    static double Room(Family f) => f.HasCart && f.Draws ? CartLoad : PackLoad;

    /// <summary>Whether they have something to set their goods out on. It takes a couple of logs, and does not last for ever.</summary>
    bool Boards(Family f)
    {
        if (f.HasStall) { if (_rng.Chance(1 / 200.0)) f.HasStall = false; return true; }
        if (f.Stock[(int)Ware.Log] < StallLogs + 1) return false; f.Stock[(int)Ware.Log] -= (float)StallLogs; return f.HasStall = true;
    }

    /// <summary>Poles for a troll's hut, from the nearest trees that will do.</summary>
    bool Poles(Clan clan)
    {
        foreach (int c in Land.Round(clan.Camp, 450).Where(c => Land.Trees[c] > 40).OrderBy(c => Map.Distance(Land.Middle(c), clan.Camp)).ToList()) { clan.Poles += Land.Fell(c, HutLogs - clan.Poles); if (clan.Poles >= HutLogs - 0.01) { clan.Poles = 0; return true; } }
        return false;
    }

    // ---- the player's supper ----

    /// <summary>A settler eats out of their pack, what will not keep first. With nothing to eat no wound mends, and after a day or two they weaken.</summary>
    void Sup(Settler who)
    {
        Sicken(who); Bleed(who); if (who.Lodges) { who.DaysHungry = 0; return; }
        // A son or daughter near home at night ate at the family's table, which reckons with them as one of its own. A hungry house feeds them no better than itself.
        if (AtKin(who, out var kin) && kin.Hunger < 0.5) { who.DaysHungry = 0; who.Touch(); return; }
        foreach (int w in EatOrder) while (who.Fed < 1 && w != (int)Ware.Flour && who.Spend((Ware)w, 1)) who.Fed += Callings.Feeds[w];
        if (who.Fed >= 0.99) { who.Fed -= 1; who.DaysHungry = 0; } else { who.DaysHungry++; if (who.DaysHungry > 2) who.Weaken(8, 15); if (who.DaysHungry == StarvesIn) Edge(who, "hunger"); }
        who.Touch();
    }
}
