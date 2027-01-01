namespace LivingWorld.Sim;

/// <summary>What each does with a day: what the family is short of comes first, then the calling they follow, then whatever else pays.</summary>
public sealed partial class Realm
{
    /// <summary>Hours of a day spent at work, and metres walked in one.</summary>
    const double WorkHours = 10, Walk = Map.WalkMetresPerHour;
    static double Tired(double far, double loads) => 1 / (1 + loads * 2 * far / Walk / WorkHours);

    // ---- what is within reach ----

    void Survey(Settlement s)
    {
        var lie = new Lie { FarField = s.Lie.FarField }; s.Lie = lie; var at = s.Centre; var near = new Dictionary<int, Spot>[WildStock.Kinds]; for (int k = 0; k < near.Length; k++) near[k] = new();
        void See(Haunt h, Point p) { double d = Map.Distance(p, at); if (d < lie.Far[(int)h]) { lie.Far[(int)h] = d; lie.At[(int)h] = p; } }
        void Lies(Wild w, int c, Point p, double d) { int k = WildStock.Of(c); if (!near[(int)w].TryGetValue(k, out var g) || d < g.Far) near[(int)w][k] = new Spot(k, p, d); }
        double clear = s.Streets.Reach + 10;
        foreach (int c in Land.Round(at, 2400))
        {
            var p = Land.Middle(c); double d = Map.Distance(p, at); var kind = Land.Kind[c];
            if (kind is Terrain.Sea or Terrain.River or Terrain.Brook) { See(Haunt.Water, p); Lies(Wild.Fish, c, p, d); if (!Land.Rich && kind != Terrain.Sea) Lies(Wild.Clay, c, p, d); continue; }
            if (d < clear) continue;
            Lies(Wild.Greens, c, p, d);
            if (Land.Trees[c] > 40) { lie.Woods.Add(c); See(Haunt.Woods, p); Lies(Wild.Game, c, p, d); }
            else if (d > clear + 40 && Land.Soil[c] > 45 && kind is Terrain.Meadow or Terrain.Heath) Lies(Wild.Grass, c, p, d);
        }
        // Some stands are better timber or easier to get at than others, so a clearing never grows as a ring.
        double Effort(int c) { var p = Land.Middle(c); return Map.Distance(p, at) * (0.5 + 0.8 * Lumpy(p, 210, 23) + 0.3 * Lumpy(p, 75, 24)); }
        var effort = lie.Woods.ToDictionary(c => c, Effort); lie.Woods.Sort((a, b) => effort[a] != effort[b] ? effort[a].CompareTo(effort[b]) : a.CompareTo(b));
        if (lie.Woods.Count > 0) { lie.At[(int)Haunt.Woods] = Land.Middle(lie.Woods[0]); lie.Far[(int)Haunt.Woods] = Map.Distance(Land.Middle(lie.Woods[0]), at); }
        if (Land.Rich && Land.Pits != null)
            foreach (var pit in Land.Pits)
            {
                double d = Map.Distance(pit, at);
                if (d <= 2400) Lies(Wild.Clay, Land.At(pit), pit, d);
            }
        foreach (var seam in Land.Seams)
        {
            if (seam.Left <= 0) continue;
            double d = Map.Distance(seam.At, at); if (d > 5200) continue;
            if (seam.Ore) { if (d < lie.Far[(int)Haunt.Mine]) lie.Ore = seam; See(Haunt.Mine, seam.At); } else { if (d < lie.Far[(int)Haunt.Quarry]) lie.Rock = seam; See(Haunt.Quarry, seam.At); }
        }
        for (int k = 0; k < near.Length; k++) lie.Grounds[k].AddRange(near[k].Values);
        foreach (var w in new[] { Wild.Fish, Wild.Grass, Wild.Clay }) GroundFor(s, w, s.Id);
    }

    /// <summary>Where somebody would go to follow a calling from here, how far it is, and what share of a full day's yield there is for one more.</summary>
    (Point At, double Far, double Plenty) PlaceFor(Settlement s, Family f, Livelihood c, int hands)
    {
        var lie = s.Lie; int h = (int)c.Site;
        if (WildOf(c) is { } wild)
        {
            if (GroundFor(s, wild, f.Id) is not { } g) return (s.Centre, double.MaxValue, 0);
            return (g.At, g.Far, wild == Wild.Grass ? Math.Clamp(s.Loose / Minds / Math.Max(1, hands), 0, 1) : wild == Wild.Clay ? WildStock.Left(wild, g.Stretch) > 50 ? 1 : 0 : WildStock.Finds(wild, g.Stretch));
        }
        return c.Site switch
        {
            Haunt.Home or Haunt.Round => (HomeOf(f), 0, 1),
            Haunt.Garden => f.Garden is { } g ? (g.At, Map.Distance(HomeOf(f), g.At), GardenGives(f)) : (HomeOf(f), 60, f.NoGround >= 0 && Day - f.NoGround < 25 ? 0 : GardenGives(f)),
            Haunt.Mine => (lie.At[h], lie.Far[h], lie.Ore == null ? 0 : 1),
            Haunt.Quarry => (lie.At[h], lie.Far[h], lie.Rock == null ? 0 : 1),
            _ => (lie.At[h], lie.Far[h], 1)
        };
    }

    // ---- the day ----

