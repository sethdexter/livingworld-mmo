namespace LivingWorld.Sim;

/// <summary>
/// Life off work, hour by hour: the fire a household cooks at and eats by, what somebody does with a day nobody pays them for, and where the
/// evening takes them. Nothing here is a timetable. Each person has their own hours and leanings (<see cref="Nature"/>), their household has wood
/// or has none, a house or a tent, kin in the village or not, and what they do follows from those and from what the others are doing.
/// Nothing here changes the land's own business: it only says where people are while that is done.
/// </summary>
public sealed partial class RealmFrames
{
    /// <summary>A household's fireside for one day: the hearth of its house, or a fire by its tent.</summary>
    sealed class Hearthside
    {
        public Point Home, Fire; public double Facing; public int House = -1, Family, Cook = -1;
        /// <summary>Out: they sit out of doors, by a tent (in winter only if there is a fire to sit by). Wood: there is something to burn. NoonAtHome: whoever cooks is about the house at midday.</summary>
        public bool Out, Wood, NoonAtHome, Winter, Minded;
        public double Up, Morning, Noon, Supper, Last;
        public readonly List<int> Seats = new();
    }
    /// <summary>A fire somebody lit on open ground in the village of an evening, and who has come to sit by it.</summary>
    sealed class Green { public int Place, By, Family; public Point At; public double Lit, Until; public readonly List<int> Seats = new(); }

    readonly Dictionary<int, Hearthside> _hearths = new(); readonly List<Green> _greens = new();
    readonly Dictionary<(int Place, int N), Point> _greenAt = new();
    /// <summary>How many logs a household has before one of them will burn some on the green for company, and how keen the keenest must be.</summary>
    const double SpareLogs = 6, LightsAt = 0.95;
    const int ByAGreen = 23, ByATent = 7;

    static (double Wake, double Quits) Hours(Soul p, int day, bool winter)
    {
        double R(int n) => World.Own(p.Seed, day, 80 + n); var who = p.Nature;
        return (5 + 2.6 * (1 - who.Early) + 0.7 * R(1) + (winter ? 0.7 : 0), 15.2 + 2.6 * who.Diligent + 0.8 * R(2) - (winter ? 0.8 : 0));
    }
    /// <summary>When somebody goes to bed: late risers late, children early, and everybody earlier in the dark of the year.</summary>
    static double BedOf(Soul p, int day, bool winter) => 20.4 + 1.9 * (1 - p.Nature.Early) + 0.6 * World.Own(p.Seed, day, 138) - (winter ? 0.6 : 0) - (p.Years(day) < 12 ? 1.2 : 0);
    bool Away(Family f, int id) => Realm.Away(Realm.Souls[id]) || Realm.OnHire(id) || f.Went?.Who == id || f.Trip?.Who == id;

    /// <summary>The household's fireside today: where it is, whether there is wood, who cooks, and when they eat.</summary>
    Hearthside Hearth(Family f, int day)
    {
        if (_hearths.TryGetValue(f.Id, out var h)) return h;
        var r = Realm; var s = r.Places[f.Place]; bool winter = day % World.DaysPerYear >= 90; var roof = f; for (int i = 0; i < 6 && !Realm.Roofed(roof) && roof.LodgesWith >= 0 && !r.Families[roof.LodgesWith].Gone; i++) roof = r.Families[roof.LodgesWith];
        bool wood = f.Stock[(int)Ware.Log] >= 1 || roof.Stock[(int)Ware.Log] >= 1; h = new Hearthside { Home = r.HomeOf(f), Family = f.Id, Out = !Realm.Roofed(roof) && (wood || !winter) && !r.Pours(r.HomeOf(f), day, 7) && !r.Pours(r.HomeOf(f), day, 12) && !r.Pours(r.HomeOf(f), day, 19), Wood = wood, House = Realm.Roofed(roof) ? roof.Home!.Id : -1, Winter = winter };
        h.Fire = h.Home; h.Facing = f.Tent.Facing;
        if (h.Out)
            for (int k = 0; k < 8; k++)
            {
                // Before the tent's mouth if the ground is free, else to one side or the other.
                double a = f.Tent.Facing + (k + 1) / 2 * (k % 2 == 0 ? 1 : -1) * Math.PI / 4; var q = new Point(h.Home.X + 3.2 * Math.Cos(a), h.Home.Y + 3.2 * Math.Sin(a));
                if (!r.Land.Wet(q) && s.Streets.Open(q)) { h.Fire = q; h.Facing = a; break; }
            }
        // Whoever has least to do out of the house cooks, and mostly it is the same one from week to week.
        double best = double.MaxValue, late = 0; bool works = false;
        foreach (int id in f.Members)
        {
            var p = r.Souls[id]; if (!p.Alive || p.Sick || Away(f, id) || p.Doing == Doing.Travel) continue; int age = p.Years(day); var (wake, quits) = Hours(p, day, winter);
            if (age >= 5) h.Last = Math.Max(h.Last, BedOf(p, day, winter)); if (age >= 8 && (age < 14 || p.Doing == Doing.Rest || p.AtHome)) h.Minded = true;
            if (age >= 14 && p.Doing != Doing.Rest && !p.AtHome) { works = true; late = Math.Max(late, quits + Math.Min(0.6, Map.Distance(p.At, h.Home) / Map.WalkMetresPerHour)); }
            if (age < 12 || p.Acting == Job.Guard && p.Doing == Doing.Work) continue;
            double score = (p.Doing == Doing.Rest ? 0 : p.AtHome ? 0.6 : 2) + (age < 16 ? 0.7 : 0) + (p.Woman ? 0 : 0.5) + 0.8 * World.Own(p.Seed, day / 9, 91);
            if (score < best) { best = score; h.Cook = id; h.Up = wake; h.NoonAtHome = p.Doing == Doing.Rest || p.AtHome; }
        }
        if (h.Cook < 0) h.Up = 6.5; h.Morning = h.Up + 0.45; h.Noon = 11.8 + 0.8 * World.Own(f.Id, day, 92);
        h.Supper = Math.Clamp(works ? late + 0.3 : 17.6 + 0.8 * World.Own(f.Id, day, 93), 16.8, 19.6) - (winter ? 0.8 : 0); if (h.Last <= 0) h.Last = h.Supper + 1.5;
        return _hearths[f.Id] = h;
    }

