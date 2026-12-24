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
        var lie = new Lie { FarField = s.Lie.FarField }; s.Lie = lie; var at = s.Centre; int grass = 0, water = 0, woods = 0;
        void See(Haunt h, Point p) { double d = Map.Distance(p, at); if (d < lie.Far[(int)h]) { lie.Far[(int)h] = d; lie.At[(int)h] = p; } }
        double clear = s.Streets.Reach + 10;
        foreach (int c in Land.Round(at, 2400))
        {
            var p = Land.Middle(c); double d = Map.Distance(p, at); var kind = Land.Kind[c];
            if (kind is Terrain.Sea or Terrain.River or Terrain.Brook) { See(Haunt.Water, p); if (d < 1000) water += kind == Terrain.Brook ? 1 : 3; }
            else if (Land.Trees[c] > 40 && d > clear) { lie.Woods.Add(c); See(Haunt.Woods, p); woods++; }
            else if (d < 1100 && Land.Soil[c] > 45 && kind is Terrain.Meadow or Terrain.Heath) { grass++; if (d > clear + 40) See(Haunt.Pasture, p); }
        }
        // Some stands are better timber or easier to get at than others, so a clearing never grows as a ring.
        double Effort(int c) { var p = Land.Middle(c); return Map.Distance(p, at) * (0.5 + 0.8 * Patchy(p, 210, 23) + 0.3 * Patchy(p, 75, 24)); }
        static double Patchy(Point p, double size, int which)
        {
            double x = p.X / size, y = p.Y / size; int i = (int)Math.Floor(x), k = (int)Math.Floor(y); x -= i; y -= k; x = x * x * (3 - 2 * x); y = y * y * (3 - 2 * y);
            return (Own(i, k, which) * (1 - x) + Own(i + 1, k, which) * x) * (1 - y) + (Own(i, k + 1, which) * (1 - x) + Own(i + 1, k + 1, which) * x) * y;
        }
        var effort = lie.Woods.ToDictionary(c => c, Effort); lie.Woods.Sort((a, b) => effort[a] != effort[b] ? effort[a].CompareTo(effort[b]) : a.CompareTo(b));
        if (lie.Woods.Count > 0) { lie.At[(int)Haunt.Woods] = Land.Middle(lie.Woods[0]); lie.Far[(int)Haunt.Woods] = Map.Distance(Land.Middle(lie.Woods[0]), at); }
        foreach (var seam in Land.Seams)
        {
            if (seam.Left <= 0) continue;
            double d = Map.Distance(seam.At, at); if (d > 5200) continue;
            if (seam.Ore) { if (d < lie.Far[(int)Haunt.Mine]) lie.Ore = seam; See(Haunt.Mine, seam.At); } else { if (d < lie.Far[(int)Haunt.Quarry]) lie.Rock = seam; See(Haunt.Quarry, seam.At); }
        }
        // Potters dig their clay by the water.
        lie.Far[(int)Haunt.Clay] = lie.Far[(int)Haunt.Water]; lie.At[(int)Haunt.Clay] = lie.At[(int)Haunt.Water];
        int fields = Fields.Count(x => Map.Distance(x.At, at) < 1100);
        lie.Herders = Math.Max(0, grass - fields * 2.5) / 90.0; lie.Fishers = water / 28.0; lie.Hunters = woods / 900.0; lie.Foragers = 1 + woods / 260.0;
        if (lie.Far[(int)Haunt.Woods] < double.MaxValue && lie.Far[(int)Haunt.Pasture] == double.MaxValue) { lie.At[(int)Haunt.Pasture] = lie.At[(int)Haunt.Woods]; lie.Far[(int)Haunt.Pasture] = 900; }
    }

    /// <summary>Where somebody would go to follow a calling from here, how far it is, and what share of a full day's yield there is for one more.</summary>
    (Point At, double Far, double Plenty) PlaceFor(Settlement s, Family f, Livelihood c, int hands)
    {
        var lie = s.Lie; int h = (int)c.Site; double Share(double room) => Math.Clamp(room / Math.Max(1, hands), 0, 1);
        return c.Site switch
        {
            Haunt.Home or Haunt.Round => (HomeOf(f), 0, 1),
            Haunt.Garden => (HomeOf(f), 60, Season == 3 ? 0.25 : Season == 0 ? 0.8 : 1.25),
            Haunt.Pasture => (lie.At[h], lie.Far[h], Share(lie.Herders)),
            Haunt.Water => (lie.At[h], lie.Far[h], Share(lie.Fishers)),
            Haunt.Woods => (lie.At[h], lie.Far[h], c.Job == Job.Hunter ? Share(lie.Hunters) : 1),
            Haunt.Mine => (lie.At[h], lie.Far[h], lie.Ore == null ? 0 : 1),
            _ => (lie.At[h], lie.Far[h], 1)
        };
    }

    // ---- the day ----

    void Work(Family f)
    {
        var s = Places[f.Place]; var m = s.Market; double eats = Eats(f), days = Larder(f) / eats; bool winter = Season == 3;
        Array.Clear(f.Uses); f.Took = 0; f.Went = null; f.CameBy = null;
        int adults = Adults(f), foraging = 0, building = 0; bool fuel = f.Stock[(int)Ware.Log] < (winter ? 2.5 : 1) && f.Cold > 0.15;
        bool roofless = !Roofed(f);
        foreach (int id in f.Members.ToArray())
        {
            var p = Souls[id]; p.Doing = Doing.Rest; p.Acting = Job.None; p.AtHome = true; p.At = default;
            if (_booths.Count > 0 && _booths.Exists(b => b.Clerk == id && b.Stands)) { p.Doing = Doing.Work; p.Acting = Job.Grocer; continue; }
            if (f.Trip?.Who == id) { p.Doing = Doing.Travel; p.AtHome = false; continue; }
            if (!p.Grown(Day) || p.Sick || p.Years(Day) > 72) continue;
            if (Day >= p.ThinkDay) Reconsider(p, f, s);
            if ((days < 1.2 || days < 4 && f.Short > 0.2) && foraging < Math.Max(1, adults - (days < 1.2 ? 0 : 1))) { foraging++; Forage(p, f, s); continue; }
            if (fuel) { fuel = false; if (Fell(p, f, s, 5)) continue; }
            // A roof matters more than anything that is not food or fire. One of them keeps earning if there are two.
            if (roofless && (adults == 1 ? (Day + id) % 3 != 0 : building < adults - 1 || p.Calling == Job.None) && Raise(p, f, s)) { building++; continue; }
            if (Toil(p, f, s, p.Calling) || p.Spare != p.Calling && Toil(p, f, s, p.Spare)) continue;
            if (!roofless && building == 0 && f.Home is { Complete: false } && Raise(p, f, s)) { building++; continue; }
            if (f.Stock[(int)Ware.Log] < 12 && Fell(p, f, s, 6)) continue;
            if (s.Project is { } common) { common.Days = Math.Min(common.NeedDays, common.Days + 0.6); common.Version++; p.Doing = Doing.Boon; p.AtHome = false; p.At = common.Place.At; if (common.Planks < common.NeedPlanks && f.Stock[(int)Ware.Log] > (common.Plan == "wall" ? 3 : 6)) { f.Stock[(int)Ware.Log] -= 2; common.Planks += 4; } }
        }
    }

    double Hand(Soul p, Family f, Job job, bool tooled) => p.SkillAt(job) * Math.Clamp(p.Health, 0.2, 1) * (0.85 + 0.3 * p.Nature.Diligent) * (!tooled || f.Stock[(int)Ware.Tool] >= 0.05 ? 1 : 0.6);
    static void Learn(Soul p, Job job) { float s = (float)p.SkillAt(job); p.Skills[job] = s + 0.0035f * Math.Max(0, 1.4f - s); }
    static bool Tooled(Livelihood c) => c.Site != Haunt.Home || c.Job is Job.Smith or Job.Sawyer or Job.Joiner;

    void Forage(Soul p, Family f, Settlement s)
    {
        double plenty = Math.Min(1, s.Lie.Foragers * 3 / Math.Max(1, s.People / 6.0)) * (Season == 3 ? 0.5 : 1);
        bool fish = s.Lie.Far[(int)Haunt.Water] < 900 && (Day + p.Id) % 2 == 0 || s.Lie.WoodCell < 0;
        f.Stock[(int)(fish ? Ware.Fish : Ware.Greens)] += (float)((fish ? 3.2 : 4.0) * plenty * Math.Clamp(p.Health, 0.3, 1));
        p.Doing = Doing.Forage; p.Acting = fish ? Job.Fisher : Job.Forager; p.AtHome = false; p.At = Near(s.Lie.At[(int)(fish ? Haunt.Water : Haunt.Woods)], 90, p.Seed + Day);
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
        double far = s.Lie.Far[(int)Haunt.Woods], got = Land.Fell(c, most * Hand(p, f, Job.Woodcutter, true) * Tired(far, 5));
        f.Stock[(int)Ware.Log] += (float)got; s.Market.MadeToday[(int)Ware.Log] += got; WearTool(f);
        p.Doing = Doing.CutWood; p.Acting = Job.Woodcutter; p.AtHome = false; p.At = Near(Land.Middle(c), 14, p.Seed + Day); Learn(p, Job.Woodcutter);
        return got > 0.2;
    }
    static void WearTool(Family f) => f.Stock[(int)Ware.Tool] = Math.Max(0, f.Stock[(int)Ware.Tool] - 0.011f);

    bool Toil(Soul p, Family f, Settlement s, Job job)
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
        foreach (var (w, n) in c.Takes) f.Uses[(int)w] += (float)n;
        if (job == Job.Farmer) return Farm(p, f, s);
        if (job == Job.Merchant) return Peddle(p, f, s);
        if (job == Job.Grocer) { p.Doing = Doing.Work; p.Acting = job; p.At = HomeOf(f); Learn(p, job); return true; }
        var first = c.Makes[0]; bool service = Callings.Service(first.W);
        if (!service && f.Stock[(int)first.W] > first.N * 6) return false;          // the shelves are full
        var (at, far, plenty) = PlaceFor(s, f, c, m.Hands[(int)job]);
        if (far > 6000) return false;
        double done = Hand(p, f, job, Tooled(c)) * plenty * Tired(far, c.Loads);
        if (job == Job.Miller && !Mill(f)) done *= 0.25;        // by hand, between two stones
        if (job == Job.Sawyer && Works.Any(w => w.Owner == f.Id && w.Plan == "sawmill" && w.Done)) done *= 1.5;
        foreach (var (w, n) in c.Takes) done = Math.Min(done, f.Stock[(int)w] / n);
        if (done < 0.1) return false;
        if (job == Job.Woodcutter) return Fell(p, f, s, first.N);
        if (job == Job.Miner) { double dug = Math.Min(done * first.N, s.Lie.Ore!.Left); s.Lie.Ore.Left -= dug; if (s.Lie.Ore.Left <= 0) { Tell("mine", $"The mine by {s.Name} is worked out."); Survey(s); } }
        if (!service) foreach (var (w, n) in c.Takes) f.Stock[(int)w] -= (float)(n * done);
        foreach (var (w, n) in c.Makes) { f.Stock[(int)w] += (float)(n * done); m.MadeToday[(int)w] += n * done; }
        if (Tooled(c)) WearTool(f);
        p.Doing = Doing.Work; p.Acting = job; p.AtHome = far < 1; Learn(p, job);
        p.At = far < 1 ? at : c.Site == Haunt.Garden ? Near(HomeOf(f), 12, p.Id) : Near(at, c.Site == Haunt.Pasture ? 120 : c.Site == Haunt.Woods ? 60 : 16, p.Seed + Day / 3);
        return true;
    }
    bool Mill(Family f) => Works.Any(w => w.Owner == f.Id && w.Plan == "windmill" && w.Done);

    // ---- the fields ----

    const int FieldsEach = 3;
    bool Farm(Soul p, Family f, Settlement s)
    {
        int farmers = f.Members.Count(i => Souls[i].Calling == Job.Farmer); double done = Hand(p, f, Job.Farmer, true); Croft? on = null;
        if (Season == 0)
        {
            foreach (var x in f.Fields) if (x.Sown < 1) { on = x; break; }
            if (on == null && f.Fields.Count < FieldsEach * farmers && DayOfYear < 26 && Clear(f, s) is { } fresh) { on = fresh; done *= 0.3; }
            if (on == null) return false;
            on.Sown = Math.Min(1, on.Sown + done * Tired(Map.Distance(on.At, s.Centre), 1) / Croft.SowDays);
        }
        else if (Season == 1)
        {
            // Weeding and scaring crows: a few days for each.
            foreach (var x in f.Fields) if (x.Sown > 0 && x.Tended < DayOfYear * 0.1 - 2.9 && x.Tended < 3) { on = x; break; }
            if (on == null) return false;
            on.Tended += done;
        }
        else if (Season == 2)
        {
            foreach (var x in f.Fields) if (x.Sown > 0 && x.Reaped < 1) { on = x; break; }
            if (on == null) return false;
            double part = Math.Min(1 - on.Reaped, done * Tired(Map.Distance(on.At, s.Centre), 1.5) / Croft.ReapDays), grain = part * YieldOf(on);
            on.Reaped += part; f.Stock[(int)Ware.Grain] += (float)grain; s.Market.MadeToday[(int)Ware.Grain] += grain;
        }
        else return false;
        WearTool(f); Learn(p, Job.Farmer);
        p.Doing = Doing.Work; p.Acting = Job.Farmer; p.AtHome = false; p.At = Near(on.At, 11, p.Id + Day);
        return true;
    }
    double YieldOf(Croft x) => Croft.Yields * x.Soil * x.Care * Math.Clamp(Weather + 0.25 * (Own((int)(x.At.X / 1500), (int)(x.At.Y / 1500), Year) - 0.5), 0.4, 1.4);

    readonly Dictionary<(int, int), List<Croft>> _fieldsBy = new();
    static (int, int) Acre(Point p) => ((int)Math.Floor(p.X / 64), (int)Math.Floor(p.Y / 64));
    IEnumerable<Croft> FieldsNear(Point p) { var (x, y) = Acre(p); for (int i = x - 1; i <= x + 1; i++) for (int k = y - 1; k <= y + 1; k++) if (_fieldsBy.TryGetValue((i, k), out var here)) foreach (var q in here) yield return q; }

    /// <summary>Somebody takes new ground under the plough: the best soil they can find without too long a walk, by preference beside a field already there.</summary>
    Croft? Clear(Family f, Settlement s)
    {
        Croft? best = null; double most = double.MinValue;
        for (int i = 0; i < 70; i++)
        {
            Point at; double facing;
            var by = f.Fields.Count > 0 && i % 2 == 0 ? f.Fields[_rng.Next(f.Fields.Count)] : Fields.Count > 0 && i % 4 == 1 ? Fields[Fields.Count - 1 - _rng.Next(Math.Min(Fields.Count, 60))] : null;
            if (by != null && Map.Distance(by.At, s.Centre) < 3000)
            {
                bool side = _rng.Chance(0.5); double d = ((side ? Croft.Wide : Croft.Deep) + 2 + 3 * _rng.Unit()) * (_rng.Chance(0.5) ? 1 : -1), along = by.Facing + (side ? Math.PI / 2 : 0);
                at = new(by.At.X + d * Math.Cos(along), by.At.Y + d * Math.Sin(along)); facing = by.Facing + (_rng.Unit() - 0.5) * 0.16;
            }
            else { double r = s.Streets.Reach + 40 + 900 * _rng.Unit() * _rng.Unit() * (1 + i / 20), a = 2 * Math.PI * _rng.Unit(); at = new(s.Centre.X + r * Math.Cos(a), s.Centre.Y + r * Math.Sin(a)); facing = 2 * Math.PI * _rng.Unit(); }
            double far = Map.Distance(at, s.Centre); if (far < s.Streets.Reach + 24) continue;
            double soil = 0, trees = 0; bool good = true;
            for (int k = 0; k < 9 && good; k++)
            {
                double u = (k % 3 - 1) * Croft.Wide / 2, v = (k / 3 - 1) * Croft.Deep / 2; var q = Corner(at, facing, u, v); int c = Land.At(q);
                if (c < 0 || Land.Kind[c] is Terrain.Sea or Terrain.River or Terrain.Brook or Terrain.Rock) { good = false; break; }
                soil += Land.Soil[c] / 255.0 / 9; trees += Land.Trees[c] / 255.0 / 9;
            }
            if (!good || soil < 0.25) continue;
            foreach (var q in FieldsNear(at)) if (Overlaps(at, facing, q)) { good = false; break; }
            if (!good || Places.Any(o => o != s && o.Living && Map.Distance(o.Centre, at) < o.Streets.Reach + 30)) continue;
            double worth = soil * 1100 - far - trees * 420; if (worth > most) { most = worth; best = new Croft { At = at, Facing = facing, Family = f.Id, Soil = 0.3 + soil }; }
        }
        s.Lie.FarField = best == null ? 3000 : 0.8 * s.Lie.FarField + 0.2 * Map.Distance(best.At, s.Centre);
        if (best == null) return null;
        for (int k = 0; k < 9; k++) { int c = Land.At(Corner(best.At, best.Facing, (k % 3 - 1) * 12, (k / 3 - 1) * 9)); if (Land.Trees[c] > 0) f.Stock[(int)Ware.Log] += (float)Math.Min(4, Land.Fell(c, 40)); }
        Fields.Add(best); f.Fields.Add(best);
        if (!_fieldsBy.TryGetValue(Acre(best.At), out var list)) _fieldsBy[Acre(best.At)] = list = new(); list.Add(best);
        return best;
    }
    static Point Corner(Point at, double facing, double across, double ahead) => new(at.X + ahead * Math.Cos(facing) - across * Math.Sin(facing), at.Y + ahead * Math.Sin(facing) + across * Math.Cos(facing));
    static bool Overlaps(Point at, double facing, Croft q)
    {
        for (int turn = 0; turn < 2; turn++)
        {
            var (a, fa, b, fb) = turn == 0 ? (at, facing, q.At, q.Facing) : (q.At, q.Facing, at, facing);
            double u0 = 1e9, u1 = -1e9, v0 = 1e9, v1 = -1e9;
            for (int k = 0; k < 4; k++)
            {
                var c = Corner(b, fb, (k % 2 - 0.5) * Croft.Wide, (k / 2 - 0.5) * Croft.Deep); double dx = c.X - a.X, dy = c.Y - a.Y, v = dx * Math.Cos(fa) + dy * Math.Sin(fa), u = dy * Math.Cos(fa) - dx * Math.Sin(fa);
                u0 = Math.Min(u0, u); u1 = Math.Max(u1, u); v0 = Math.Min(v0, v); v1 = Math.Max(v1, v);
            }
            if (u0 > Croft.Wide / 2 || u1 < -Croft.Wide / 2 || v0 > Croft.Deep / 2 || v1 < -Croft.Deep / 2) return false;
        }
        return true;
    }
    void GiveUp(Croft x) { Fields.Remove(x); if (x.Family >= 0) Families[x.Family].Fields.Remove(x); if (_fieldsBy.TryGetValue(Acre(x.At), out var list)) list.Remove(x); }

    // ---- a roof ----

    /// <summary>A day spent on the family's own house: finding the ground, felling, hewing or putting up. False if there is nothing to do for it.</summary>
    bool Raise(Soul p, Family f, Settlement s)
    {
        if (f.Home == null && !BeginHome(f, s)) return false;
        var h = f.Home!; if (h.Complete) return false;
        double rate = Math.Max(0.45, p.SkillAt(Job.Builder)) * Math.Clamp(p.Health, 0.3, 1);
        TakePlanks(f, 60); p.AtHome = false; p.At = h.Pitch.On(3 * (Own(p.Id, Day, 4) - 0.5), Pitch.Front + 1); p.Doing = Doing.Build; p.Acting = Job.Builder;
        if (h.Planks > 0 && h.Build(rate, Roofed(f)) > 0.15) { Learn(p, Job.Builder); WearTool(f); return true; }
        int logs = (int)Math.Min(5, f.Stock[(int)Ware.Log] - 1);
        if (logs >= 2) { f.Stock[(int)Ware.Log] -= logs; h.Planks += logs * Labour.PlanksPerLog; WearTool(f); return true; }     // hewn on the plot
        return Fell(p, f, s, 7);
    }
    static void TakePlanks(Family f, int most)
    {
        int n = Math.Min(f.Home!.PlanksWanted(most / Carpentry.PlanksPerDay) , (int)f.Stock[(int)Ware.Plank]);
        if (n > 0) { f.Stock[(int)Ware.Plank] -= n; f.Home.Planks += n; }
    }

    Needs NeedsOf(Family f)
    {
        var head = Head(f)!; int adults = Adults(f);
        long purse = (long)(Math.Max(0, f.Coins - 2000) * 0.8) + 9000 + 4500 * Math.Min(3, adults);      // coin, and what their own hands are worth
        return new Needs(head.Seed, f.Members.Count, f.Members.Select(i => Souls[i].Calling).FirstOrDefault(j => Callings.Of(j)?.Bench != null), purse);
    }

    /// <summary>The family finds itself a house that stands empty, or ground for one of its own.</summary>
    bool BeginHome(Family f, Settlement s)
    {
        if (Day < f.HouseThink) return false;
        f.HouseThink = Day + 4;
        if (s.Vacant.Count > 0)
        {
            var old = s.Vacant.OrderBy(h => Math.Abs(h.Design.Beds * 2 - f.Members.Count)).First(); long price = Math.Min(f.Coins / 2, (long)(Architect.Cost(old.Design) * 0.25));
            s.Vacant.Remove(old); f.Coins -= price; s.Treasury += price; f.Home = old; old.Household = f.Id; f.LodgesWith = -1; return true;
        }
        var needs = NeedsOf(f); var known = new List<Point>();
        foreach (int i in f.Members) foreach (int parent in new[] { Souls[i].Mother, Souls[i].Father }) if (parent >= 0 && Souls[parent] is { Alive: true } q && q.Family != f.Id && Families[q.Family].Place == s.Id && Families[q.Family].Home is { } their) known.Add(their.Pitch.Place.At);
        var head = Head(f)!; Point? work = Callings.Of(head.Calling) is { Site: not (Haunt.Home or Haunt.Round or Haunt.Garden or Haunt.Fields) } c && s.Lie.Far[(int)c.Site] < 3000 ? s.Lie.At[(int)c.Site] : f.Fields.Count > 0 ? f.Fields[0].At : null;
        bool trade = needs.Trade != Job.None;
        if (s.Streets.Look(ref _rng, head.Nature, known, work, Architect.FrontFor(needs), 2 + _rng.Next(3), trade) is not { } pitch) return false;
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
        foreach (var x in FieldsNear(pitch.Middle).Where(x => Map.Distance(x.At, pitch.Middle) < pitch.Reach + 16).ToList())
        {
            long pay = Math.Min(s.Treasury, 600); s.Treasury -= pay; if (x.Family >= 0) Families[x.Family].Coins += pay; GiveUp(x);
        }
    }
}