    void Work(Family f)
    {
        var s = Places[f.Place]; var m = s.Market; if (Season == 0) CornToSowOn(f, s); double eats = Eats(f), days = Larder(f) / eats; bool winter = Season == 3;
        Array.Clear(f.Uses); f.Went = null; f.CameBy = null;
        int adults = Adults(f), foraging = 0, building = 0; bool fuel = f.Stock[(int)Ware.Log] < (winter ? 2.5 : 1) && f.Cold > 0.15;
        bool roofless = !Roofed(f);
        // What was left over on the plot of a house that is done comes indoors.
        if (f.Home is { Complete: true, Planks: > 0 } built) { f.Stock[(int)Ware.Plank] += built.Planks; built.Planks = 0; }
        var inn = s.Works.Find(w => w.Owner == f.Id && !w.Done && w.Plan == "waystation");
        foreach (int id in f.Members.ToArray())
        {
            var p = Souls[id]; if (p.Taken == Day) { if (Day >= p.ThinkDay) Reconsider(p, f, s); continue; }
            p.Doing = Doing.Rest; p.Acting = Job.None; p.AtHome = true; p.At = default; p.For = -1;
            if (_booths.Count > 0 && _booths.Exists(b => b.Clerk == id && b.Stands)) { p.Doing = Doing.Work; p.Acting = Job.Grocer; continue; }
            if (_hostels.Count > 0 && _hostels.Exists(h => h.Host == id)) { p.Doing = Doing.Work; p.Acting = Job.Innkeeper; continue; }
            if (_musters.Count > 0 && Marches(id)) { p.Doing = Doing.Travel; p.AtHome = false; continue; }
            if (f.Trip?.Who == id) { p.Doing = Doing.Travel; p.AtHome = false; continue; }
            if (!p.Grown(Day) || p.Sick || p.Years(Day) > 72) continue;
            if (Day >= p.ThinkDay) Reconsider(p, f, s);
            if ((days < 1.2 || days < 4 && f.Short > 0.2) && foraging < Math.Max(1, adults - (days < 1.2 ? 0 : 1))) { foraging++; Forage(p, f, s); continue; }
            if (fuel) { fuel = false; if (Fell(p, f, s, 5)) continue; }
            // A roof matters more than anything that is not food or fire. One of them keeps earning if there are two.
            if (roofless && (adults == 1 ? (Day + id) % 3 != 0 : building < adults - 1 || p.Calling == Job.None) && Raise(p, f, s)) { building++; continue; }
            // An inn of their own takes nothing until it is up: one of them works at it each day, with what timber and stone have been bought.
            if (inn != null && Math.Min(inn.Planks / inn.NeedPlanks, inn.Stone / inn.NeedStone) * inn.NeedDays > inn.Days + 0.001)
            {
                inn.Days = Math.Min(inn.NeedDays, inn.Days + 0.6 * Settler.ADay); inn.Version++; p.Doing = Doing.Build; p.Acting = Job.Builder; p.AtHome = false; p.At = inn.Place.At; inn = null; continue;
            }
            // Water first: a place without a well digs one between them, out of field stones and their own logs.
            if (s.Project is { Plan: "well" } well && Own(id, Day, 82) < 0.25)
            {
                well.Days = Math.Min(well.NeedDays, well.Days + 0.6 * Settler.ADay); well.Stone = Math.Min(well.NeedStone, well.Stone + 1.5 * Settler.ADay); if (well.Planks < well.NeedPlanks && f.Stock[(int)Ware.Log] > 2) { f.Stock[(int)Ware.Log] -= 1; well.Planks += Labour.PlanksPerLog; }
                well.Version++; p.Doing = Doing.Boon; p.AtHome = false; p.At = well.Place.At; continue;
            }
            // A well is everybody's, and whoever draws from it and sees a rotten board brings a log.
            if (f.Stock[(int)Ware.Log] > 2 && s.Works.Find(w => w is { Plan: "well", Done: true } && w.Rotten > w.NeedPlanks * 0.15) is { } old && Own(id, Day, 82) < 0.06)
            {
                f.Stock[(int)Ware.Log] -= 1; old.Rotten = Math.Max(0, old.Rotten - Labour.PlanksPerLog); WearTool(f, Job.Builder); p.Doing = Doing.Boon; p.AtHome = false; p.At = old.Place.At; continue;
            }
            if (Patches(p, f)) continue;
            if (Toil(p, f, s, p.Calling) || p.Spare != p.Calling && Toil(p, f, s, p.Spare)) continue;
            if (!roofless && building == 0 && f.Home is { Complete: false } && Raise(p, f, s)) { building++; continue; }
            if (building < 2 && f.Shed is { Done: false } && f.Hunger < 0.1 && SeedOwedBy(f) <= 0 && RaiseByre(p, f, s))          // beasts can wait: nobody hungry or in debt for corn builds for them { building++; continue; }
            if (f.Stock[(int)Ware.Log] < 12 && Fell(p, f, s, 6)) continue;
            if (s.Project is { } common) { common.Days = Math.Min(common.NeedDays, common.Days + 0.6 * Settler.ADay); common.Version++; p.Doing = Doing.Boon; p.AtHome = false; p.At = common.Place.At; if (common.Planks < common.NeedPlanks && f.Stock[(int)Ware.Log] > (common.Plan == "wall" ? 3 : 6)) { f.Stock[(int)Ware.Log] -= 2; common.Planks += 4; } }
        }
        Armful(f, s);
    }