    /// <summary>Somebody's place by a household's fire: indoors it is the house, out of doors a place in the ring round it, their own for the day.</summary>
    Point Seat(Hearthside h, int id)
    {
        if (!h.Out) return h.Home; int k = h.Seats.IndexOf(id); if (k < 0) { k = h.Seats.Count; h.Seats.Add(id); }
        // The side toward the tent is left open: that is where they go in and out.
        int ring = k < ByATent ? 0 : 1, n = ring == 0 ? ByATent : 11, i = ring == 0 ? k : (k - ByATent) % n; double rad = ring == 0 ? 1.6 : 2.7, a = h.Facing + (ring == 0 ? 0 : 0.3) + (i + 1 - (n + 1) / 2.0) * (1.75 * Math.PI / n);
        return new(h.Fire.X + rad * Math.Cos(a), h.Fire.Y + rad * Math.Sin(a));
    }
    /// <summary>Where whoever cooks stands: at the fire, on the side the tent is.</summary>
    static Point CookAt(Hearthside h) => !h.Out ? h.Home : new(h.Fire.X - 1.05 * Math.Cos(h.Facing), h.Fire.Y - 1.05 * Math.Sin(h.Facing));

    /// <summary>A place on the step before a house's door, a little to one side for each who sits there, and what they look out on.</summary>
    (Point At, Point Faces)? Doorstep(Family f, int id)
    {
        var roof = f; for (int i = 0; i < 6 && !Realm.Roofed(roof) && roof.LodgesWith >= 0 && !Realm.Families[roof.LodgesWith].Gone; i++) roof = Realm.Families[roof.LodgesWith];
        if (!Realm.Roofed(roof)) return null; var pitch = roof.Home!.Pitch; Point door = pitch.Door, mid = pitch.Place.At; double dx = door.X - mid.X, dy = door.Y - mid.Y, n = Math.Sqrt(dx * dx + dy * dy); if (n < 0.5) return null; dx /= n; dy /= n;
        int k = Math.Max(0, f.Members.IndexOf(id)); double side = (k % 2 == 0 ? 1 : -1) * (0.9 + 0.9 * (k / 2));
        var at = new Point(door.X - dy * side - dx * 0.5, door.Y + dx * side - dy * 0.5); return (at, new(at.X + dx * 4, at.Y + dy * 4));
    }

    /// <summary>Whom somebody calls on: kin in the village first (parents, children, brothers and sisters), else one of the three households nearest their door, always the same one.</summary>
    readonly Dictionary<long, List<int>> _company = new(); bool _meets;
    const long AtGreen = 1L << 32, AtWell = 2L << 32, AtInn = 3L << 32, AtHearth = 4L << 32;
    /// <summary>They come to where others are: whoever sits nearest, the last few to have come, is whose company they have had today.</summary>
    void Company(long spot, Soul p)
    {
        if (!_meets) return; if (!_company.TryGetValue(spot, out var there)) _company[spot] = there = new();
        for (int i = Math.Max(0, there.Count - 6); i < there.Count; i++) Realm.Together(p, Realm.Souls[there[i]]); there.Add(p.Id);
    }
    /// <summary>A call on a household is an evening with those of it who are grown, and with whoever else called.</summary>
    void CallsOn(Family host, Soul p, bool takenIn = false) { if (!_meets) return; if (takenIn && Realm.Head(host) is { } gave) Realm.Moves(p, gave.Id, 0.05);      // a place by their fire when one had none
        int n = 0; foreach (int m in host.Members) if (Realm.Souls[m] is { Alive: true } q && q.Years(Realm.Day) >= 14 && n++ < 4) Realm.Together(p, q); Company(AtHearth + host.Id, p); }