    /// <summary>A low woodpile: one of them in turn steps out to the woods before the day's work, for as much as a person can carry, unless one of them is cutting all day.</summary>
    void Armful(Family f, Settlement s)
    {
        if (f.Stock[(int)Ware.Log] >= 2 || s.Lie.WoodCell is not (>= 0 and var c) || f.Members.Exists(i => Souls[i].Doing == Doing.CutWood)) return;
        var able = f.Members.FindAll(i => Souls[i] is { Sick: false, Played: false, Jail: < 0, Doing: not Doing.Travel } p && p.Grown(Day) && p.Years(Day) <= 72 && p.Taken != Day && !Away(p));
        if (able.Count == 0) return; double got = Land.Fell(c, (int)(Bags.OnFoot / Callings.Weighs[(int)Ware.Log])); if (got <= 0) return;
        f.Stock[(int)Ware.Log] += (float)got; s.Market.MadeToday[(int)Ware.Log] += got; Souls[able[Day % able.Count]].WoodOn = Day;
    }

    double Hand(Soul p, Family f, Job job, bool own = true) => Settler.ADay * p.SkillAt(job) * Math.Clamp(p.Health, 0.2, 1) * (0.85 + 0.3 * p.Nature.Diligent) * (own ? Tooled(f, job) : 1) * (1 - Families[p.Family].Fetching) * (1 - Families[p.Family].GoesRound) * (1 - 0.3 * p.Habit);
    static void Learn(Soul p, Job job) { float s = (float)p.SkillAt(job); p.Skills[job] = s + 0.0035f * Math.Max(0, 1.4f - s); }

    void Forage(Soul p, Family f, Settlement s)
    {
        // Whichever they think will fill the pot today.
        var water = GroundFor(s, Wild.Fish, p.Seed); var wood = GroundFor(s, Wild.Greens, p.Seed); double health = Math.Clamp(p.Health, 0.3, 1), cold = Season == 3 ? 0.5 : 1;
        double Fills(Spot? g, Wild w, double n) => g is { } x ? Settler.ADay * n * WildStock.Finds(w, x.Stretch) * Tired(x.Far, 1) * health * cold : 0;
        double catches = Fills(water, Wild.Fish, 3.2), picks = Fills(wood, Wild.Greens, 4); bool fish = catches * Callings.Feeds[(int)Ware.Fish] * (0.75 + 0.5 * Own(p.Id, Day, 95)) > picks * Callings.Feeds[(int)Ware.Greens];
        p.Doing = Doing.Forage; p.Acting = fish ? Job.Fisher : Job.Forager; p.AtHome = false; if ((fish ? water : wood) is not { } there) { p.At = Near(s.Centre, 90, p.Seed + Day); return; }
        f.Stock[(int)(fish ? Ware.Fish : Ware.Greens)] += (float)WildStock.Take(fish ? Wild.Fish : Wild.Greens, there.Stretch, fish ? catches : picks); p.At = Near(there.At, 90, p.Seed + Day);
    }

    internal Point Near(Point at, double reach, int number)
    {
        for (int i = 0; i < 6; i++)
        {
            double r = reach * Math.Sqrt(Own(number, i, 21)), a = 2 * Math.PI * Own(number, i, 22); var q = new Point(at.X + r * Math.Cos(a), at.Y + r * Math.Sin(a));
            if (!Land.Wet(q)) return q;
        }
        return at;
    }

    /// <summary>A day in the woods for logs. False if there are none within reach.</summary>
    bool Fell(Soul p, Family f, Settlement s, double most)
    {
        int c = s.Lie.WoodCell; if (c < 0) return false;
        if (Land.Trees[c] <= 40)
        {
            var lie = s.Lie; while (lie.WoodCell is >= 0 and var k && Land.Trees[k] <= 40) lie.Spent++;
            if ((c = lie.WoodCell) < 0) return false;
            lie.At[(int)Haunt.Woods] = Land.Middle(c); lie.Far[(int)Haunt.Woods] = Map.Distance(Land.Middle(c), s.Centre);
        }
        double far = s.Lie.Far[(int)Haunt.Woods], fells = most * Hand(p, f, Job.Woodcutter), got = Land.Fell(c, fells * Tired(far, Carted(p, f, far, fells * Callings.Weighs[(int)Ware.Log], 5)));
        f.Stock[(int)Ware.Log] += (float)got; s.Market.MadeToday[(int)Ware.Log] += got; s.Market.WorkedToday++; WearTool(f, Job.Woodcutter);
        p.Doing = Doing.CutWood; p.Acting = Job.Woodcutter; p.AtHome = false; p.At = Near(Land.Middle(c), 14, p.Seed + Day); Learn(p, Job.Woodcutter);
        return got > 0.2;
    }

    // Leave room for two batches of pots, including any made by hired hands.
    static double KilnRoom(Family f, Livelihood c) => 2 - f.Stock[(int)Ware.Pot] / c.Makes[0].N;

    bool Toil(Soul p, Family f, Settlement s, Job job, double rest = 1)
    {
        if (job == Job.Guard)
        {
            // At a gate, on the tower, or about the square.
            var tower = s.Works.Find(w => w.Plan == "watchtower" && w.Done); int post = (int)(Own(p.Seed, Day / 2, 11) * ((s.Wall?.Gates.Count ?? 0) + (tower != null ? 2 : 1)));
            var at_ = s.Wall is { } wall && post < wall.Gates.Count ? wall.Gates[post].At : tower != null && post % 2 == 0 ? tower.Place.At : s.Centre;
            p.Doing = Doing.Work; p.Acting = job; p.AtHome = false; p.At = Near(at_, at_ == s.Centre ? 14 : 3, p.Seed + Day); Learn(p, job); return true;
        }
        if (Callings.Of(job) is not { } c) return false;
        var m = s.Market;
        if (rest == 1) foreach (var (w, n) in c.Takes) f.Uses[(int)w] += (float)n;
        if (job == Job.Farmer) return Farm(p, f, s);
        if (job == Job.Merchant) return Peddle(p, f, s);
        if (job == Job.Coachman) return Fits(p, f, c);       // they build their wagon; the days the coach stands are for whatever else they do
        if (job == Job.Herder) return Minding(p, f, s);
        if (job == Job.Gardener) return Tends(p, f, s);
        if (job == Job.Grocer) { p.Doing = Doing.Work; p.Acting = job; p.At = HomeOf(f); Learn(p, job); return true; }
        if (Fits(p, f, c)) return true;
        // First what is asked for by the piece, and the rest of the day at what the trade always makes.
        if (rest == 1 && Crafts(p, f, s, c) is > 0 and var spent) { if (spent < 0.9) Toil(p, f, s, job, 1 - spent); return true; }
        var (makes, takes) = AtLanterns(f, m, c) ? (c.Also, c.AlsoTakes) : (c.Makes, c.Takes); var first = makes[0]; bool service = Callings.Service(first.W);
        if (!service && f.Stock[(int)first.W] > first.N * 6) return false;          // the shelves are full
        var (at, far, plenty) = PlaceFor(s, f, c, m.Hands[(int)job]);
        if (far > 6000 || f.GearFor(job)?.UsedOn == Day && !f.Members.Exists(i => i != p.Id && Souls[i].Calling == job)) return false;          // somebody else has the bench today
        var lent = c.Kit.Length > 0 && f.GearFor(job) == null ? BenchFor(f, c, s) : null;
        // What the wilds and the rock give is brought home on the cart, if there is more of it than an armful.
        double able = rest * Hand(p, f, job) * plenty, walks = c.Site is Haunt.Home or Haunt.Round || job == Job.Woodcutter ? c.Loads : Carted(p, f, far, able * c.Makes.Sum(x => x.N * Callings.Weighs[(int)x.W]), c.Loads);
        double done = able * Tired(far, walks) * (lent is { } l ? l.Gear.Worn < 1 ? 1 : WornOut : Geared(f, c));
        if (job == Job.Miller && !Mill(f)) done *= 0.25;        // by hand, between two stones
        if (job == Job.Sawyer && Works.Any(w => w.Owner == f.Id && w.Plan == "sawmill" && w.Done)) done *= 1.5;
        // What a day's brewing takes comes off the evenings served, not off the beds: the house is kept either way.
        double hand = done, brewed = job == Job.Innkeeper ? BrewsOwn(f, m, done) : 0; done = Math.Max(0, done - brewed / OwnBrewADay);
        if (job == Job.Potter) done = Math.Min(done, KilnRoom(f, c));
        foreach (var (w, n) in takes) done = Math.Min(done, f.Stock[(int)w] / n);
        // A night's bed takes no ale. Whoever keeps an inn and has run dry still keeps the house, and lets what beds stand empty.
        bool lets = false; if (hand >= 0.1) foreach (var (w, n) in c.Makes) if (w == Ware.Lodging && BedsToLet(f) - f.Stock[(int)w] >= 1) lets = true;
        if (done < 0.1 && !lets && brewed <= 0) return false;
        if (Array.IndexOf(TradesWithRights, job) is >= 0 and var right && !MayWork(p, f, s, (Right)right)) return false;
        if (job == Job.Woodcutter) return Fell(p, f, s, first.N);
        if (WildOf(c) is { } wild && GroundFor(s, wild, f.Id) is { } ground) { done = WildStock.Take(wild, ground.Stretch, done * Uses(c)) / Uses(c); if (done < 0.05) return false; }
        if (job is Job.Quarryman or Job.Miner)
        {
            var seam = (job == Job.Miner ? s.Lie.Ore : s.Lie.Rock)!;
            double dug = Math.Min(done * first.N, seam.Left);
            seam.Left -= dug;
            if (seam.Left <= 0)
            {
                Tell("mine", $"The {(job == Job.Miner ? "mine" : "quarry")} by {s.Name} is worked out.");
                Survey(s);
            }
            if (dug <= 0) return false;
            done = dug / first.N;
            if (job == Job.Miner)
            {
                long silver = SilverIn(dug, seam); f.Coins += silver; CoinsBrought += silver;
                Pile(m.Pool, new() { Of = Money.Silver, Count = silver });
            }
        }
        foreach (var (w, n) in takes) { if (!service) f.Stock[(int)w] -= (float)(n * done); m.UsedToday[(int)w] += n * done; }
        m.WorkedToday++;
        foreach (var (w, n) in makes) { double made = n * done; if (w == Ware.Lodging) made = Math.Max(0, Math.Min(n * hand, BedsToLet(f) - f.Stock[(int)w])); f.Stock[(int)w] += (float)made; m.MadeToday[(int)w] += made; }       // no more beds for the night than stand empty
        WearTool(f, job); if ((lent?.Gear ?? f.GearFor(job)) is { } gear) { gear.Worn += 1 / GearLasts; gear.UsedOn = Day; }
        p.Doing = Doing.Work; p.Acting = job; p.AtHome = far < 1; Learn(p, job); if (f.Guild is { } guild && guild.Job == job && p.SkillAt(job) < guild.Best) Learn(p, job);          // the others show them how
        p.At = far < 1 ? at : Near(at, c.Site == Haunt.Pasture ? 120 : c.Site == Haunt.Woods ? 60 : 16, p.Seed + Day / 3);
        if (lent is { } with) { long fee = Math.Min(f.Coins, (long)Math.Ceiling(with.Price)); f.Coins -= fee; with.Of.Coins += fee; with.Of.Took += fee; BenchesLent++; if (far < 1) { p.AtHome = false; p.At = with.Of.Home?.Pitch.Door ?? with.Of.Tent.At; } }
        return true;
    }
    bool Mill(Family f) => Works.Any(w => w.Owner == f.Id && w.Plan == "windmill" && w.Done);