    Family? Calls(Family f, Soul p, Settlement s, out bool kin)
    {
        var r = Realm; kin = false; Family? own = null; double near = double.MaxValue; var home = r.HomeOf(f); var close = new List<(double Far, Family F)>();
        foreach (int i in s.Families)
        {
            var o = r.Families[i]; if (o.Gone || o == f || o.Members.Count == 0) continue;
            foreach (int m in o.Members) { var q = r.Souls[m]; if (m == p.Mother || m == p.Father || q.Mother == p.Id || q.Father == p.Id || p.Mother >= 0 && q.Mother == p.Mother) { double pick = World.Own(p.Seed, o.Id, 139); if (pick < near) { near = pick; own = o; } break; } }
            close.Add((Map.Distance(home, r.HomeOf(o)), o));
        }
        if (own != null) { kin = true; return own; }
        // After kin a friend, wherever in the village they live; and nobody calls on a house where somebody will not speak to them.
        if (r.BestFriend(p, s.Id) is { } friend) return r.Families[friend.Family];
        close.RemoveAll(c => c.F.Members.Exists(m => r.FeelingAbout(p, m) < -Realm.Friend));
        if (close.Count == 0) return null; close.Sort((a, b) => a.Far.CompareTo(b.Far)); return close[(int)(World.Own(p.Seed, 0, 140) * Math.Min(3, close.Count))].F;
    }

    /// <summary>Open ground near the well for a fire, the same from evening to evening while nothing is built on it.</summary>
    Point? GreenAt(Settlement s, int n)
    {
        var r = Realm; bool Free(Point q) { if (r.Land.Wet(q) || !s.Streets.Open(q) || Map.Distance(q, s.Centre) < 7) return false; for (int k = 0; k < 8; k++) { var e = new Point(q.X + 3.2 * Math.Cos(k * Math.PI / 4), q.Y + 3.2 * Math.Sin(k * Math.PI / 4)); if (r.Land.Wet(e) || !s.Streets.Open(e)) return false; } foreach (var (key, at) in _greenAt) if (key.Place == s.Id && key.N != n && Map.Distance(at, q) < 9) return false; return true; }
        if (_greenAt.TryGetValue((s.Id, n), out var had) && Free(had)) return had;
        for (int i = 0; i < 40; i++) { double a = 2 * Math.PI * World.Own(s.Id * 13 + n, i, 141), d = 9 + 24 * World.Own(s.Id * 13 + n, i, 142); var q = new Point(Math.Round(s.Centre.X + d * Math.Cos(a)), Math.Round(s.Centre.Y + d * Math.Sin(a))); if (Free(q)) return _greenAt[(s.Id, n)] = q; }
        _greenAt.Remove((s.Id, n)); return null;
    }
    Point Seat(Green g, int id)
    {
        int k = g.Seats.IndexOf(id); if (k < 0) { k = g.Seats.Count; g.Seats.Add(id); }
        int ring = k < 9 ? 0 : 1, n = ring == 0 ? 9 : 14, i = ring == 0 ? k : (k - 9) % n; double rad = ring == 0 ? 1.7 : 2.8, a = g.Place * 0.7 + (ring == 0 ? 0 : 0.22) + i * 2 * Math.PI / n * (ring == 0 ? 4 : 5);      // not side by side as they come: whoever comes next sits across
        return new(g.At.X + rad * Math.Cos(a), g.At.Y + rad * Math.Sin(a));
    }

    /// <summary>
    /// Before anybody's day is laid out: in each village, whoever most wants company this evening and has wood to spare means to light a fire
    /// on the green. Whether anybody joins them is each one's own affair, when their evening comes.
    /// </summary>
    void Evenings(int day)
    {
        var r = Realm; _hearths.Clear(); _greens.Clear(); bool winter = day % World.DaysPerYear >= 90;
        foreach (var s in r.Places)
        {
            if (!s.Living || r.Pours(s.Centre, day, 18) || r.Pours(s.Centre, day, 20)) continue; bool feast = day % 7 == Realm.MarketDay(s.Market); var keen = new List<(double Keen, Soul P, Family F)>();
            foreach (int i in s.Families)
            {
                var f = r.Families[i]; if (f.Gone || f.Stock[(int)Ware.Log] < SpareLogs) continue;
                foreach (int id in f.Members) { var p = r.Souls[id]; if (!p.Alive || p.Sick || p.Years(day) < 16 || Away(f, id) || p.Doing == Doing.Travel || p.Acting == Job.Guard && p.Doing == Doing.Work) continue; keen.Add((p.Nature.Sociable + 0.5 * World.Own(p.Seed, day, 143) + (feast ? 0.2 : 0) - (winter ? 0.3 : 0), p, f)); }
            }
            int fires = Math.Min(3, 1 + s.People / 60);
            foreach (var (k, p, f) in keen.OrderByDescending(x => x.Keen).ThenBy(x => x.P.Id))
            {
                int n = _greens.Count(g => g.Place == s.Id); if (k < LightsAt || n >= fires) break; if (_greens.Exists(g => g.Family == f.Id)) continue; if (GreenAt(s, n) is not { } at) break;
                var h = Hearth(f, day); var (_, quits) = Hours(p, day, winter); double free = Math.Max(h.Supper, p.Doing != Doing.Rest && !p.AtHome ? quits + 0.3 : 0) + 0.7, lit = Math.Max((winter ? 16.6 : 17.6) + 1.2 * World.Own(p.Seed, day, 144), free) + Map.Distance(h.Home, at) / Map.WalkMetresPerHour;
                _greens.Add(new Green { Place = s.Id, By = p.Id, Family = f.Id, At = at, Lit = lit, Until = lit });
            }
        }
    }