    // ---- the fields ----

    /// <summary>How long whoever lies down at noon sleeps, in hours.</summary>
    public const double NapHours = 2;
    /// <summary>
    /// At the plough and at the harvest the diligent who have more before them than a day's work sleep at noon and work on after it, for what sleep gives
    /// back of the day to anybody: more in their own bed or tent, if it is near enough, than on the ground by the field. It does nothing for the hungry.
    /// </summary>
    // shortcut: only on their own fields; let the other trades and hired hands do it when their days have a length to run out of.
    double Nap(Soul p, Family f, double hand)
    {
        if (Season is not (0 or 2) || f.Hunger > 0.15 || p.Nature.Diligent < 0.5) return 0; double wants = 0; Croft? on = null;
        foreach (var x in f.Fields) { double days = x.Size * (Season == 0 ? x.Tired ? 0 : (1 - x.Sown) * Croft.SowDays / PloughPace(Strong(f)) : x.Sown > 0 ? (1 - x.Reaped) * Croft.ReapDays : 0); if (days > 0) { wants += days; on ??= x; } }
        if (on == null || wants <= hand) return 0;
        bool tent = InATent(f), abed = (Roofed(f) || tent) && Map.Distance(on.At, HomeOf(f)) < 0.06 * Walk && !WithoutABed(f).Contains(p.Id); if (!abed && Sky.At(Options.Seed, on.At, Day * 24.0 + 13).Rain > 0.1) return 0;      // nobody lies down in the rain
        p.NapOn = Day; p.NapAbed = abed; return Math.Min(NapHours * (!abed ? RoughEasesAnHour : tent ? TentEasesAnHour : BedEasesAnHour), !abed ? RoughEasesADay : tent ? TentEasesADay : BedEasesADay) / Settler.ADay;
    }

    /// <summary>What a sheaf weighs beside the corn in it, and what somebody carts out onto the fields in a winter's day, in kilograms.</summary>
    const double StrawAndAll = 2.2, DungADay = 400;
    bool Farm(Soul p, Family f, Settlement s)
    {
        double left = Hand(p, f, Job.Farmer) * (1 - Stormed(s.Centre)); left *= 1 + Nap(p, f, left); double whole = left; Croft? last = null; bool pinched = Larder(f) < Eats(f) * 40;
        // Strips are small, and a day's work may run over two or three of them.
        for (int n = 0; n < 4 && left > whole * 0.1; n++)
        {
            Croft? on = null;
            if (Season == 0)
            {
                // The strongest ground first. What is worn out they leave to grass for a year, unless the larder says otherwise.
                foreach (var x in f.Fields) if (x.Sown < 1 && (!x.Tired || pinched || x.Sown > 0) && (on == null || x.Sown > 0 || on.Sown <= 0 && x.Heart > on.Heart)) on = x;
                // All of it sown and time to spare: they take another strip.
                if (on == null && DayOfYear < 27 && MoreLand(f, s)) { on = Clear(f, s); if (on is { Heart: >= 1 }) left *= 0.8; }
                if (on == null) break;
                if (on.Rough > 0 && (left = Grub(on, left, f)) <= 0.05) { last = on; break; }
                double team = Yoked(on.In, f, left), pace = PloughPace(team) * Tired(Map.Distance(on.At, s.Centre), 1) / (Croft.SowDays * on.Size), means = Math.Min(1 - on.Sown, left * pace), short_ = means * on.Size * SeedCorn - f.Stock[(int)Ware.Grain], part = Seeds(f, on, short_ > 0 && SeedOnTrust(f, s, short_) < 0 ? 0 : means); if (part < 1e-4) break; Drew(on.In, f, p.Id, team * part / pace); on.Sown = Math.Min(1, on.Sown + part + 1e-9); left -= part / pace;
            }
            else if (Season == 1)
            {
                // Weeding and scaring crows: a few days for each acre or so.
                foreach (var x in f.Fields) if (x.Sown > 0 && x.Tended < DayOfYear * 0.1 - 2.9 && x.Tended < 3) { on = x; break; }
                if (on == null)
                {
                    if (f.Fields.Find(x => x.Rough > 0) is { } wood) { left = Grub(wood, left, f); last = wood; }
                    // Nothing to do on the land until harvest, and the hay stands ready.
                    else if (f.Fields.Count > 0 && Mow(s, left)) { s.Market.WorkedToday++; WearTool(f, Job.Farmer); p.Doing = Doing.Work; p.Acting = Job.Farmer; p.AtHome = false; p.At = Near(s.Lie.At[(int)Haunt.Pasture], 120, p.Seed + Day); return true; }
                    break;
                }
                double part = Math.Min(1.5, left / on.Size); on.Tended += part; left -= part * on.Size;
            }
            else if (Season == 2)
            {
                foreach (var x in f.Fields) if (x.Sown > 0 && x.Reaped < 1) { on = x; break; }
                if (on == null) { if (f.Fields.Find(x => x.Rough > 0) is { } wood) { left = Grub(wood, left, f); last = wood; } break; }
                double out_ = Map.Distance(on.At, s.Centre), pace = Tired(out_, Carted(p, f, out_, StrawAndAll * Math.Min(1 - on.Reaped, left / (Croft.ReapDays * on.Size)) * YieldOf(on), 1.5)) / (Croft.ReapDays * on.Size), part = Math.Min(1 - on.Reaped, left * pace), grain = part * YieldOf(on);
                on.Reaped = Math.Min(1, on.Reaped + part + 1e-9); left -= part / pace; f.Stock[(int)Ware.Grain] += (float)grain; s.Market.MadeToday[(int)Ware.Grain] += grain; MakeGoodSeed(f, s, grain);
            }
            else
            {
                // Winter is for clearing, and for carting out the dung.
                if (f.Fields.Find(x => x.Rough > 0) is { } wood) { left = Grub(wood, left, f); last = wood; }
                if (left > 0.05 && Spread(f, s, ref left) is { } fed) { last = fed; Carted(p, f, Map.Distance(fed.At, s.Centre), DungADay, LoadsADay, true); }
                break;
            }
            last = on;
        }
        if (last == null) return false;
        s.Market.WorkedToday++; WearTool(f, Job.Farmer); Learn(p, Job.Farmer);
        p.Doing = Doing.Work; p.Acting = Job.Farmer; p.AtHome = false; p.At = On(last, p.Id + Day);
        return true;
    }
    /// <summary>Whether they want more land than they have sown: last year they brought all of it in with days to spare, the barn is not still full, and people are asking for what grows.</summary>
    bool MoreLand(Family f, Settlement s)
    {
        double has = f.Fields.Sum(x => x.Tired ? 0 : x.Size), eats = Eats(f); var m = s.Market;
        if (f.Stretched && has >= f.Reached) return false;          // more than they could bring in
        if (f.Reached > 0 && has >= f.Reached * 1.35 + 0.5) return false;          // nobody trusts themselves with twice as much at once
        return has * Croft.Yields * 0.8 * Callings.Feeds[0] < eats * World.DaysPerYear || m.FoodMade < m.FoodWant * 1.4 && f.Stock[0] * Callings.Feeds[0] < eats * 200;
    }
    /// <summary>Winter comes, and they look at what they got in and what was left standing.</summary>
    void LookBack(Family f)
    {
        if (f.Fields.Count == 0) { f.Reached = 0; f.Stretched = false; return; }
        f.Reached = f.Fields.Sum(x => x.Size * x.Reaped); f.Stretched = f.Fields.Exists(x => x.Sown > 0.3 && x.Reaped < 0.97);
        int farmers = f.Members.Count(i => Souls[i].Calling == Job.Farmer); if (farmers > 0) { var m = Places[f.Place].Market; m.FieldsPer += 0.1 * (f.Reached / farmers - m.FieldsPer); }
    }
    /// <summary>Somewhere along a strip.</summary>
    Point On(Croft x, int number)
    {
        // Nobody stands working on the path that runs through it, if there is anywhere else.
        for (int again = 0; ; again++) { var e = x.Edge; double t = 0.1 + 0.8 * Own(number + again * 7919, 1, 21), u = 0.2 + 0.6 * Own(number + again * 7919, 2, 21); var p = Map.Between(Map.Between(e[0], e[1], t), Map.Between(e[3], e[2], t), u); if (again == 8 || Tread.At(p) <= Path) return p; }
    }
    double YieldOf(Croft x) => Croft.Yields * x.Size * x.Soil * (0.5 + 0.55 * x.Heart) * x.Care * Sky.Kind(Options.Seed, x.At, Year);

    // ---- a roof ----