    /// <summary>
    /// When a storm breaks over a place whoever is out of doors there runs home, and goes back to what they were at when it has passed.
    /// Those on the road and those who stand watch stay where they are.
    /// </summary>
    void Shelter(Family f, int day)
    {
        var r = Realm; var home = r.HomeOf(f); if (r.StormOn(home, day) is not { } storm) return;
        foreach (int id in f.Members)
        {
            if (!_beings.TryGetValue(id, out var b) || r.Away(r.Souls[id]) || r.Souls[id].Acting == Job.Guard || b.Going != null || b.Day.Any(e => e.Path != null || e.Cart)) continue;
            var all = b.Day.ToList(); var last = all.LastOrDefault(e => e.Leaves < storm.From); if (last is null or { Inside: true } && !all.Exists(e => e.Leaves >= storm.From && e.Leaves < storm.Until && !e.Inside)) continue;
            var wet = all.Where(e => e.Leaves >= storm.From && e.Leaves < storm.Until).ToList(); var after = wet.LastOrDefault() ?? last; b.Day.Clear();
            foreach (var e in all) if (e.Leaves < storm.From) b.Day.Enqueue(e);
            b.Day.Enqueue(new Errand { Leaves = storm.From, To = home, Inside = true, Says = "Runs home out of the storm" });
            b.Day.Enqueue(new Errand { Leaves = storm.Until, To = after.To, Inside = after.Inside, Works = after.Works, Faces = after.Faces, Says = after.Says, Pose = after.Pose });
            foreach (var e in all) if (e.Leaves >= storm.Until) b.Day.Enqueue(e);
        }
    }

    /// <summary>What somebody last set out to do, in a few words; empty for whoever has done nothing yet that is worth telling.</summary>
    public string Busy(int id) => _beings.TryGetValue(id, out var b) ? b.Says ?? "" : "";

    /// <summary>Crafts that are worked at a fire or a counter, and so stay within doors whatever the weather.</summary>
    static bool ByTheHearth(Job j) => j is Job.Baker or Job.Smith or Job.Brewer or Job.Chandler or Job.Potter or Job.Innkeeper or Job.Healer or Job.Scribe or Job.Priest or Job.Merchant or Job.Grocer or Job.Miller;

    /// <summary>Where a child goes to play: where the other children of the village are, a few places that change from day to day; those who live out of the way play near home.</summary>
    Point Playground(Settlement s, Soul p, Point home, int day, int game)
    {
        double R(int n) => World.Own(p.Seed, day, 80 + n);
        if (Map.Distance(home, s.Centre) > 140) return Out(s, home, 12 + 40 * p.Nature.Restless, p.Seed + day * 5 + game);
        int k = (int)(R(110 + game) * (1 + Math.Min(3, s.People / 40))); var spot = Out(s, s.Centre, 16 + 14 * k, s.Id * 131 + day * 7 + k); 
        // Each has ground of their own there: the middle of it is nobody's, or all who found their own place taken would stand on it.
        for (int i = 0; i < 12; i++) { var to = Map.About(spot, 4.5, p.Seed + game + i * 977); if (!Realm.Land.Wet(to) && s.Streets.Open(to) && !s.Streets.OnPlot(to, 0.4) && Map.Distance(to, spot) > 0.8) return to; }
        return Map.About(spot, 1.5, p.Seed + game);
    }

    /// <summary>
    /// The smallest have no errands. They sleep long, are at the fire when the others eat, and whoever can walk is about the door for a while
    /// when somebody of the house is near enough to mind them.
    /// </summary>
    void Small(Family f, Soul p, Being b, Hearthside h, int id, int age, int day, bool winter)
    {
        double R(int n) => World.Own(p.Seed, day, 80 + n); double at = 0, wake = 6 + 1.5 * R(1) + (winter ? 0.5 : 0), bed = 18.4 + 1.2 * R(2) - (winter ? 0.8 : 0); bool walks = age >= 2; var seat = walks ? Seat(h, id) : h.Home; bool outside = walks && h.Out;
        // Within doors a child that walks plays on the floor, and one that does not lies in the bed.
        var indoors = walks ? Pose.Plays : Pose.Sleeps;
        Put(b, ref at, wake, seat, !outside, "", faces: h.Fire, pose: outside ? Pose.Sits : indoors);
        if (walks && h.Minded && (!winter || R(3) < 0.3))
        {
            var step = Doorstep(f, id); var s = Realm.Places[f.Place]; int spells = 2 + (int)(R(4) * 3);
            for (int k = 0; k < spells && at < bed - 1.5; k++)
            {
                var mid = h.Out ? h.Fire : step is { } d ? new Point((d.At.X + d.Faces.X) / 2, (d.At.Y + d.Faces.Y) / 2) : h.Home; var to = Map.About(mid, 2.4, p.Seed + day * 3 + k); if (Realm.Land.Wet(to) || !s.Streets.Open(to) || Map.Distance(to, h.Fire) < 1.3 && h.Out) to = step?.At ?? seat;
                Put(b, ref at, at + 0.3 + 1.4 * R(5 + k), to, false, h.Out ? "Plays by the tent" : "Plays by the door", pose: Pose.Plays); at += 0.6 + 1.6 * R(11 + k);
                Put(b, ref at, at, seat, !outside, "", faces: h.Fire, pose: outside ? Pose.Sits : indoors);
            }
        }
        Put(b, ref at, Math.Max(at, bed), h.Home, true, "", pose: Pose.Sleeps);
    }

    void Put(Being b, ref double at, double leaves, Point to, bool inside, string says, bool works = false, Point? faces = null, Pose pose = Pose.None)
    { at = Math.Max(at, leaves); b.Day.Enqueue(new Errand { Leaves = at, To = to, Inside = inside, Works = works, Faces = faces, Says = says, Pose = pose }); }

    /// <summary>The day begins at the fire. Whoever cooks is up first and lights it; the others eat when they are up, and nobody waits long for a late cook.</summary>
    void Breakfast(Being b, Hearthside h, int id, double wake, ref double at)
    {
        bool cooks = id == h.Cook; var seat = Seat(h, id);
        if (cooks && h.Wood) Put(b, ref at, wake, CookAt(h), !h.Out, h.Out ? "Lights the fire by the tent and cooks" : "Lights the fire and cooks", faces: h.Fire, pose: Pose.Cooks);
        Put(b, ref at, cooks ? wake + 0.45 : Math.Max(wake + 0.1, Math.Min(h.Morning, wake + 0.6)), seat, !h.Out, h.Wood ? "Eats" : "Eats cold, there being no wood", faces: h.Fire, pose: Pose.Eats);
        at += 0.22 + 0.2 * World.Own(id, (int)(wake * 100), 145); Put(b, ref at, at, seat, !h.Out, "", faces: h.Fire, pose: h.Out ? Pose.Sits : Pose.None);
    }

    /// <summary>In the middle of a day's work: home to eat for whoever works near enough and has somebody cooking there, else what they brought, sitting down where they are.</summary>
    void Midday(Soul p, Being b, Hearthside h, int id, int day, double quits, Point work, Point face, ref double at)
    {
        double R(int n) => World.Own(p.Seed, day, 80 + n); double noon = 11.8 + 0.9 * R(51), walk = Map.Distance(work, h.Home) / Math.Max(500, b.Pace);
        if (at + Math.Min(walk, 1) + 1 > noon || quits < noon + 1.5) return;
        if (p.NapOn == day)
        {
            // They sleep an hour or two of the noon away, and work on until later for it.
            bool abed = p.NapAbed; var lies = abed ? h.Home : Map.About(work, 3, p.Seed + day * 3 + 1);
            Put(b, ref at, noon, abed ? Seat(h, id) : lies, abed && !h.Out, abed ? "Comes home to eat" : "Sits down to eat what they brought", pose: Pose.Eats); at += (abed ? walk : 0) + 0.3;
            Put(b, ref at, at, lies, abed, abed ? "Lies down for an hour or two" : "Sleeps an hour or two by the field", pose: Pose.Sleeps); at += Realm.NapHours;
            Put(b, ref at, at, work, false, "Goes back to work", true, face); if (abed) at += walk;
        }
        else if (walk < 0.2 && h.NoonAtHome)
        {
            Put(b, ref at, noon, Seat(h, id), !h.Out, "Comes home to eat", faces: h.Fire, pose: Pose.Eats); at += walk + 0.3 + 0.2 * R(52); NoonStroll(p, b, day, ref at);
            Put(b, ref at, at, work, false, "Goes back to work", true, face); at += walk;
        }
        else
        {
            Put(b, ref at, noon, Map.About(work, 3, p.Seed + day * 3 + 1), false, "Sits down to eat what they brought", pose: Pose.Eats); at += 0.3 + 0.25 * R(52);
            Put(b, ref at, at, work, false, "", true, face);
        }
    }