    /// <summary>A day spent on the family's own house: finding the ground, felling, hewing or putting up. False if there is nothing to do for it.</summary>
    bool Raise(Soul p, Family f, Settlement s)
    {
        if (f.Home == null && !BeginHome(f, s)) return false;
        var h = f.Home!; if (h.Complete) return false;
        if (h.Stage < House.Finished && GivesUpBuilding(f, s, h)) return false;
        double rate = Settler.ADay * Math.Max(0.45, p.SkillAt(Job.Builder)) * Math.Clamp(p.Health, 0.3, 1);
        TakePlanks(f, 60 * (int)Settler.ADay); p.AtHome = false; p.At = h.Pitch.On(3 * (Own(p.Id, Day, 4) - 0.5), Pitch.Front + 1); p.Doing = Doing.Build; p.Acting = Job.Builder;
        if ((h.Planks > 0 || h.TakesDownNext) && h.Build(rate * Nailed(h), Roofed(f), Day) > 0.15) { Learn(p, Job.Builder); WearTool(f, Job.Builder); return true; }
        if (Salvage(p, f, s, rate, h.PlanksWanted(6 * (int)Settler.ADay)) is > 0 and var old) { h.Planks += old; WearTool(f, Job.Builder); return true; }      // old timber out of a ruin
        int logs = (int)Math.Min(5 * Settler.ADay, f.Stock[(int)Ware.Log] - 1);
        if (logs >= 2) { f.Stock[(int)Ware.Log] -= logs; h.Planks += logs * Labour.PlanksPerLog; WearTool(f, Job.Builder); return true; }     // hewn on the plot
        return Fell(p, f, s, 7);
    }
    /// <summary>The houses of parents who live in the village, for those who would live near them.</summary>
    List<Point> KinHere(Family f, Settlement s)
    {
        var known = new List<Point>();
        foreach (int i in f.Members) foreach (int parent in new[] { Souls[i].Mother, Souls[i].Father }) if (parent >= 0 && Souls[parent] is { Alive: true } q && q.Family != f.Id && Families[q.Family].Place == s.Id && Families[q.Family].Home is { } their) known.Add(their.Pitch.Place.At);
        return known;
    }
    /// <summary>What a village asks for a house that stands empty, at its market's prices: a quarter of what it would cost new, for what is still sound of it.</summary>
    double AskedFor(House old, Settlement s) => Architect.Cost(old.Design) * 0.25 * s.Market.Level * SoundShare(old);
    /// <summary>The household takes a house that stands empty in its village, for what the village asks or half of what it has.</summary>
    void MovesIn(Family f, Settlement s, House old)
    {
        long price = Math.Min(f.Coins / 2, (long)AskedFor(old, s));
        s.Vacant.Remove(old); f.Coins -= price; s.Treasury += price; f.Home = old; old.Household = f.Id; f.LodgesWith = -1; f.Worn = old.Complete ? old.Worn : 0; old.Worn = 0; if (old.FellOn >= 0) { old.FellOn = -1; RuinsTaken++; }
    }
    /// <summary>
    /// A household still without a roof, on a day it would work at its own house: if a finished one stands empty and what is still to do
    /// on their own is worth more than the village asks for that, they leave theirs as it stands and move in. In their own village first;
    /// else they set their mind on a village of their market. True if they moved in today.
    /// </summary>
    /// <summary>What an alehouse brews in its own pots in a day: a quarter of what a brewer's vat gives, out of as much grain to the mug.</summary>
    public static readonly double OwnBrewADay = Callings.Of(Job.Brewer)!.Makes[0].N / 4, GrainInAle = Callings.Of(Job.Brewer)!.Takes[0].N / Callings.Of(Job.Brewer)!.Makes[0].N;
    /// <summary>
    /// An innkeeper who has not the ale for the day's custom, because none was to be had or there was nothing to buy it with, brews their own
    /// out of grain in the house that the household will not need to eat these three days. No more than three days' custom, and it takes its share of the day.
    /// Returns the ale brewed.
    /// </summary>
    double BrewsOwn(Family f, Market m, double day)
    {
        int ale = (int)Ware.Ale, grain = (int)Ware.Grain, cheer = (int)Ware.Cheer;
        double busy = Math.Clamp((m.Sold[cheer] + m.Unmet[cheer] + 0.15 * CheerADay) / CheerADay / Math.Max(1, m.Hands[(int)Job.Innkeeper]), 0.05, 1), needs = CheerADay * AleInCheer * busy;
        if (f.Stock[ale] >= needs) return 0;
        double spare = Math.Min(f.Stock[grain], (Larder(f) - 3 * Eats(f)) / Callings.Feeds[grain]), brews = Math.Min(Math.Min(3 * needs - f.Stock[ale], OwnBrewADay * day), spare / GrainInAle); if (brews < 0.25) return 0;
        f.Stock[grain] -= (float)(brews * GrainInAle); f.Stock[ale] += (float)brews; m.UsedToday[grain] += brews * GrainInAle; m.MadeToday[ale] += brews; HomeBrewed += brews; return brews;
    }
    /// <summary>Mugs of ale innkeepers have brewed for their own house, since the beginning.</summary>
    public double HomeBrewed;