    /// <summary>
    /// A day nobody needs them at work: what there is to do about the house, and what they like. The diligent dig and chop, the old sit in
    /// the sun, the sociable stand at the well or call on somebody, the restless walk. At midday they eat at home.
    /// </summary>
    void Chores(Family f, Soul p, Being b, Hearthside h, Settlement s, int id, int age, int day, bool winter, ref bool buys, ref double at)
    {
        var r = Realm; double R(int n) => World.Own(p.Seed, day, 80 + n); var who = p.Nature; var seat = Seat(h, id); bool cooks = id == h.Cook, ate = false, been = false; var step = Doorstep(f, id);
        int turns = 1 + (int)(R(70) * 2.6 * (0.35 + 0.4 * who.Diligent + 0.25 * who.Restless)); bool out_ = false;
        for (int k = 0; k <= turns && at < 16; k++)
        {
            if (!ate && at > h.Noon - 1.3)
            {
                if (cooks && h.Wood) Put(b, ref at, Math.Max(at, h.Noon - 0.5), CookAt(h), !h.Out, "Cooks the midday meal", faces: h.Fire, pose: Pose.Cooks);
                Put(b, ref at, Math.Max(at + (cooks ? 0.3 : 0), h.Noon), seat, !h.Out, "Eats at midday", faces: h.Fire, pose: Pose.Eats); at += 0.3 + 0.2 * R(71); ate = true; out_ = false;
                Put(b, ref at, at, seat, !h.Out, "", faces: h.Fire, pose: h.Out ? Pose.Sits : Pose.None);
            }
            if (k >= turns) break;
            double start = at + 0.2 + 1.2 * R(72 + k);
            // Nobody sits, digs or stands about in the rain: they wait it out at home.
            if (r.Pours(h.Home, day, start)) { if (out_) { Put(b, ref at, at, h.Home, true, "Comes in out of the rain"); out_ = false; } at = start + 0.8; continue; }
            double garden = f.Garden is { Size: >= 4 } && !winter ? 0.3 + who.Diligent : 0, wood = f.Stock[(int)Ware.Log] >= 2 ? 0.3 + (winter ? 0.5 : 0) + 0.4 * who.Diligent : 0, sun = !winter ? (age > 50 ? 1.1 : 0.25) * (1.2 - who.Restless) : 0;
            double well = 0.9 * who.Sociable, call = s.Families.Count > 1 ? 0.5 * who.Sociable : 0, walk = 0.6 * who.Restless * (winter ? 0.4 : 1), market = !been && _stalls.Count > 0 && start < 13.5 ? 0.8 + who.Sociable + who.Careful : 0, x = R(76 + k) * (garden + wood + sun + well + call + walk + market);
            // Whoever does the household's buying goes while the stalls are up; anybody else free looks round them when the mood takes them.
            if (market > 0 && (buys || (x -= market) < 0))
            {
                at = Math.Max(start, 9 + 2 * R(140)); Browses(p, b, buys ? "Goes to buy what the family needs" : "Looks round the stalls", ref at); been = true; buys = false; out_ = true; continue;
            }
            if ((x -= garden) < 0) { Put(b, ref at, start, Map.About(f.Garden!.At, Math.Min(1.6, Math.Sqrt(f.Garden.Size) / 2), p.Seed + day + k), false, "Works in the garden", true, f.Garden.At, Pose.Tends); at += 0.8 + 1.6 * who.Diligent * R(100 + k); }
            else if ((x -= wood) < 0) { var by = h.Out ? new Point(h.Fire.X + 2.6 * Math.Cos(h.Facing + 2.2), h.Fire.Y + 2.6 * Math.Sin(h.Facing + 2.2)) : step is { } d ? new Point(d.At.X + (d.At.X - d.Faces.X) * 0.1 + 1.6 * (d.Faces.Y - d.At.Y) / 4, d.At.Y + (d.At.Y - d.Faces.Y) * 0.1 - 1.6 * (d.Faces.X - d.At.X) / 4) : h.Home; Put(b, ref at, start, by, false, h.Out ? "Chops wood by the tent" : "Chops wood by the door", true); at += 0.4 + 0.8 * R(100 + k); }
            else if ((x -= sun) < 0) { if (h.Out) Put(b, ref at, start, seat, false, "Sits by the tent", faces: h.Fire, pose: Pose.Sits); else if (step is { } d) Put(b, ref at, start, d.At, false, "Sits in the sun by the door", faces: d.Faces, pose: Pose.Sits); at += 0.7 + 1.5 * R(100 + k); }
            else if ((x -= well) < 0) { Company(AtWell + s.Id, p); Put(b, ref at, start, Map.About(s.Centre, 3.4, p.Seed + day * 7 + k), false, "Stands talking by the well", faces: s.Centre, pose: Pose.Talks); at += 0.3 + 1.2 * who.Sociable * R(100 + k); }
            else if ((x -= call) < 0 && Calls(f, p, s, out _) is { } host) { CallsOn(host, p); var hh = Hearth(host, day); Put(b, ref at, start, Seat(hh, id), !hh.Out, $"Calls on the {r.NameOf(host)} family", faces: hh.Fire, pose: Pose.Talks); at += 0.6 + 1.2 * R(100 + k); }
            else { Put(b, ref at, start, Out(s, h.Home, 60 + 160 * who.Restless, p.Seed + day + k), false, "Takes a turn outside"); at += 0.2 + 0.4 * R(100 + k); }
            out_ = true;
        }
        if (out_) Put(b, ref at, at, seat, !h.Out, "Goes home", faces: h.Fire, pose: h.Out ? Pose.Sits : Pose.None);
    }

    /// <summary>The stalls of the market somebody's family lives at; none for those of an outlying village.</summary>
    List<Counter> _stalls = new();
    /// <summary>After the noon meal, whoever works close by has a look round before going back, the more sociable the more often.</summary>
    void NoonStroll(Soul p, Being b, int day, ref double at)
    {
        if (_stalls.Count > 0 && at < 13.5 && p.Years(day) >= 14 && World.Own(p.Seed, day, 151) < 0.3 + 0.6 * p.Nature.Sociable) Browses(p, b, "Looks round the stalls", ref at);
    }

    /// <summary>Round a few of the stalls: up to each one, a hand to the goods, and a while over them with whoever stands behind.</summary>
    void Browses(Soul p, Being b, string says, ref double at)
    {
        var stalls = _stalls;
        int day = Realm.Day - 1; double R(int n) => World.Own(p.Seed, day, 141 + n);
        int looks = Math.Min(stalls.Count, 2 + (int)(R(0) * 3)), first = (int)(R(1) * stalls.Count);
        for (int k = 0; k < looks; k++)
        {
            var st = stalls[(first + k) % stalls.Count]; double a = st.Facing + 1.2 * (R(2 + k) - 0.5); var by = new Point(st.At.X + 2.2 * Math.Cos(a), st.At.Y + 2.2 * Math.Sin(a));
            Put(b, ref at, at, by, false, k == 0 ? says : "", faces: st.At, pose: Pose.Reaches); at += 0.03;
            Put(b, ref at, at, by, false, "", faces: st.At, pose: Pose.Talks); at += 0.1 + 0.2 * R(6 + k);
        }
    }

    /// <summary>
    /// Supper, and then the evening, which is their own. What draws each one is weighed against the rest, by their nature and by how things
    /// stand: a fire somebody has lit on the green, the inn for those with coin, kin or a neighbour, the doorstep on a mild evening, a walk,
    /// or their own fireside. Whoever has no wood in winter goes where there is a fire.
    /// </summary>
    void Evening(Family f, Soul p, Being b, Hearthside h, Settlement s, int id, int age, int day, bool feast, bool winter, ref double at)
    {
        var r = Realm; double R(int n) => World.Own(p.Seed, day, 80 + n); var who = p.Nature; var seat = Seat(h, id); bool cooks = id == h.Cook, cold = winter && !h.Wood, wet = r.Pours(s.Centre, day, Math.Max(at, h.Supper) + 0.7); double bed = BedOf(p, day, winter), pace = Math.Max(500, b.Pace);
        // Put out of doors: to the inn while there is a coin's worth of company in it, and then down on the ground outside.
        if (p.Rough)
        {
            var house = s.Works.FirstOrDefault(w => w.Plan is "inn" or "waystation" && w.Done);
            if (house != null && at < bed - 0.5) { Company(AtInn + house.Id, p); Put(b, ref at, at + 0.1, house.Place.At, true, "Hangs about the inn", pose: p.DrankOn == day ? Pose.Drinks : Pose.Sits); at = Math.Max(at + 1, bed - 0.5); }
            var lies = Map.About(house?.Place.At ?? s.Centre, 7, p.Seed);
            Put(b, ref at, Math.Max(at, 14 + 3 * R(72)), lies, false, "Sits in the dirt with nowhere to go", faces: s.Centre, pose: Pose.Sits);
            Put(b, ref at, Math.Max(at, bed), lies, false, "Sleeps rough, out of doors", pose: Pose.Sleeps); return;
        }
        if (at < bed - 0.3)
        {
            if (cooks && h.Wood) Put(b, ref at, Math.Max(at, h.Supper - 0.7), CookAt(h), !h.Out, "Cooks supper", faces: h.Fire, pose: Pose.Cooks);
            Put(b, ref at, Math.Max(at + (cooks ? 0.3 : 0), h.Supper), seat, !h.Out, "Sits down to supper", faces: h.Fire, pose: Pose.Eats); at += 0.35 + 0.25 * R(56);
        }
        var mine = _greens.Find(g => g.By == id);
        if (age >= 6 && (at < bed - 0.5 || mine != null))
        {
            var green = mine ?? _greens.Find(g => g.Place == s.Id && g.Seats.Count < ByAGreen && g.Lit < bed - 0.6);
            var inn = age >= 16 ? s.Works.FirstOrDefault(w => w.Plan is "inn" or "waystation" && w.Done && w.Owner != f.Id) : null; bool kin = false; var host = age >= 14 ? Calls(f, p, s, out kin) : null; var hers = host != null ? Hearth(host, day) : null; var step = Doorstep(f, id);
            // Each pull is as strong as their nature and the evening make it, and they go one way or another as the mood takes them.
            double toGreen = green == null ? 0 : (0.15 + who.Sociable) * (winter ? 0.6 : 1) * (feast ? 1.3 : 1) + (cold ? 0.3 : 0);
            double toInn = inn == null ? 0 : 1.4 * who.Sociable * (feast ? 1.3 : 1) + (cold ? 0.2 : 0) + (age >= World.OfAge ? 4 * p.Habit : 0);
            double toCall = hers == null || winter && !hers.Wood ? 0 : 0.5 * who.Sociable + (kin ? 0.25 : 0) + (cold && hers.Wood ? 0.5 : 0);
            double toDoor = wet || winter || h.Out || step == null ? 0 : 0.45 * (1 - who.Restless) + (age > 50 ? 0.3 : 0);
            double toWell = wet || winter || age < 14 ? 0 : 0.35 * who.Sociable;
            double toWalk = wet || age < 12 ? 0 : 0.5 * who.Restless * (winter ? 0.4 : 1);
            double stay = Math.Max(0.1, 0.5 + (winter ? 0.5 : 0) + 0.4 * (1 - who.Sociable) - (cold ? 0.4 : 0)), x = R(60) * (toGreen + toInn + toCall + toDoor + toWell + toWalk + stay);
            if (green != null && green.By == id) x = -1;
            if ((x -= toGreen) < 0 && green != null)
            {
                double walk = Map.Distance(b.Going?.To ?? h.Home, green.At) / pace; bool lights = green.By == id; var to = Seat(green, id);
                Put(b, ref at, Math.Max(at + 0.05, green.Lit - (lights ? walk : walk - 0.05 - 0.6 * R(66))), to, false, lights ? "Lights a fire on the green" : "Goes to sit by the fire on the green", faces: green.At, pose: age < 12 ? Pose.Plays : Pose.Sits);
                if (lights) green.Lit = Math.Max(green.Lit, at + walk); Company(AtGreen + _greens.IndexOf(green), p);
                at = Math.Min(Math.Max(at + walk + 0.5 + 2.4 * who.Sociable * (0.4 + R(67)), lights ? green.Lit + 1.2 : 0), bed + 0.4); green.Until = Math.Max(green.Until, at);
            }
            else if ((x -= toInn) < 0 && inn != null) 
            {
                // An inn is for company: most sit over their ale, some fall to dice and talk, and now and then somebody stands up and tells a tale.
                // A public house: anybody comes in. Only who has paid for it has a mug before them: the household bought its cheer today or yesterday.
                bool paid = f.CheeredOn > 0 && f.CheeredOn >= day - 1 || p.DrankOn >= day - 1; Company(AtInn + inn.Id, p); bool tells = age >= 20 && R(71) < 0.12 + 0.12 * who.Sociable, dice = !tells && R(72) < 0.3;
                Put(b, ref at, at + 0.1, inn.Place.At, true,     // to the house itself: under its roof each is given a place at the bar, on a seat or in a group (Rooms.For)
                     tells ? "Tells a tale in the inn" : dice ? "Plays at dice in the inn" : paid ? "Sits over ale in the inn" : "Sits in the inn for the company", pose: tells ? Pose.Talks : dice ? Pose.Chats : paid ? Pose.Drinks : Pose.Sits); at += 1 + 2.5 * R(37) + 3 * p.Habit;      // a drunkard is the last to leave
            }
            else if ((x -= toCall) < 0 && host != null && hers != null) { CallsOn(host, p, cold && hers.Wood); Put(b, ref at, at + 0.1, Seat(hers, id), !hers.Out, cold && hers.Wood ? $"Goes to sit by the {r.NameOf(host)} family's fire" : $"Calls on the {r.NameOf(host)} family", faces: hers.Fire, pose: Pose.Talks); at += 0.8 + 1.6 * R(40); hers.Last = Math.Max(hers.Last, Math.Min(at, 23)); }
            else if ((x -= toDoor) < 0 && step is { } d) { Put(b, ref at, at + 0.1, d.At, false, "Sits by the door", faces: d.Faces, pose: Pose.Sits); at += 0.5 + 1.6 * R(68); }
            else if ((x -= toWell) < 0) { Company(AtWell + s.Id, p); Put(b, ref at, at + 0.1, Map.About(s.Centre, 3.4, p.Seed + day * 7 + 5), false, "Stands talking by the well", faces: s.Centre, pose: Pose.Talks); at += 0.3 + 1.3 * who.Sociable * (0.4 + R(69)); Put(b, ref at, at, seat, !h.Out, "", faces: h.Fire, pose: h.Wood && (h.Out || winter) ? Pose.Warms : Pose.Sits); }
            else if ((x -= toWalk) < 0) { Put(b, ref at, at + 0.1, Out(s, h.Home, 60 + 160 * who.Restless, p.Seed + day), false, "Takes a turn outside"); at += 0.1 + 0.4 * R(42); Put(b, ref at, at, seat, !h.Out, "", faces: h.Fire, pose: h.Wood && (h.Out || winter) ? Pose.Warms : Pose.Sits); }
            else Put(b, ref at, at, seat, !h.Out, h.Out ? "Sits by the fire" : "", faces: h.Fire, pose: h.Wood && (h.Out || winter) ? Pose.Warms : Pose.Sits);       // within doors they draw up to the hearth only when it is cold
        }
        Put(b, ref at, Math.Max(at, bed), h.Home, true, "Goes to bed", pose: Pose.Sleeps);
    }