    bool GivesUpBuilding(Family f, Settlement s, House own)
    {
        if ((Day + f.Id) % 4 != 0) return false;
        double left = Architect.Cost(own.Design) * s.Market.Level * (1 - own.StandingShare);
        if (s.Vacant.Where(h => h.Complete && AskedFor(h, s) < left).OrderBy(h => Math.Abs(h.Design.Beds * 2 - f.Members.Count)).FirstOrDefault() is { } old)
        {
            f.Stock[(int)Ware.Plank] += own.Planks; own.Planks = 0; own.Household = -1; s.Vacant.Add(own); f.Home = null; MovesIn(f, s, old); GaveUpBuilding++;
            Tell("building", $"The {NameOf(f)} family of {s.Name} leave the house they had begun and move into one that stood empty.");
            return true;
        }
        if (EmptyElsewhere(f, s, KinHere(f, s).Count > 0, left) is { } there) f.GoesTo = there.Id;
        return false;
    }
    /// <summary>
    /// A village where a finished house stands empty and this household would as soon live: one of its own market, since that is where
    /// they hear of it. They have no roof, and no finished house stands empty at home. What holds them: fields they would have to give up,
    /// work that is further from there, a place where people do worse, a guard's post, a house of their own that is nearly done, and for
    /// a home bird parents living in the village.
    /// </summary>
    Settlement? EmptyElsewhere(Family f, Settlement s, bool kin, double left)
    {
        if (Roofed(f) || f.Trip != null || Day - f.MovedDay < MovesAgain && f.LodgesWith < 0 || Head(f) is not { } head || kin && head.Nature.Restless < 0.5) return null;
        if (f.Members.Exists(i => Souls[i].Calling == Job.Guard)) return null;
        Settlement? best = null; double near = double.MaxValue, here = double.NaN;
        foreach (var o in Places)
        {
            if (o == s || !o.Living || o.Market != s.Market || !o.Vacant.Exists(h => h.Complete && AskedFor(h, o) < left) || Map.Distance(o.Centre, s.Centre) is var d && d >= near) continue;
            if (f.Fields.Count > 0 && Map.Distance(f.Fields[0].At, o.Centre) >= KeepsFields) continue;
            bool further = false; foreach (int i in f.Members) if (Callings.Of(Souls[i].Calling) is { Site: Haunt.Woods or Haunt.Quarry or Haunt.Mine or Haunt.Water or Haunt.Pasture } c && o.Lie.Far[(int)c.Site] > Math.Max(900, s.Lie.Far[(int)c.Site])) further = true;
            if (further) continue; if (double.IsNaN(here)) here = Draw(s); if (Draw(o) < here) continue;
            best = o; near = d;
        }
        return best;
    }
    /// <summary>How near a field has to be to a village for a household that moves there to keep it, and how long a household that has just moved stays put.</summary>
    const double KeepsFields = 1500; const int MovesAgain = 150;
    /// <summary>Households that went to another village of their market for a house that stood empty there, and households that left a house they had begun for an empty one in their own village.</summary>
    public int MovedForAHouse, GaveUpBuilding;
    /// <summary>The household that set its mind on a house elsewhere goes, if a house still stands empty there when the day is over.</summary>
    void GoForAHouse(Family f)
    {
        var to = Places[f.GoesTo]; f.GoesTo = -1; var s = Places[f.Place]; if (Roofed(f) || KeepsAnInn(f) || f.Trip != null || to == s || !to.Living || !to.Vacant.Exists(h => h.Complete)) return;
        Tell("moving", $"The {NameOf(f)} family leave {s.Name} for a house that stands empty at {to.Name}.");
        Move(f, s, to); f.HouseThink = 0; if (BeginHome(f, to)) MovedForAHouse++;
    }
    static void TakePlanks(Family f, int most)
    {
        int n = Math.Min(f.Home!.PlanksWanted(most / Carpentry.PlanksPerDay) , (int)f.Stock[(int)Ware.Plank]);
        if (n > 0) { f.Stock[(int)Ware.Plank] -= n; f.Home.Planks += n; }
    }

    Needs NeedsOf(Family f)
    {
        var head = Head(f)!; int adults = Adults(f);
        long purse = (long)(Math.Max(0, f.Coins - 4 * Places[f.Place].Market.DaysPay) * 0.8 / Places[f.Place].Market.Level) + 9000 + 4500 * Math.Min(3, adults);      // coin, and what their own hands are worth
        return new Needs(head.Seed, f.Members.Count, f.Members.Select(i => Souls[i].Calling).FirstOrDefault(j => Callings.Of(j)?.Bench != null), purse, Places[f.Place].Lie.Far[(int)Haunt.Quarry] < 600);   // rock near by: they build in it; none: timber, and brick for some
    }

    /// <summary>The family finds itself a house that stands empty, or ground for one of its own.</summary>
    bool BeginHome(Family f, Settlement s)
    {
        if (Day < f.HouseThink) return false;
        f.HouseThink = Day + 4;
        if (s.Vacant.Count > 0)
        {
            // One that can be lived in before one that is half built or a ruin; and it is worth what is still sound of it.
            MovesIn(f, s, s.Vacant.OrderBy(h => h.Complete ? 0 : 1).ThenBy(h => Math.Abs(h.Design.Beds * 2 - f.Members.Count)).First()); return true;
        }
        var needs = NeedsOf(f); var known = KinHere(f, s);
        // Before they clear ground and fell trees for a new one: a finished house standing empty in a village they go to market with.
        if (EmptyElsewhere(f, s, known.Count > 0, double.MaxValue) is { } there) { f.GoesTo = there.Id; return false; }
        var head = Head(f)!; Point? work = Callings.Of(head.Calling) is { Site: not (Haunt.Home or Haunt.Round or Haunt.Garden or Haunt.Fields) } c && s.Lie.Far[(int)c.Site] < 3000 ? s.Lie.At[(int)c.Site] : f.Fields.Count > 0 ? f.Fields[0].At : null;
        bool trade = needs.Trade != Job.None;
        if (s.Streets.Look(ref _rng, head.Nature, known, work, Architect.FrontFor(needs), 2 + _rng.Next(3), trade) is not { } pitch || !GetsLeave(f, s, true)) return false;
        TakeGround(pitch, s);
        f.Home = new House { Id = Houses.Count, Household = f.Id, Pitch = pitch }; f.Home.Begin(Architect.For(needs, pitch)); Houses.Add(f.Home);
        return true;
    }
    /// <summary>Every house ever built, by its number.</summary>
    public readonly List<House> Houses = new();
    /// <summary>A town that grows over ploughland pays whoever worked it.</summary>
    void TakeGround(Pitch pitch, Settlement s)
    {
        s.Streets.Settle(pitch);
        MakeWay(s, pitch.Middle, pitch.Reach + 3);
    }
}