    /// <summary>When a household's fire burns today: while the morning meal is cooked and eaten, at midday if somebody is about, and from the cooking of supper till the last of them is abed. In winter, all their waking day.</summary>
    static IEnumerable<(double From, double Until, bool Cooks)> Burns(Hearthside h)
    {
        if (!h.Wood) yield break;
        if (h.Winter) { yield return (h.Up, h.Last, true); yield break; }
        yield return (h.Up, h.Morning + 0.5, true); if (h.NoonAtHome) yield return (h.Noon - 0.5, h.Noon + 0.6, true); yield return (h.Supper - 0.7, h.Last, true);
    }
    Fire[] Burning(int hour)
    {
        List<Fire>? all = null;
        foreach (var h in _hearths.Values) if (h.Out) foreach (var (from, until, cooks) in Burns(h)) if (from < hour + 1 && until > hour) (all ??= new()).Add(new Fire(h.Fire, h.Family, (float)Math.Clamp(from - hour, 0, 1), (float)Math.Clamp(until - hour, 0, 1), cooks && (from > 16 ? hour < h.Supper + 0.6 : true)));
        foreach (var g in _greens) if (g.Seats.Count > 0 && g.Lit < hour + 1 && g.Until > hour) (all ??= new()).Add(new Fire(g.At, -1, (float)Math.Clamp(g.Lit - hour, 0, 1), (float)Math.Clamp(g.Until - hour, 0, 1), false));
        return all?.ToArray() ?? Array.Empty<Fire>();
    }
    int[] Smoking(int hour)
    {
        List<int>? all = null;
        foreach (var h in _hearths.Values) if (!h.Out && h.House >= 0) foreach (var (from, until, _) in Burns(h)) if (from < hour + 1 && until > hour) { if (!(all ??= new()).Contains(h.House)) all.Add(h.House); break; }
        return all?.ToArray() ?? Array.Empty<int>();
    }
}
