namespace LivingWorld.Sim;

/// <summary>A place where people live. Its centre is its well.</summary>
public readonly record struct Settled(int Id, string Name, Point Centre, double Reach, int People);
/// <summary>Where a family without a roof sleeps.</summary>
public readonly record struct Tent(Point At, double Facing);
public enum Beast : byte { Sheep, Cow, Goat, Pig, Ox, Horse }
/// <summary>A kitchen garden: a plot of so many square metres, longer than broad, laid out along Facing. State: 0 bare, 1 set with young plants, 2 green, 3 winter stalks.</summary>
public readonly record struct Bed(Point At, double Facing, float Size, byte State, int Family);
/// <summary>
/// Beasts that keep together. At grass they are everybody's in one herd, so <paramref name="Family"/> is -1 and <paramref name="Herder"/> is the soul who
/// minds them, or -1 for strays. By a house they are that family's. Oxen are always a family's: at the plough with the soul who drives them, or by the house. <paramref name="Reach"/> is how far from the middle they spread, in metres. The last <paramref name="Young"/> of the beasts are not grown.
/// </summary>
/// <param name="Coats">A letter for each beast, which is that animal's coat (see Realm.CoatDrawn).</param>
// shortcut: a herd at grass is drawn all sheep or all cattle, whatever each animal is; draw each as its own kind when herds are made up by kind.
public readonly record struct Herd(Point At, int Beasts, Beast Kind, int Family, int Herder, float Reach, bool Ploughs = false, int Young = 0, string? Coats = null);
/// <summary>A bridge people have built, from bank to bank.</summary>
public readonly record struct Crossing(Point A, Point B);
/// <summary>A building that is nobody's house. <paramref name="Place"/> is its middle and the way its front looks; the first <paramref name="Standing"/> of its pieces are up.</summary>
/// <param name="Pinned">Of a notice board, the papers on it.</param>
public readonly record struct Work(int Id, Plot Place, string Plan, int Standing, int Pieces, int Version);
/// <summary>
/// A ploughed field. State: 0 fallow, 1 ploughed, 2 growing, 3 ripe. The furrows run along Facing. Edge is its outline in order round it, every point
/// in plain sight of At, and the same array until the outline changes. Wide is the most it measures along the furrows and Deep the most across them.
/// </summary>
public readonly record struct Field(Point At, double Facing, float Wide, float Deep, byte State, Point[] Edge);
/// <summary>
/// An open field that several families plough together, in strips that lie side by side with nothing between them. The furrows run along Facing.
/// Edge is its outline in order round it; it may be hollow in places. Edge and Strips are the same arrays until something in them changes.
/// </summary>
public readonly record struct OpenField(int Id, int Place, Point At, double Facing, Point[] Edge, Strip[] Strips);
/// <summary>One family's strip, -2 for a played person's, or nobody's if Family is -1, between two distances across the furrows from the field's At, counted along (-sin Facing, cos Facing). State: 0 stubble, 1 ploughed, 2 growing, 3 ripe, 4 left to grass.</summary>
public readonly record struct Strip(int Family, float From, float To, byte State);
/// <summary>A stall somebody has set up today, and what most of it is. Family is below 0 for a player's: -1 less the number of the <see cref="Booth"/>.</summary>
/// <param name="On">What lies on it for sale, four wares at most, sixteen bits each: the ware, and above it how many (to 255).</param>
public readonly record struct Counter(Point At, double Facing, Ware Sells, int Family, long On = 0, bool Grocer = false);

/// <summary>A troll camp: its middle, how many live there, and the huts they have put up.</summary>
public readonly record struct Camp(int Id, string Name, Point Centre, int Trolls, Plot[] Huts, bool Folk = false, byte Loot = 0);

/// <summary>
/// Steps a <see cref="Realm"/> and turns it into hours to draw. The land's business is settled a day at a time; this gives each
/// person hours for what they did that day, by their own habits, and walks them there and back. Nobody ever jumps, except when time is skipped.
/// </summary>
public sealed partial class RealmFrames
{
    public readonly Realm Realm;
    /// <summary>Who of the land is eating what somebody shared with them, and until when by the machine's clock.</summary>
    public readonly Dictionary<int, (Ware What, long Until)> Meals = new();
    /// <summary>The person whose diary to keep. A view may set this from its own thread: each hour reads it once.</summary>
    public volatile int Follow = -1;

    /// <summary>One thing to go and do: when they set out, where, and what for.</summary>
    sealed class Errand
    {
        public double Leaves; public Point To; public bool Inside, Works, Cart, Fixed; public byte Coach; public Point? Faces; public string Says = ""; public Pose Pose; public double Pace;       // Pace: metres an hour from here on, or 0 to go on as they went
        public bool Logs;       // wood on their shoulder all this way
        public Team By; public int Kg; public bool Fetches, Home;      // with the household's cart; to where it stands; to its place by the house: RealmFramesCarts.cs
        public List<Point>? Path; public double From, Until;       // for a stretch of a longer road
        public bool File;       // down the middle of the way, one behind another: somebody led, and whoever leads them
    }
    sealed class Being
    {
        public Point At; public bool Hidden, Works, Cart, Rides; public byte Coach; public float Facing; public double Pace; public Pose Pose; public string Says = "";
        public readonly Queue<Errand> Day = new();
        public Errand? Going; public List<Point>? Path; public double Gone, Until;
    }
    readonly Dictionary<int, Being> _beings = new();
    readonly Dictionary<(int Place, int Family), (Point At, double Facing, int Day)> _pitches = new();
    readonly List<string> _diary = new();
    List<(int Who, Counter At)> _counters = new(); List<Fight> _fights = new(); List<int> _mustered = new(); readonly List<Body> _bodies = new(); readonly List<WorldEvent> _heard = new(); int _wallAt = -1; WallRun[] _wall = Array.Empty<WallRun>(); Gate[] _gates = Array.Empty<Gate>();
    int _news, _hour, _treesAt = -1, _treesDay = -99;
    Home[] _homes = Array.Empty<Home>(); (int Planks, int Day)[] _rising = Array.Empty<(int, int)>(); byte[] _trees = Array.Empty<byte>();
    Frame _still = new();        // what does not change within a day

    public RealmFrames(Realm realm) => Realm = realm;

    /// <summary>Runs without making frames, for skipping time. Stops early when <paramref name="until"/> says so at the end of a day.</summary>
    public void Skip(int hours, Func<Realm, bool>? until = null)
    {
        int total = _hour + hours, days = total / 24;
        if (days > 0)
        {
            // The rest of today is over already, as far as anybody's business goes.
            int run = _hour > 0 ? days - 1 : days; _hour = total % 24;
            for (int i = 0; i < run; i++) { Realm.StepDay(); if (until?.Invoke(Realm) ?? false) break; }
            _beings.Clear(); if (_hour > 0) Dawn();
            for (int h = 0; h < _hour; h++) foreach (var b in _beings.Values) Hour(b, h, default, null, false);
            if (_hour > 0) { Realm.StrikesBy(_hour - 1); foreach (var x in _fights) if (x.Hour < _hour) foreach (int i in x.Fallen) _beings.Remove(i); }
        }
        else for (int h = 0; h < hours; h++) Next();
        _diary.Clear(); if (days > 0) { _heard.Clear(); _bodies.Clear(); _news = Math.Max(0, Realm.Events.Count - 6); }
    }

    public Frame Next()
    {
        int following = Follow; _diary.Clear();
        if (_hour == 0) Dawn();
        Realm.StrikesBy(_hour);
        var r = Realm; int day = r.Day - 1;
        // Where a place has thought again since the morning about standing, because somebody said they would stand with it or took that back, people go where they now mean to be.
        for (int i = 0; i < _fights.Count && i < _mustered.Count; i++) if (_fights[i].Hour > _hour && _fights[i].Defenders.Count != _mustered[i]) { Muster(_fights[i], day, true); _mustered[i] = _fights[i].Defenders.Count; _stirred = true; } if (_held != Held()) Sown(day);
        var f = new Frame
        {
            Day = day, Hour = _hour, Season = day % World.DaysPerYear / 30, Population = r.People, DiaryOf = following,
            Places = _still.Places, Wear = _still.Wear, Trees = _still.Trees, Tents = _still.Tents, Crossings = _still.Crossings, Works = _still.Works, Fields = _still.Fields, Commons = _still.Commons,
            Wall = _still.Wall, Gates = _still.Gates, Camps = _still.Camps, Gallows = _still.Gallows, TaxChests = _still.TaxChests, Herds = _still.Herds, Beds = _still.Beds, Trolls = _trolls, Fights = _fights.Where(x => x.Hour == _hour && !x.CalledOff).ToArray(),
            Fires = Burning(_hour), Smoke = Smoking(_hour), Homes = _still.Homes, HouseStages = _still.HouseStages, HouseWork = _still.HouseWork, HouseLived = _still.HouseLived, HouseLocked = _still.HouseLocked, Prices = _still.Prices, WarePrices = _still.WarePrices,
        };
        CartsStand(); Rouse(); if (_stirred) { _stirred = false; Apart(_hour); }
        var walkers = new Walker[_beings.Count]; int n = 0;
        foreach (var (id, b) in _beings)
        {
            var p = r.Souls[id]; if (p.Played) continue;        // whoever plays them walks them
            bool grown = p.Grown(day), troll = p.Clan >= 0; var job = !grown ? Job.None : p.Doing == Doing.Rest || p.Acting == Job.None ? p.Calling : p.Acting;
            walkers[n++] = Hour(b, _hour, new Walker { Id = id, Job = job, Hooded = r.HoodUp(p, _hour), Look = troll ? p.Calling == Job.Warrior || _stays.Contains(id) && _cornered.Contains(p.Clan) ? Look.TrollWarrior : Look.Troll : !grown ? Look.Child : p.Calling == Job.Guard && !r.OnHire(id) ? Look.Guard : Look.Commoner, FallsAt = 2, Lane = true, Size = troll && p.Years(day) < 14 ? 0.4f + 0.6f * p.Years(day) / 14 : 1, Across = (float)((World.Own(p.Seed, 15) - 0.5) * 2.2) }, id == following ? _diary : null);
        }
        f.Carts = Standing();
        foreach (var x in f.Fights)
        {
            var fell = x.Fallen.ToHashSet(); var sides = new HashSet<int>(x.Trolls.Concat(x.Defenders));
            for (int i = 0; i < n; i++)
            {
                ref var w = ref walkers[i]; if (!sides.Contains(w.Id)) continue;
                w.Fights = Map.Distance(w.To, x.At) < 60; w.HiddenAfter &= !w.Fights;
                if (!fell.Contains(w.Id)) continue;
                w.FallsAt = (float)(0.3 + 0.6 * World.Own(w.Id, day, 95)); _beings.Remove(w.Id); _bodies.Add(new Body(w.To, w.Look, w.Facing, day * 24 + _hour + 14, w.Id, w.Job));
            }
        }
        Blood(walkers, n, day);
        _bodies.RemoveAll(b => b.UntilHour <= day * 24 + _hour); f.Bodies = _bodies.Where(b => b.UntilHour < day * 24 + _hour + 14).ToArray();
        // A horse somebody is out on does not stand in its stable.
        List<int>? out_ = null; for (int i = 0; i < n; i++) if (walkers[i].Rides) (out_ ??= new()).Add(r.Souls[walkers[i].Id].Family);
        if (out_ != null) f.Herds = _still.Herds.Select(h => h.Kind == Beast.Horse && h.Family >= 0 && out_.Count(x => x == h.Family) is > 0 and var gone ? h with { Beasts = Math.Max(0, h.Beasts - gone) } : h).Where(h => h.Beasts > 0).ToArray();
        // A player's stall stays up even when nobody is behind it.
        f.Counters = _counters.Where(c => c.At.Family >= 0 && _beings.TryGetValue(c.Who, out var b) && b.Works && !b.Hidden && b.Going == null && Map.Distance(b.At, c.At.At) < 2)
            .Select(c => c.At).Concat(r.Booths.Where(b => b.Stands && b.Plot != null).Select(PlayerCounter))
            .Select(c => c with { On = r.OnShow(c.Family) }).ToArray();
        if (n < walkers.Length) Array.Resize(ref walkers, n); f.Walkers = walkers; f.Count = n; Potter(f); _last = f; f.Diary = _diary.ToArray();
        _heard.AddRange(r.Events.Skip(_news)); _news = r.Events.Count;
        f.News = _heard.Where(e => e.Day < day || e.Hour <= _hour).ToArray(); _heard.RemoveAll(e => e.Day < day || e.Hour <= _hour);
        _hour = (_hour + 1) % 24;
        return f;
    }

    // ---- an hour ----

    /// <summary>The stretch of a way between two distances along it.</summary>
    static List<Point> Part(List<Point> way, double from, double to)
    {
        var part = new List<Point> { TownPlan.Along(way, from) }; double at = 0;
        for (int i = 1; i < way.Count; i++) { at += Map.Distance(way[i - 1], way[i]); if (at >= to) break; if (at > from) part.Add(way[i]); }
        var last = TownPlan.Along(way, to); if (Map.Distance(part[^1], last) > 1e-6 || part.Count == 1) part.Add(last); return part;
    }

    /// <summary>Moves somebody through one hour: on along the way they are on, and out on whatever they next meant to do.</summary>
    /// <param name="seen">False when nobody will look at the hour: then nobody's place under a roof is worked out.</param>
    Walker Hour(Being b, int hour, Walker w, List<string>? diary, bool seen = true)
    {
        w.From = b.At; w.HiddenBefore = b.Hidden; if (seen && b.Hidden && Place(w.Id, b, hour) is { } first) (w.Nooks = new()).Add(first); w.Works = b.Works; w.Facing = b.Facing; w.PoseBefore = b.Going == null ? b.Pose : Pose.None; w.WorksBefore = b.Going == null && b.Works;
        double t = hour, end = hour + 1; List<Point>? path = null; double walked = 0, pace = Math.Max(500, b.Pace * Drags(b.Going)), took = 0; bool begun = false; List<(double From, double Until, Errand With, bool Sets, bool Stops)>? hauls = null;
        bool file = b.Going?.File == true;
        if (b.Going != null) { path = b.Path; w.Metres0 = b.Gone; begun = true; if (b.Going.Logs) w.LogsTo = 1; }
        while (true)
        {
            if (b.Going == null)
            {
                if (b.Day.Any(e => e.Fixed && e.Leaves <= t)) while (!b.Day.Peek().Fixed) b.Day.Dequeue();       // what cannot wait goes before what they are behind with
                if (!b.Day.TryPeek(out var next)) break;
                double leaves = Math.Max(next.Leaves, t); if (leaves >= end - 0.02) break;
                if (begun && b.Hidden) break;       // indoors until the hour is out
                b.Day.Dequeue(); b.Coach = next.Coach; if (next.Pace > 0) b.Pace = next.Pace; if (!Readies(w.Id, next)) continue; pace = Math.Max(500, b.Pace * Drags(next));
                b.Rides = (next.Works || b.Works || next.Path != null) && !next.Cart && next.By == Team.None && next.Coach == 0 && !next.Logs && Realm.Rides(Realm.Souls[w.Id]);       // whoever has the cart walks at the shafts or by the beast
                if (next.Path == null && !next.Inside && Doorway(next.To) == null && Site(next.To) == null) next.To = Realm.Outside(next.To, next.Works ? 0 : 0.3);
                bool shut = false; if (next.Path is { } road && next.Coach == 0) { next.Path = Realm.Skirt(Part(road, next.From, next.Until)); next.From = 0; next.Until = TownPlan.Length(next.Path); } var way = next.Path ?? (Map.Distance(b.At, next.To) < 1 ? null : Walks(b.At, b.Hidden, next.To, out shut));
                // A yard with walls all round is no place to spend an hour: whoever only wants to be out of doors stays before the door, or where they are.
                if (shut && !next.Works && !next.Inside) { if (b.Hidden && Doorway(b.At) is { } mine) { next.To = OutsideOf(mine); way = Walks(b.At, true, next.To, out _); } else { next.To = b.At; way = null; } }
                if (next.Says != "") b.Says = next.Says; if (next.Says != "") diary?.Add($"{(int)leaves:00}:{(int)(leaves % 1 * 60):00}  {next.Says}");
                if (way == null || way.Count < 2) { Arrive(next, leaves); if (b.Hidden != w.HiddenBefore && !begun) { w.HiddenBefore = b.Hidden; } continue; }
                // Whoever is within goes over the floor to the door first.
                if (!begun && w.Nooks is { Count: > 0 } sat && next.Path == null && Doorway(b.At) is { } door)
                {
                    var steps = new List<Nook>(); double needs = Crosses(door.Roof, steps, 0, sat[^1].At, sat[^1].Up, new Nook(0, door.Sill, Perch.Floor, 0, Pose.None, false));
                    leaves = Math.Min(Math.Max(leaves, hour + sat[^1].From + (sat.Count > 1 ? Map.Distance(sat[^2].At, sat[^1].At) * PerMetre : 0) + needs), end - 0.01); foreach (var s in steps) sat.Add(s with { From = (float)Math.Max(sat[0].From, leaves - hour - needs + s.From) });
                }
                if (b.Pose != Pose.None || b.Works) (w.Stances ??= new()).Add(new Stance((float)(leaves - hour), Pose.None)); b.Going = next; took = walked; b.Pose = Pose.None; b.Works = false; b.Path = way; b.Gone = next.Path != null ? next.From : 0; b.Until = next.Path != null ? next.Until : TownPlan.Length(way); b.Hidden = false; b.Cart = next.Cart; file |= next.File; if (next.Logs) (w.LogsFrom, w.LogsTo) = ((float)(leaves - hour), 1);
                if (!begun) { path = way; w.Metres0 = b.Gone; w.Start = (float)(leaves - hour); begun = true; }
                else
                {
                    if (leaves > t + 0.004) (w.Halts ??= new()).Add(new Halt(walked, (float)(t - hour), (float)(leaves - hour), b.Facing));
                    // Only the part of the last way they walked, and then the new one.
                    var on = Part(path!, 0, w.Metres0 + walked); on.AddRange(Part(way, b.Gone, double.MaxValue).Skip(1)); path = on;
                }
                t = leaves;
            }
            double goes = pace * Realm.Tread.Quickens(b.Path!), can = (end - t) * goes, left = b.Until - b.Gone, step = Math.Min(can, left);
            b.Gone += step; walked += step; t += step / goes;
            if (b.Going.By != Team.None) (hauls ??= new()).Add((took, walked, b.Going, b.Gone - step <= 1e-6, step >= left - 1e-6)); took = walked;
            if (step < left - 1e-6) { b.At = TownPlan.Along(b.Path!, b.Gone); t = end; break; }
            var there = b.Going; b.At = there.Path != null ? TownPlan.Along(there.Path, there.Until) : there.To; b.Going = null; b.Path = null; if (there.Logs) w.LogsTo = (float)(t - hour); Arrive(there, t);
        }
        if (b.Cart) { w.Look = Look.Carter; w.ByHorse = Realm.Families[Realm.Souls[w.Id].Family].Horses > 0; }
        if (b.Coach > 0) { w.Coach = b.Coach; if (b.Coach == 1) { w.Look = Look.Carter; w.ByHorse = true; } }
        w.Rides = b.Rides && !(b.Hidden && path == null);
        w.To = b.At; w.HiddenAfter = b.Hidden; w.Indoors = b.Hidden; w.Pose = b.Going == null ? b.Pose : Pose.None; if (path == null) { w.Works = b.Works; w.Facing = b.Facing; if (b.Going == null) b.Cart = false; return w; }
        w.Path = path; w.Across = file ? 0 : (float)Realm.Room(path, w.Across); w.Metres1 = w.Metres0 + walked; w.Stop = (float)Math.Clamp(t - hour, w.Start + 0.001, 1); w.Works = b.Works && b.Going == null; w.Facing = b.Facing;
        if (hauls != null) Hauled(ref w, hauls);
        return w;

        void Arrive(Errand e, double when)
        {
            if (e.Pose != b.Pose || e.Works != b.Works) (w.Stances ??= new()).Add(new Stance((float)Math.Clamp(when - hour, 0, 1), e.Pose, e.Works));
            b.Hidden = e.Inside || Doorway(b.At) != null; b.Works = e.Works; b.Pose = e.Pose;
            if (e.Faces is { } to) b.Facing = (float)Math.Atan2(to.Y - b.At.Y, to.X - b.At.X);
            if (seen && b.Hidden && Place(w.Id, b, when) is { } place)
            {
                double ready = w.Nooks is { Count: > 0 } prev ? prev[^1].From + (prev.Count > 1 && !prev[^1].Enters ? Map.Distance(prev[^2].At, prev[^1].At) * PerMetre : 0) : 0;
                float from = (float)Math.Clamp(Math.Max(when - hour, ready), 0, 1); w.Nooks ??= new();
                if (begun && Doorway(b.At) is { } door) { w.Nooks.Add(new Nook(from, door.Sill, Perch.Floor, 0, Pose.None, false, true)); Crosses(door.Roof, w.Nooks, from, door.Sill, Perch.Floor, place); }
                else if (w.Nooks.Count > 0 && Doorway(b.At) is { } same) Crosses(same.Roof, w.Nooks, from, w.Nooks[^1].At, w.Nooks[^1].Up, place);
                else { if (begun && Realm.Souls[w.Id].Clan >= 0) w.Nooks.Add(new Nook(from, b.At, 0, b.Facing, Pose.None, false, true)); w.Nooks.Add(place with { From = from }); }
            }
        }
    }

    // ---- a day ----

    static Counter PlayerCounter(Booth b)
    {
        int best = 0;
        for (int w = 1; w < Callings.Wares; w++)
            if (b.Books.Stock[w] * b.Books.Ask[w] > b.Books.Stock[best] * b.Books.Ask[best]) best = w;
        return new Counter(b.Plot!.Value, b.Facing, (Ware)best, -1 - b.Id, Grocer: b.Grocer);
    }

    void Dawn()
    {
        var r = Realm; r.StepDay(); int day = r.Day - 1;
        foreach (int id in _beings.Keys.ToArray()) if (r.Souls[id] is { Alive: false } gone && gone.FellDay != day) _beings.Remove(id);
        _fights = r.Fights.AsEnumerable().Reverse().TakeWhile(x => x.Day == day).ToList();
        Settle(day); Roofs();
        var counters = new List<Counter>(); var minding = new Dictionary<int, Counter>();
        // A clerk is paid to stand at the stall that hired them: it is set up first, and their own household's goes without them that day.
        foreach (var b in r.Booths)
        {
            if (b.Plot is not { } plot || !(b.Stands || b.Reserved)) continue;
            _pitches[(b.Place, -1 - b.Id)] = (plot, b.Facing, day);
            if (!b.Stands) continue;
            var counter = PlayerCounter(b);
            counters.Add(counter);
            if (b.Clerk >= 0) minding.TryAdd(b.Clerk, counter);
        }
        foreach (var m in r.Markets) { var coming = m.Stalls.Select(x => x.Family).ToHashSet(); foreach (var (family, sells) in m.Stalls) if (r.Minder(r.Families[family], day) is >= 0 and var who && !minding.ContainsKey(who) && SetUp(r.Places[m.Seat], family, sells, day, coming) is { } c) { counters.Add(c); minding[who] = c; } }
        _counters = minding.Select(x => (x.Key, x.Value)).ToList();
        foreach (var k in _pitches.Where(x => day - x.Value.Day > 25).Select(x => x.Key).ToList()) _pitches.Remove(k);
        var shops = r.Families.Where(f => !f.Gone && f.Members.Exists(i => Sells(r.Souls[i].Calling))).ToLookup(f => f.Place);
        Evenings(day); _company.Clear(); _meets = r.TiesDay < day; if (_meets) r.TiesDay = day;
        Carts(day, minding); _stages.Clear(); foreach (var f in r.Families) if (!f.Gone) { Plan(f, day, counters, minding, shops); Shelter(f, day); }
        Stealing(day); Outlaws(day);
        _roused.Clear(); _cornered.Clear(); _stays.Clear(); _ran.Clear();
        _trolls = 0; foreach (var c in r.Clans) for (int i = 0; i < c.Members.Count; i++) if (r.Souls[c.Members[i]].Clan >= 0) { _trolls++; TrollDay(c, i, day); }
        foreach (var x in _fights) Muster(x, day); _mustered = _fights.Select(x => x.Defenders.Count).ToList();
        Apart(0);
    }

    /// <summary>How much ground a grown person keeps to themselves when they stand out of doors, in metres across.</summary>
    public const double Room = 0.95;
    bool _stirred;

    /// <summary>
    /// Nobody stands where somebody else is standing. Many errands end at the same spot: a house going up, a well, a stall, a hut. Whoever
    /// gets there second stands beside the first, on the nearest free ground their own feet find, and so on outward. Only spots out of doors
    /// count, and only for the hours somebody means to be there. Whoever is there already, on the way already, or behind a stall is not moved.
    /// </summary>
    void Apart(int hour)
    {
        var r = Realm; int day = r.Day - 1; var taken = new Dictionary<(int, int), List<(Point At, double From, double Until, double Room)>>(); var fixed_ = _counters.Select(c => c.Who).ToHashSet(); Settlement? ground = null;
        static (int, int) Cell(Point q) => ((int)Math.Floor(q.X / 3), (int)Math.Floor(q.Y / 3));
        void Claim(Point q, double from, double until, double room) { var k = Cell(q); if (!taken.TryGetValue(k, out var l)) taken[k] = l = new(); l.Add((q, from, until, room)); }
        bool Taken(Point q, double from, double until, double room)
        {
            var (cx, cy) = Cell(q);
            for (int x = cx - 1; x <= cx + 1; x++) for (int y = cy - 1; y <= cy + 1; y++)
                if (taken.TryGetValue((x, y), out var l)) foreach (var c in l) if (c.From < until && from < c.Until && Map.Distance(c.At, q) < (c.Room + room) / 2) return true;
            return false;
        }
        double RoomOf(Soul p) => p.Clan >= 0 ? (p.Years(day) < 14 ? 1.0 : 1.6) : p.Grown(day) ? Room : 0.7;
        // First whoever cannot be asked to move. Whoever is in the stocks is held where the board is, and nobody else stands in it.
        var pinned = new HashSet<int>();
        foreach (var (id, b) in _beings) { if (r.Souls[id].Jail < 0) continue; var held = b.Day.ToArray(); for (int i = 0; i < held.Length; i++) if (held[i].Pose == Pose.Stocks) { pinned.Add(id); Claim(held[i].To, held[i].Leaves, i + 1 < held.Length ? held[i + 1].Leaves : 30, 2.4); } }
        foreach (var (id, b) in _beings)
        {
            var p = r.Souls[id]; double room = RoomOf(p), free = b.Day.TryPeek(out var first) ? first.Leaves : 30;
            if (b.Going is { Path: null, Inside: false } on) Claim(on.To, hour, free, room);
            else if (b.Going is { Path: not null } driving)
            {
                // Where a road ends, two who come in by it would end on one stone: the second draws up beside the first.
                var end = TownPlan.Along(driving.Path, driving.Until);
                if (first is not { Inside: true } && Taken(end, hour, free, room) && Beside(end, hour, free, room, p.Seed + day * 7 + 98, 1.1) is var by && by != end)
                {
                    var rest = b.Day.ToArray(); b.Day.Clear(); b.Day.Enqueue(new Errand { Leaves = hour, To = by, Cart = driving.Cart }); foreach (var e in rest) b.Day.Enqueue(e);
                    Claim(by, hour, free, room);
                }
                else Claim(end, hour, free, room);
            }
            else if (b.Going == null && !b.Hidden)
            {
                // Two whom yesterday left on one spot: the second steps aside before anything else.
                if (!fixed_.Contains(id) && Taken(b.At, hour, free, room) && Beside(b.At, hour, free, room, p.Seed + day * 7 + 99, 1.1) is var aside && aside != b.At)
                {
                    var rest = b.Day.ToArray(); b.Day.Clear(); b.Day.Enqueue(new Errand { Leaves = hour, To = aside, Works = b.Works, Cart = b.Cart }); foreach (var e in rest) b.Day.Enqueue(e);
                    Claim(aside, hour, rest.Length > 0 ? rest[0].Leaves : 30, room);
                }
                else Claim(b.At, hour, free, room);
            }
            { var all = b.Day.ToArray(); for (int i = 0; i < all.Length; i++) if (all[i] is { Path: not null, File: false } road)       // somebody led and whoever leads them go where they are taken
                {
                    // Whoever comes by a way to where somebody already stands stops a step or two short of them.
                    double till = i + 1 < all.Length ? all[i + 1].Leaves + 0.01 : 30; for (int k = 0; k < 4 && road.Until > 1.5 && Taken(TownPlan.Along(road.Path, road.Until), road.Leaves, till, room); k++) road.Until -= 0.75;
                    Claim(TownPlan.Along(road.Path, road.Until), road.Leaves, till, room);
                } }
            if (!fixed_.Contains(id)) continue; var day_ = b.Day.ToArray(); var stall = _counters.First(c => c.Who == id).At; double sx = -Math.Sin(stall.Facing), sy = Math.Cos(stall.Facing);
            for (int i = 0; i < day_.Length; i++)
                if (day_[i] is { Inside: false, Path: null, Works: true } e)
                {
                    // Behind a stall there is only the length of the stall to stand along: where two stalls stand back to back, one keeper steps aside.
                    double until = i + 1 < day_.Length ? day_[i + 1].Leaves : 30; var to = e.To;
                    for (int k = 1; k <= 6 && Taken(e.To, e.Leaves, until, room); k++) { double off = 0.4 * ((k + 1) / 2) * (k % 2 == 0 ? 1 : -1); e.To = new(to.X + sx * off, to.Y + sy * off); }
                    Claim(e.To, e.Leaves, until, room);
                }
        }
        foreach (var (id, b) in _beings)
        {
            if (b.Day.Count == 0 || pinned.Contains(id)) continue; var p = r.Souls[id]; double room = RoomOf(p); var day_ = b.Day.ToArray(); bool behind = fixed_.Contains(id);
            for (int i = 0; i < day_.Length; i++)
            {
                var e = day_[i]; if (e.Fixed || e.Pose == Pose.Bound || e.Inside || e.Fetches || e.By != Team.None || e.Path != null || behind && e.Works) continue; double until = i + 1 < day_.Length ? day_[i + 1].Leaves : 30;
                if (Taken(e.To, e.Leaves, until, room)) e.To = Beside(e.To, e.Leaves, until, room, p.Seed + day * 7 + i);
                Claim(e.To, e.Leaves, until, room);
            }
        }

        // A step of less than a metre is no walk at all, so whoever is to move from where they stand goes at least that far.
        Point Beside(Point to, double from, double until, double room, int number, double least = 0)
        {
            if (ground == null || !ground.Streets.Knows(to)) ground = r.Places.FirstOrDefault(s => s.Streets.Knows(to));
            bool open = ground == null || ground.Streets.Open(to);
            for (int k = 0; k < 48; k++)
            {
                double reach = room * (1.05 + 0.28 * k), a = 2 * Math.PI * World.Own(number, k, 33), d = Math.Max(least, reach * (0.72 + 0.28 * World.Own(number, k, 34))); var q = new Point(to.X + d * Math.Cos(a), to.Y + d * Math.Sin(a));
                if (r.Land.Wet(q) && !r.Land.Wet(to)) continue;
                // On open ground if the spot they were making for is open; on a floor that is going up they may stay on it.
                if (ground != null && ground.Streets.Knows(q) && !ground.Streets.Open(q) && (open || d > 3.5)) continue;
                if (!Taken(q, from, until, room)) return q;
            }
            return to;
        }
    }
    static bool Sells(Job job) => job is Job.Baker or Job.Butcher or Job.Grocer or Job.Tailor or Job.Shoemaker or Job.Smith or Job.Chandler or Job.Potter or Job.Brewer or Job.Joiner or Job.Weaver or Job.Tanner;

    int _trolls;

    // Camps a stranger has come near today, and what each troll there that is no warrior has made of it.
    readonly HashSet<int> _roused = new(), _cornered = new(), _stays = new(), _ran = new();
    /// <summary>True if this troll has run from a stranger at its camp this day, and true if it has stayed by its hut.</summary>
    public bool HasRun(int troll) => _ran.Contains(troll);
    public bool StaysBy(int troll) => _stays.Contains(troll);
    /// <summary>
    /// A camp takes notice of a stranger who comes near. The warriors are what they are. Each of the others stays by its hut or makes
    /// off away from the stranger, the young with them, as its own mettle has it. Those who stayed take up what lies to hand once
    /// the stranger is among the huts. When the stranger has gone, the others come back.
    /// </summary>
    void Rouse()
    {
        var r = Realm;
        foreach (var c in r.Clans)
        {
            if (!c.Living || c.Folk) continue; Settler? near = null; double far = Realm.CampWakes;
            foreach (var w in r.Settlers) if (w.Health > 0 && w.StoodOn == r.Day && w.Stood is { } at && Map.Distance(at, c.Camp) is var d && d < far) { far = d; near = w; }
            if (near == null)
            {
                if (!_roused.Remove(c.Id)) continue; _cornered.Remove(c.Id);
                for (int k = 0; k < c.Members.Count; k++) { int id = c.Members[k]; _stays.Remove(id); if (_ran.Remove(id) && _beings.TryGetValue(id, out var back)) back.Day.Enqueue(new Errand { Leaves = _hour + 1, To = LairOf(c, k), Inside = true }); }
                continue;
            }
            if (far < Realm.CampCornered) _cornered.Add(c.Id); else _cornered.Remove(c.Id);
            if (!_roused.Add(c.Id)) continue; _stirred = true;
            double coming = r.Menace(near); var stand = r.Stand(c.Id, coming, -1, near); var from = near.Stood!.Value; double away = Math.Atan2(c.Camp.Y - from.Y, c.Camp.X - from.X);
            for (int k = 0; k < c.Members.Count; k++)
            {
                int id = c.Members[k]; var p = r.Souls[id]; if (p.Calling == Job.Warrior && p.Years(r.Day) >= 14 || c.Lurk?.Members.Contains(id) == true || !_beings.TryGetValue(id, out var b)) continue;
                var hut = LairOf(c, k); b.Day.Clear();
                if (stand.Contains(id)) { _stays.Add(id); b.Day.Enqueue(new Errand { Leaves = _hour, To = r.Near(hut, 2.5, p.Seed), Inside = false }); }
                else { _ran.Add(id); double a = away + (World.Own(p.Seed, r.Day, 77) - 0.5) * 1.6, off = 220 + 260 * World.Own(p.Seed, r.Day, 78); b.Day.Enqueue(new Errand { Leaves = _hour, To = new(c.Camp.X + off * Math.Cos(a), c.Camp.Y + off * Math.Sin(a)), Inside = false }); }
            }
        }
    }

    /// <summary>A troll's day: out after food, about the camp, or by the road they are watching.</summary>
    void TrollDay(Clan c, int number, int day)
    {
        var p = Realm.Souls[c.Members[number]]; double R(int n) => World.Own(p.Seed, day, 60 + n); var hut = LairOf(c, number);
        if (!_beings.TryGetValue(p.Id, out var b)) _beings[p.Id] = b = new Being { At = p.Doing == Doing.Travel ? p.At : hut, Hidden = p.Doing != Doing.Travel }; else b.Day.Clear();
        b.Pace = 2100 + 500 * p.Nature.Brisk; double at = 6 + 4 * R(1);
        void Go(double leaves, Point to, bool inside, bool works = false) => b.Day.Enqueue(new Errand { Leaves = at = Math.Max(at, leaves), To = to, Inside = inside, Works = works });
        if (p.Doing == Doing.Travel) { if (Map.Distance(b.At, p.At) > 3) Go(at, p.At, false); return; }
        if (p.Doing == Doing.Forage) { Go(at, p.At, false, true); Go(at + 3 + 5 * R(2), hut, true); }
        for (int i = 0; i < 2; i++) { Go(at + 0.5 + 2.5 * R(3 + i), Realm.Near(c.Camp, 16, p.Seed + day * 3 + i), false); Go(at + 0.6 + 2 * R(5 + i), hut, true); }
    }

    /// <summary>Whoever fights today drops what they are at and goes, stands in line with the rest, and goes home after. The others bar their doors.</summary>
    void Muster(Fight x, int day, bool again = false)
    {
        var r = Realm; var place = r.Places[x.Place]; bool away = Map.Distance(x.At, place.Centre) > place.Streets.Reach + 200; var in_ = new HashSet<int>(x.Trolls.Concat(x.Defenders));
        if (!again) Side_(x.Trolls, 1); Side_(x.Defenders, -1);
        if (!away)
            foreach (int k in place.Families) foreach (int id in r.Families[k].Members)
                if (!in_.Contains(id) && _beings.TryGetValue(id, out var b) && r.Souls[id].Doing != Doing.Travel)
                {
                    var rest = b.Day.Where(e => e.Leaves < x.Hour - 1.3).ToList(); b.Day.Clear(); foreach (var e in rest) b.Day.Enqueue(e);
                    b.Day.Enqueue(new Errand { Leaves = x.Hour - 1.3 + 0.4 * World.Own(id, day, 96), To = r.HomeOf(r.Families[k]), Inside = true, Says = "The bell rings. Bars the door" });
                }

        void Side_(IReadOnlyList<int> side, int sign)
        {
            int files = Math.Clamp((int)Math.Ceiling(Math.Sqrt(side.Count * 3)), 3, 24); double gap = sign > 0 ? 2.6 : 1.5, c = Math.Cos(x.Facing), s = Math.Sin(x.Facing);
            for (int i = 0; i < side.Count; i++)
            {
                int id = side[i]; var p = r.Souls[id]; bool troll = p.Clan >= 0, band = troll || p.Gang >= 0; double depth = sign * (1.3 + i / files * gap + 0.5 * World.Own(id, day, 97)), across = (i % files - (Math.Min(files, side.Count) - 1) / 2.0) * gap + 0.7 * (World.Own(id, day, 98) - 0.5);
                var spot = new Point(x.At.X + c * depth - s * across, x.At.Y + s * depth + c * across); var home = p.Clan >= 0 ? r.Clans[p.Clan].Camp : p.Gang >= 0 ? r.Clans[p.Gang].Camp : r.HomeOf(r.Families[p.Family]);
                if (!_beings.TryGetValue(id, out var b)) _beings[id] = b = new Being { At = troll && Map.Distance(home, x.At) > 100 ? home : troll ? spot : home, Hidden = true, Pace = Map.WalkMetresPerHour };
                bool march = troll && Map.Distance(b.At, x.At) > 900; if (march) b.Pace = Map.WarbandMetresPerHour * 1.15; double strolls = b.Pace, goes = march ? b.Pace : Math.Max(b.Pace, Map.WalkMetresPerHour);       // to a fight they hurry
                double far = Map.Distance(b.At, x.At) > 300 ? TownPlan.Length(r.Way(b.At, x.At)) : 300, leaves = Math.Max(0.5, x.Hour - 0.35 - far / goes);
                var rest = b.Day.Where(e => !march && e.Leaves < leaves - 1).ToList(); b.Day.Clear(); foreach (var e in rest) b.Day.Enqueue(e);
                b.Day.Enqueue(new Errand { Leaves = leaves, Pace = goes, To = spot, Faces = new(spot.X - sign * c * 5, spot.Y - sign * s * 5), Says = away ? band ? "Stands against those who have come for them" : r.Clans[x.Clan].Folk ? "Marches out against the robbers" : "Marches out against the trolls" : "Takes what is to hand and goes to stand against the trolls" });
                if (x.Fallen.Contains(id)) continue;
                b.Day.Enqueue(new Errand { Leaves = x.Hour + 1 + 0.4 * World.Own(id, day, 99), Pace = strolls, To = home, Inside = true, Says = "Goes home, alive" });
            }
        }
    }

    /// <summary>From one stall's middle to the next in a row, to the one facing it across the way, and to the one behind it, back to back.</summary>
    public const double StallApart = 2.6, StallAcross = 5.2, StallBehind = 3.2;

    /// <summary>
    /// Where somebody sets up their stall this morning. Whoever finds their usual place free and next to a neighbour who is selling today takes it
    /// again. The rest go where the buyers are: beside a stall, in its row, across the way from one front to front, or behind one back to back,
    /// and rather in the thick of the market than at the far end of a long row. Nobody keeps a place for a neighbour who has stayed at home.
    /// With nowhere of their own and nobody to stand beside, they go to the edge of the ground people tread and face it. So rows grow outward
    /// from the first stall, double up, and break where a house or the well is in the way. A few households keep to themselves in a corner of
    /// their own, and others join them there.
    /// </summary>
    Counter? SetUp(Settlement s, int family, Ware sells, int day, HashSet<int>? coming = null)
    {
        // Those who stand already, and the usual places of those who are on their way: everybody knows whose they are.
        var key = (s.Id, family); var stand = new List<(int Family, Point At, double Facing)>();
        foreach (var (k, o) in _pitches) if (k.Place == s.Id && k.Family != family && (o.Day == day || coming != null && coming.Contains(k.Family) && !stand.Exists(x => Map.Distance(x.At, o.At) < StallApart - 0.15))) stand.Add((k.Family, o.At, o.Facing));
        bool apart = World.Own(family, 2, 75) < 0.12, usual = _pitches.TryGetValue(key, out var had) && StallFits(s, had.At, had.Facing, stand, StallApart - 0.15);
        // Next to somebody, or one place along from them, or facing them across the way.
        bool joined = usual && (apart || stand.Count == 0 || stand.Exists(o => Map.Distance(o.At, had.At) is var d && (d < 2 * StallApart + 0.6 || d < StallAcross + 0.8 && Math.Cos(o.Facing - had.Facing) < -0.7)));
        var spot = joined ? (had.At, had.Facing) : (apart ? Corner(s, family, stand, 1.5 * StallAcross, 40) : null) ?? Beside(s, family, stand) ?? (usual ? (had.At, had.Facing) : Corner(s, family, stand, StallApart - 0.15));
        if (spot is not { } found) return null;
        _pitches[key] = (found.At, found.Facing, day); return new Counter(found.At, found.Facing, sells, family, Grocer: Realm.Families[family].Members.Exists(i => Realm.Souls[i].Calling == Job.Grocer));
    }

    /// <summary>True if a stall could stand here facing so: on open ground, clear of the well, of houses and of the other stalls, with room in front for buyers and behind for whoever minds it.</summary>
    bool StallFits(Settlement s, Point p, double facing, List<(int Family, Point At, double Facing)> others, double clear)
    {
        double cos = Math.Cos(facing), sin = Math.Sin(facing); var front = new Point(p.X + 2.2 * cos, p.Y + 2.2 * sin); var back = new Point(p.X - 1.1 * cos, p.Y - 1.1 * sin);
        if (Map.Distance(p, s.Centre) < 4 || Map.Distance(front, s.Centre) < 1.5 || !s.Streets.Open(p) || s.Streets.OnPlot(p, 1.6) || Realm.Land.Wet(p) || !s.Streets.Open(front) || s.Streets.OnPlot(front, 0.4)) return false;
        foreach (var o in others)
        {
            if (Map.Distance(o.At, p) < clear || Map.Distance(o.At, front) < 1.9 || Map.Distance(o.At, back) < 1.3) return false;
            double oc = Math.Cos(o.Facing), os = Math.Sin(o.Facing);
            if (Map.Distance(new Point(o.At.X - 1.1 * oc, o.At.Y - 1.1 * os), p) < 1.3) return false;             // on top of whoever minds that one
            double along = (p.X - o.At.X) * oc + (p.Y - o.At.Y) * os, across = -(p.X - o.At.X) * os + (p.Y - o.At.Y) * oc;
            if (along > 0.5 && along < StallAcross - 0.6 && Math.Abs(across) < StallApart - 0.3) return false;      // before their counter, where their buyers stand
        }
        return true;
    }

    /// <summary>The best place next to a stall: at either end of its row, across the way from it, or behind it. Off the trodden way with the front on it, near the well and in the thick of the stalls, and each household with its own leaning.</summary>
    (Point At, double Facing)? Beside(Settlement s, int family, List<(int Family, Point At, double Facing)> others)
    {
        (Point At, double Facing)? best = null; double least = double.MaxValue; if (others.Count == 0) return null;
        var thick = new Point(others.Average(o => o.At.X), others.Average(o => o.At.Y));
        foreach (var o in others)
        {
            double cos = Math.Cos(o.Facing), sin = Math.Sin(o.Facing);
            for (int slot = 0; slot < 4; slot++)
            {
                double own = World.Own(family, o.Family * 3 + slot, 77), wob = World.Own(family, o.Family * 3 + slot, 78) - 0.5;
                // Not to the inch: a hand further forward or back, a little askew.
                Point p = slot == 2 ? new(o.At.X + StallAcross * cos - 0.5 * wob * sin, o.At.Y + StallAcross * sin + 0.5 * wob * cos)
                    : slot == 3 ? new(o.At.X - StallBehind * cos - 0.3 * wob * sin, o.At.Y - StallBehind * sin + 0.3 * wob * cos)
                    : new(o.At.X - (slot == 0 ? 1 : -1) * StallApart * sin + 0.3 * wob * cos, o.At.Y + (slot == 0 ? 1 : -1) * StallApart * cos + 0.3 * wob * sin);
                double facing = o.Facing + (slot >= 2 ? Math.PI : 0) + 0.1 * wob;
                if (!StallFits(s, p, facing, others, StallApart - 0.15)) continue;
                double felt = 14 * Math.Min(1, Realm.Tread.At(p)) - 5 * Math.Min(1, Realm.Tread.At(new(p.X + 2.6 * Math.Cos(facing), p.Y + 2.6 * Math.Sin(facing)))) + 0.25 * Map.Distance(p, s.Centre) + 0.5 * Map.Distance(p, thick) + 2 * own;
                if (felt < least) { least = felt; best = (p, facing); }
            }
        }
        return best;
    }

    /// <summary>A place of one's own on the square, or along the lanes if the square is full: off the trodden way and facing it, so far from any other stall.</summary>
    (Point At, double Facing)? Corner(Settlement s, int family, List<(int Family, Point At, double Facing)> others, double clear, int tries = 90)
    {
        (Point At, double Facing)? best = null; double least = double.MaxValue;
        for (int i = 0; i < tries && (i < 40 || best == null); i++)
        {
            double a = 2 * Math.PI * World.Own(family, i, 71), r = 4 + Math.Max(1, s.Streets.SquareAt(a) - 6) * World.Own(family, i, 72) + Math.Max(0, i - 30) * 0.8 * World.Own(family, i, 74); var p = new Point(s.Centre.X + r * Math.Cos(a), s.Centre.Y + r * Math.Sin(a));
            // The front looks at where most people pass, and at the well where the grass is the same all round.
            double facing = Math.Atan2(s.Centre.Y - p.Y, s.Centre.X - p.X), most = Math.Min(1, Realm.Tread.At(new(p.X + 3 * Math.Cos(facing), p.Y + 3 * Math.Sin(facing)))) + 0.05;
            for (int k = 0; k < 12; k++) { double b = k * Math.PI / 6, worn = Math.Min(1, Realm.Tread.At(new(p.X + 3 * Math.Cos(b), p.Y + 3 * Math.Sin(b)))); if (worn > most) { most = worn; facing = b; } }
            facing += (World.Own(family, 3, 73) - 0.5) * 0.3;
            if (!StallFits(s, p, facing, others, clear)) continue;
            double felt = 14 * Math.Min(1, Realm.Tread.At(p)) - 4 * most + 0.2 * r; if (felt < least) { least = felt; best = (p, facing); }
        }
        return best;
    }

    /// <summary>What a family's members do with their hours. The day's work is known by now; when they rise, whom they call on and how long they stay is their own.</summary>
    void Plan(Family f, int day, List<Counter> counters, Dictionary<int, Counter> minding, ILookup<int, Family> shops)
    {
        var r = Realm; var s = r.Places[f.Place]; var home = r.HomeOf(f); bool feast = day % 7 == Realm.MarketDay(s.Market), winter = day % World.DaysPerYear >= 90; var h = Hearth(f, day);
        // One of them does the buying, and one fetches the water.
        bool near = s.Market.Seat == s.Id; _stalls = near ? counters.Where(k => Map.Distance(k.At, s.Centre) < 60).ToList() : new();
        bool market = near || f.Marketed == day && Map.Distance(s.Centre, r.Places[s.Market.Seat].Centre) < 9000; int buyer = -1, water = -1, grown = -1; double b0 = 9, w0 = 9, g0 = 9;
        foreach (int id in f.Members)
        {
            var p = r.Souls[id]; if (p.Sick || r.Away(p) || r.OnHire(id) || f.Went?.Who == id || f.Trip?.Who == id || minding.ContainsKey(id)) continue; int age = p.Years(day);
            double idle = (p.Doing == Doing.Rest ? 0 : p.AtHome ? 1 : 2) + World.Own(p.Seed, day, 74); if (age >= 14 && idle < b0) { b0 = idle; buyer = id; } if (age is >= 14 and < 70 && idle < g0 && !r.NightWatch(p, day)) { g0 = idle; grown = id; } if (age is >= 8 and < 75 && idle - (age < 14 ? 1 : 0) < w0) { w0 = idle - (age < 14 ? 1 : 0); water = id; }
        }
        if (!market || World.Own(f.Id, day, 75) > 0.8) buyer = -1;
        // With the cart it is one of the grown who goes for it.
        var well = f.WaterFrom != Spring.None && f.WaterFar < 1600 ? f.WaterAt : s.Works.Exists(w => w.Plan == "well" && w.Done) ? s.Centre : s.Lie.Far[(int)Haunt.Water] < 900 ? s.Lie.At[(int)Haunt.Water] : s.Centre; if (grown >= 0 && Realm.HasTheCart(f, day) < 0) { r.ToTheWater(f, grown, Map.Distance(home, well)); if (Realm.HasTheCart(f, day) == grown) water = grown; }
        foreach (int id in f.Members)
        {
            var p = r.Souls[id]; if (r.Away(p) && !(p.JailedOn == day && p.LastCaught == day)) continue; double R(int n) => World.Own(p.Seed, day, 80 + n);
            int age = p.Years(day); var who = p.Nature;
            if (!_beings.TryGetValue(id, out var b)) { _beings[id] = b = new Being { At = home, Hidden = true }; if (f.CameBy is { Count: > 1 } road) { double all = TownPlan.Length(road), from = Math.Max(0, all - 2600); b.At = TownPlan.Along(road, from); b.Day.Enqueue(new Errand { Leaves = 9 + R(0), Path = road, From = from, Until = all, To = s.Centre, Cart = p.Grown(day) && !p.Woman, Says = $"Comes down the road to {s.Name}" }); b.Day.Enqueue(new Errand { Leaves = 9 + R(0), To = home, Inside = true, Says = r.HomeOf(f) == home && f.Home == null ? "Pitches the tent" : "Comes to the house" }); } }
            // Whatever yesterday left undone is dropped, unless they are on their way.
            else b.Day.Clear();
            b.Pace = DayPace * (0.88 + 0.3 * who.Brisk) * (age is < 10 or > 60 ? 0.8 : 1);
            double wake = 5 + 2.6 * (1 - who.Early) + 0.7 * R(1) + (winter ? 0.7 : 0), quits = 15.2 + 2.6 * who.Diligent + 0.8 * R(2) - (winter ? 0.8 : 0), at = wake;
            void Go(double leaves, Point to, bool inside, string says, bool works = false, Point? faces = null, Pose pose = Pose.None, bool logs = false) { at = Math.Max(at, leaves); b.Day.Enqueue(new Errand { Leaves = at, Logs = logs, To = to, Inside = inside, Works = works, Faces = faces, Says = says, Pose = pose }); }
            // Home is the fireside: within doors for whoever has a roof, and by the fire before the tent for whoever has not.
            Point seat = default; void Home(string says, bool logs = false) => Go(at, seat, !h.Out, says, faces: h.Fire, pose: h.Out ? Pose.Sits : Pose.None, logs: logs);
            if (r.Follows(id) != null) continue;
            if (r.EscortOf(id) is { } cart) { var drives = r.Souls[cart.Trip?.Who ?? cart.Went?.Who ?? cart.Members[0]]; Road(b, cart, id, Hours(drives, day, winter).Wake, home, 1 + id % 3); continue; }
            if (r.TrodToday(id) is { } trod)
            {
                // On the road for reasons of their own: the day's stretch of it, and then a roof where it ends.
                b.Pace = Math.Max(1050, (trod.To - trod.From) / 9.5); bool home_ = trod.Toward == f.Place && r.Abroad(id) == null;
                Along(b, new List<Point>(trod.Path), trod.From, trod.To, wake + 0.5, false, home_ || trod.Toward == f.Place ? $"Is on the road home to {s.Name}" : $"Is on the road to {r.Places[trod.Toward].Name}", HoldupOf(id));
                if (home_) b.Day.Enqueue(new Errand { Leaves = wake + 0.5, To = home, Inside = true, Says = "Is home from the road" }); else if (r.Abroad(id) is { Stays: >= 0 }) b.Day.Enqueue(new Errand { Leaves = wake + 0.5, To = Bed(r.Places[trod.Toward], p), Inside = true, Says = $"Is staying in {r.Places[trod.Toward].Name}" });
                else if (trod.To < TownPlan.Length(trod.Path) - 1) Benighted(b, p, TownPlan.Along(trod.Path, trod.To), wake + 0.5, false, true, r.Abroad(id)?.BedDay >= r.Day - 1);
                continue;
            }
            if (r.RodeToday(id) is { } run)
            {
                // In a wagon: by it until it goes, the day's stretch of the way, and then where it draws up. The driver and whoever rides keep the same way and pace, so they stay together.
                var way = run.C.Path!; var from = TownPlan.Along(way, run.From); string to = r.Places[run.Toward].Name; double walks = b.Pace; byte bench = (byte)(1 + run.Seat);
                // Until the driver is on the bench the wagon stands as it stood overnight (Dealings.Wagons); they walk to it, and so does whoever rides.
                // What is seen of somebody is told hour by hour, so they are up on the bench on the stroke of the hour it goes, and by the wagon on foot before that.
                // Whoever lives far off sets out early enough, and hurries if there is no other way: the wagon and all in it go on the hour.
                double far_ = TownPlan.Length(r.Way(b.At, from)), leaves_ = Math.Clamp(run.Hour - 0.3 - far_ / walks, 0.1, run.Hour - 1.5);
                if (run.From <= 0) b.Day.Enqueue(new Errand { Leaves = leaves_, To = from, Pace = Math.Max(walks, far_ / (run.Hour - 0.2 - leaves_)), Says = run.Seat == 0 ? "Goes to the wagon" : $"Goes to the wagon for {to}" });
                b.Day.Enqueue(new Errand { Leaves = run.Hour, To = from, Coach = bench, Faces = TownPlan.Along(way, run.From + 6), Says = run.Seat == 0 ? $"Waits on the bench for whoever rides to {to}" : $"Sits in the wagon to {to}" });
                b.Day.Enqueue(new Errand { Leaves = run.Hour, Path = new List<Point>(way), From = run.From, Until = run.To, Coach = bench, Pace = run.Pace, Says = run.Seat == 0 ? $"Drives the wagon to {to}" : $"Rides in the wagon to {to}" });
                // There, everybody gets down, on the stroke of an hour as they got up, and the wagon stands unhitched: home, or to a bed for the night.
                if (run.To >= run.C.Metres - 1)
                {
                    bool back = run.Seat == 0 ? run.Toward == run.C.Home : r.Abroad(id) == null; var stays = r.Places[r.Abroad(id)?.To ?? run.Toward];
                    b.Day.Enqueue(new Errand { Leaves = Math.Ceiling(run.In), To = back ? home : Bed(stays, p), Inside = true, Pace = walks, Says = back ? "Is home from the road" : $"Is staying in {stays.Name}" });
                }
                continue;
            }
            if (r.Abroad(id) is { } far) { if (far.Stays >= 0) b.Day.Enqueue(new Errand { Leaves = wake + 0.5, To = Bed(r.Places[far.To], p), Inside = true, Says = $"Is staying in {r.Places[far.To].Name}" }); continue; }
            if (f.Went is { } went && went.Who == id || f.Trip?.Who == id && f.Trip.Packed && !(f.Trip.Stays >= 0 && minding.ContainsKey(id))) { Road(b, f, id, wake, home); continue; }
            if (p.Sick) { Go(wake, home, true, "Lies sick at home", pose: Pose.Sleeps); continue; }
            if (age < 5) { Small(f, p, b, h, id, age, day, winter); continue; }
            seat = Seat(h, id); bool watch = r.NightWatch(p, day);
            // The day begins at the fire, with something to eat.
            if (!watch) Breakfast(b, h, id, wake, ref at);

            if (id == water) { if (OutWithTheCart(b, f, id, at + 0.1, well, day)) { Go(at + 0.1, Map.About(well, 2.2, p.Seed + day), false, "Fills the barrel on the cart", faces: well, pose: Pose.Reaches); at = Math.Max(at, wake + 0.6) + 0.15 + Map.Distance(home, well) / b.Pace / Realm.CartPace(f.HaulsBy, 0); HomeWithTheCart(b, f, at, "Brings water home on the cart"); } else { Go(at + 0.1, Map.About(well, 2.2, p.Seed + day), false, "Goes for water", faces: well); at += 0.05 + 0.1 * R(3); } Home(""); }
            if (p.WoodOn == day && s.Lie.WoodCell >= 0) { var tree = r.Near(Land.Middle(s.Lie.WoodCell), 14, p.Seed + day); Go(at + 0.1, tree, false, "Goes to the woods for an armful of firewood", pose: Pose.Chops); at += 0.25 + Map.Distance(home, tree) / Math.Max(500, b.Pace); Home("Comes home with firewood", true); at += Map.Distance(home, tree) / Math.Max(500, b.Pace); }
            if (feast && age > 6 && !winter | R(4) < 0.7 && s.Works.FirstOrDefault(w => w.Plan == "chapel" && w.Done) is { } chapel && R(5) < 0.75 - 0.4 * who.Restless) { Go(8.6 + 0.6 * R(6), chapel.Place.At, true, "Goes to chapel"); at += 1.2; }

            if (!watch && s.Takings.Count > 0 && s.Takings[^1] is { } took && took.Day == day && took.Who == id) { at = Math.Max(at + 0.2, 9.5); Go(at, s.AtChest, s.ChestIn >= 0, "Takes money from the village's chest", false, s.ChestAt, Pose.Talks); at += 0.5; }
            else if (!watch && s.ChestDay > 0 && (s.TaxedOn != day || s.Collector != id && s.Escort != id) && r.Keeping(s) == id) { at = Math.Max(at + 0.2, 9.2); Go(at, s.AtChest, s.ChestIn >= 0, $"Looks to {s.Name} for {r.Souls[s.Leader].Name}", false, s.ChestAt, Pose.Talks); at += 1; }
            // Whoever buys a right does it at the seller's door first thing. Whoever is caught without one is stopped at their work.
            if (!watch && !r.Collects(s, id) && s.RightCalls(day) is { Count: > 0 } calls)
            {
                int buys = calls.Count(c => !c.Caught && !c.Pulls && c.By == id), turn = 0;
                if (buys > 0) { var (door, before) = r.StandsFor(calls.First(c => !c.Caught && !c.Pulls && c.By == id), id); Go(8.6, door, false, "Sells rights to the village's ground at the door", false, before, Pose.Talks); at = Math.Max(at, 9.8 + 0.3 * buys); }
                foreach (var c1 in calls)
                {
                    if (c1.Pulls) { if (c1.Who == id || c1.By == id) { var (by1, wall) = r.StandsFor(c1, id); Go(Math.Max(at, 10), by1, false, "Pulls down what was built without leave", false, wall, Pose.Hammers); at = Math.Max(at + 2, 13); } continue; }
                    if (!c1.Caught) turn++; if (c1.Who != id && (!c1.Caught || c1.By != id)) continue; var (own1, their) = r.StandsFor(c1, id);
                    if (!c1.Caught) { Go(8.8 + 0.3 * turn, own1, false, c1.What == "building" ? $"Goes to {r.Souls[c1.By].Name} for leave to build" : $"Goes to {r.Souls[c1.By].Name} to buy the {c1.What} right", false, their, Pose.Talks); at += 0.4; continue; }
                    if (c1.Who == id) { Go(at + 0.3, own1, false, c1.What == "building" ? "Builds without leave" : $"Goes to work without the {c1.What} right", true, Map.About(own1, 3, p.Seed + day)); Go(11, own1, false, "", false, their, Pose.Talks); }
                    else Go(10.2, own1, false, c1.What == "building" ? $"Goes after {r.Souls[c1.Who].Name}, who builds without leave" : $"Goes after {r.Souls[c1.Who].Name}, who has no {c1.What} right", false, their, Pose.Talks);
                    at = Math.Max(at + 0.5, 11.6);
                }
            }
            void Called(bool night)
            {
                int n = 0; foreach (var c in r.Calls) if (c.Who == id && c.Hour >= Realm.ByNight == night && n++ < 3) { var from = n == 1 ? home : b.At; Go(Math.Max(at, c.Hour), Map.About(c.At, 1.5, p.Seed + day + n), false, c.Says, false, c.At, Pose.Talks); at += 0.6 + 1.3 * Map.Distance(from, c.At) / b.Pace; }
                if (n > 0 && night) Home("");
            }
            if (!watch && age >= 14) Called(false);
            // Whoever goes round for the tax calls at every door in turn, and brings what they were given to whoever leads the place.
            if (s.TaxedOn == day && (s.Collector == id || s.Escort == id) && s.TaxCalls.Count > 0)
            {
                // A guard who goes with them leaves each door when they do, and stands a step behind.
                bool beside = s.Escort == id; double walk = s.Escort >= 0 ? Map.WalkMetresPerHour * 0.8 : b.Pace; at = s.Escort >= 0 ? Math.Max(at, 9) : Math.Max(at + 0.2, 8.5); var last = r.HomeOf(r.Families[r.Souls[s.Collector].Family]);
                Point By(Point p, Point faces) { double far = Map.Distance(p, faces); return !beside || far < 0.1 ? p : new(p.X + (p.X - faces.X) / far * 0.5 - (p.Y - faces.Y) / far * 1.2, p.Y + (p.Y - faces.Y) / far * 0.5 + (p.X - faces.X) / far * 1.2); }
                for (int k = 0; k < s.TaxCalls.Count && at < 19; k++) { var c0 = s.TaxCalls[k]; Go(at, By(c0.At, c0.Faces), false, k > 0 ? "" : beside ? $"Goes with {r.Souls[s.Collector].Name} for the tax" : "Goes from door to door for the tax", false, c0.Faces, Pose.Talks); at += 0.1 + 1.3 * Map.Distance(last, c0.At) / walk; last = c0.At; }
                if (s.ChestDay > 0) Go(at, s.ChestIn < 0 ? By(s.AtChest, s.ChestAt) : beside ? r.TownHall(s)?.Place.At ?? s.AtChest : s.AtChest, s.ChestIn >= 0, "Puts what was gathered into the village's chest", false, s.ChestAt, Pose.Talks); else Go(at, r.HomeOf(r.Families[r.Souls[s.Leader].Family]), true, $"Takes what was gathered to {r.Souls[s.Leader].Name}"); at += 0.3; Home("Comes home");
            }
            else if (minding.TryGetValue(id, out var c))
            {
                var behind = new Point(c.At.X - 1.1 * Math.Cos(c.Facing), c.At.Y - 1.1 * Math.Sin(c.Facing)); var brings = OutWithTheCart(b, f, id, at + 0.1 + 0.4 * R(7), behind, day);
                Go(at + 0.2 + 0.5 * R(7), behind, false, $"Sets up the stall with {c.Sells.ToString().ToLowerInvariant()}", true, new(c.At.X + 3 * Math.Cos(c.Facing), c.At.Y + 3 * Math.Sin(c.Facing)));
                at = Math.Max(at + 4, 13.5 + 3 * who.Diligent + R(8)); if (f.Trip?.Who == id) { var night = Night(f.Trip, p); Go(at, night.At, night.Inside, night.Says); if (!night.Inside) Rough(b, p, night.At, at, "Sleeps under the cart"); continue; } if (brings) HomeWithTheCart(b, f, at, "Packs up and goes home"); Home(brings ? "" : "Packs up and goes home");
            }
            else if (age < 14) { bool ate = false; double until = h.Supper - 0.6 - R(8); for (int g = 0; g < 9 && at < until; g++) { if (!ate && at > h.Noon - 1.2) { Go(Math.Max(at, h.Noon), seat, !h.Out, "Comes in to eat", faces: h.Fire, pose: Pose.Eats); at += 0.25 + 0.2 * R(9); ate = true; Home(""); } Go(at + (0.2 + 1.5 * R(10 + g)) * (winter ? 2 : 1), Playground(s, p, home, day, g), false, "Plays outside", pose: Pose.Plays); at += (0.5 + 1.8 * R(120 + g)) * (winter ? 0.6 : 1); if (at >= until || R(130 + g) < 0.25 + 0.4 * (1 - who.Restless) + (winter ? 0.3 : 0)) Go(at, seat, !h.Out, "", faces: h.Fire, pose: h.Out ? Pose.Sits : R(150 + g) < 0.3 + 0.5 * who.Restless ? Pose.Plays : Pose.None); } }
            else if (watch) { var stand = r.PostOf(s, id); Go(wake, home, true, "Comes off the night watch", pose: Pose.Sleeps); Go(18.5 + 1.5 * R(7), stand?.At ?? p.At, false, stand != null ? "Keeps the night watch on the road in" : "Goes on the night watch", true, stand?.Looks ?? Map.About(p.At, 9, p.Seed + day)); continue; }
            else if (p.Doing == Doing.Travel) Go(at + 0.4 + 1.5 * R(7), Out(s, s.Centre, 16, p.Seed + day), false, f.Trip?.Who == id ? "Makes ready for the road" : "Waits by the well for the others who will march", faces: s.Centre);
            else if (p.Doing != Doing.Rest)
            {
                string what = p.Doing switch { Doing.Forage => p.Acting == Job.Fisher ? "Goes fishing for supper" : "Goes gathering, for want of food", Doing.CutWood => "Goes to the woods for timber", Doing.Build => "Works on the family's own house", Doing.Boon => "Lends a hand with what the place is building", _ => p.Acting == Job.Farmer ? "Goes to the fields" : $"Goes to work as {(Callings.Of(p.Acting) is { } l ? "aeiou".Contains(l.Name[0]) ? "an " + l.Name : "a " + l.Name : "a hand")}" };
                if (p.For >= 0 && r.Families[p.For] is { Gone: false } boss) what = $"Goes to {(p.Doing == Doing.CutWood ? "cut wood" : p.Acting == Job.Healer ? "sit with the sick" : p.Acting != Job.Farmer ? $"work as a {Callings.NameOf(p.Acting)}" : day % World.DaysPerYear < 30 ? "plough" : "harvest")} for the {r.NameOf(boss)} family";
                // Whoever an innkeeper has taken on for the day serves at their bar, through the evening as they do.
                if (p.For >= 0 && p.For != f.Id && p.Acting == Job.Innkeeper && r.Works.Find(w => w.Owner == p.For && w.Done && w.Plan is "inn" or "waystation") is { } tap) { Go(at + 0.5, tap.Place.At, true, $"Serves at the bar for the {r.NameOf(r.Families[p.For])} family", true); at = Math.Max(quits, 22.5); Home("Comes home"); }
                else if (p.AtHome) { var own = r.Works.Find(w => w.Owner == f.Id && w.Done && w.Plan is "windmill" or "inn" or "waystation" or "sawmill" or Realm.MintPlan); if (p.Acting == Job.Priest) own = s.Works.Find(w => w.Plan == "chapel" && w.Done); if (p.Acting == Job.Sawyer && own is { Plan: not "sawmill" }) own = null; if (own is { Plan: "inn" or "waystation" } && p.Acting != Job.Innkeeper) own = null; if (own is { Plan: "windmill" } && p.Acting != Job.Miller) own = null; if (own != null) { Go(at + 0.5, own.Place.At, true, own.Plan is "inn" or "waystation" ? "Keeps the bar at the inn" : what, true); at = own.Plan is "inn" or "waystation" ? Math.Max(quits, 22.5) : quits; Home("Comes home"); }       // an inn is kept through the evening, when its guests come else
                    {
                        // Whoever works at the door goes in now and then to the chest for what they need next, and comes out with it. Who has gone in stays in until the hour is out, so they go in at the end of one.
                        void Fetches(double until, (Point At, Point Faces) d) { if (HourSeconds >= 60 && !b.Day.Last().Inside) for (double turns = Math.Floor(at) + 1; turns + 0.1 < until; turns++) if (World.Own(p.Seed, day, 260 + (int)turns) < 0.6) { Go(turns - 0.06, seat, true, "", true); Go(turns, d.At, false, "", true, d.Faces); } }
                        // Work that needs no hearth is taken to the door for the light while the days are mild, by those who like to see who goes by.
                        // Timber is too long to saw in the house: a sawyer is out in the yard at it all day, whatever the season.
                        bool yard = p.Acting == Job.Sawyer; var door = !h.Out && (yard || !winter && !ByTheHearth(p.Acting) && R(53) < 0.25 + 0.6 * who.Sociable) ? Doorstep(f, id) : null; string by = what.StartsWith("Goes to work as ") ? what[16..] : "";
                        if (h.Out) Go(at + 0.2, seat, false, by != "" ? "Works by the tent as " + by : what, true, h.Fire); else if (door is { } d1 && (yard || R(54) < 0.7)) Go(at + 0.2 + 0.8 * R(55), d1.At, false, by != "" && !yard ? "Takes the work to the door for the light" : what, true, d1.Faces);
                        else Go(at + 0.2, seat, true, what, true);
                        if (door is { } d3) Fetches(Math.Min(h.Noon, quits), d3);        // within doors, at the bench of their trade
                        if (h.Noon > at + 0.5 && quits > h.Noon + 1) { Go(h.Noon, seat, !h.Out, "Eats at midday", faces: h.Fire, pose: Pose.Eats); at += 0.3 + 0.2 * R(52); NoonStroll(p, b, day, ref at); if (door is { } d2 && (yard || R(57) < 0.7)) { Go(at, d2.At, false, "Works at the door", true, d2.Faces); Fetches(quits, d2); } else Go(at, seat, !h.Out, "", true, h.Fire); }
                        at = Math.Max(at, quits); Home("");
                    }
                }
                else
                {
                    // Nobody works a day through on one spot: they move about the strip, the stand of trees or the site every quarter of an hour or so.
                    // A guard of a place afraid of strangers stands post where the road comes in, looking out along it.
                    var post = p.Acting == Job.Guard && p.Doing == Doing.Work ? r.PostOf(s, id) : null; var spot = post?.At ?? p.At; if (post != null) what = "Stands post on the road in";
                    var face = post?.Looks ?? Map.About(spot, 3, p.Seed + day); double reach = post != null ? 1.2 : p.Acting == Job.Farmer || p.Doing is Doing.Forage or Doing.CutWood ? 12 : 4; int n = 0;
                    // Whoever builds goes to where the next of the day's pieces belongs, and it goes up while they are at it.
                    var (raising, todays) = p.Acting == Job.Builder ? r.GoesUpToday(p.At) : default;
                    void About(double until) { if (todays is { Count: > 0 }) { for (int k = 0; k < todays.Count; k++) { double from = LivingWorld.Sim.Home.GoesUpAt(k - 1, todays.Count); if (LivingWorld.Sim.Home.GoesUpAt(k, todays.Count) <= at || Math.Max(at, from) + 0.05 >= until) continue; Go(Math.Max(at + 0.02, from), r.Beside(raising!, todays[k], p.Id) ?? spot, false, "", true, raising!.Pitch.On(todays[k].X, todays[k].Z)); } return; } while (at + 0.5 < until) { var to = Map.About(spot, reach, p.Seed + day * 31 + n); at += 0.2 + 0.3 * World.Own(p.Seed, day, 200 + n++); if (!r.Land.Wet(to)) Go(at, to, false, "", true, face); } }
                    if (p.NapOn == day) quits += Realm.NapHours; double sets = at + 0.3 + 0.5 * R(7);
                    // They set out in time to be there when the first piece goes up, and stay until the last.
                    if (todays is { Count: > 0 }) { quits = Math.Max(quits, LivingWorld.Sim.Home.BuildsUntil); sets = Math.Clamp(LivingWorld.Sim.Home.BuildsFrom - 1.3 * Map.Distance(home, spot) / Math.Max(500, b.Pace), Math.Min(at, 5.5), sets); }
                    if (todays is { Count: > 0 }) r.ToTheSite(f, id, Map.Distance(home, spot), todays.Count);
                    var hauls = post == null && OutWithTheCart(b, f, id, sets, spot, day);
                    Go(sets, spot, false, what, true, face); About(Math.Min(quits, todays is { Count: > 0 } ? LivingWorld.Sim.Home.Rests : 10.5)); Midday(p, b, h, id, day, quits, spot, face, ref at); About(quits); at = Math.Max(at, quits); if (hauls) HomeWithTheCart(b, f, at, "Brings the cart home"); Home(hauls ? "" : "Comes home", p.Doing == Doing.CutWood);
                }
            }
            // A day nobody needs them at work is their own, and there is always something about the house.
            else if (age >= 14 && !minding.ContainsKey(id) && p.Doing == Doing.Rest)
            {
                bool buys = id == buyer; Chores(f, p, b, h, s, id, age, day, winter, ref buys, ref at); if (near && !buys && id == buyer) buyer = -1;
            }
            if (id == buyer)
            {
                var town = r.Places[s.Market.Seat]; int looks = 1 + (int)(R(20) * 2.5 * (0.5 + who.Careful)); at = p.Doing != Doing.Rest && !p.AtHome ? Math.Max(at, quits) : Math.Max(wake + 0.8, near ? 8 + 6 * R(21) : 6.5 + R(21));
                var stalls = counters.Where(k => Map.Distance(k.At, town.Centre) < 60).ToList(); var open = shops[town.Id].ToList(); bool went_ = false;
                if (at < 17.5) for (int k = 0; k < looks; k++)
                {
                    int all = stalls.Count + open.Count; if (all == 0) break; int pick = (int)(R(22 + k) * all); string says = went_ ? "" : "Goes to buy what the family needs"; went_ = true;
                    if (pick < stalls.Count) { var st = stalls[pick]; double a = st.Facing + (R(26 + k) - 0.5); Go(at, new(st.At.X + 2.2 * Math.Cos(a), st.At.Y + 2.2 * Math.Sin(a)), false, says, false, st.At); at += 0.05 + 0.12 * R(30 + k); }
                    else { Go(at, r.HomeOf(open[pick - stalls.Count]), true, says); at += 0.1; }
                }
                if (went_) Home("");
            }
            // Supper, and then the evening is their own.
            Evening(f, p, b, h, s, id, age, day, feast, winter, ref at);
            if (!watch && age >= 14) Called(true);
        }
        // Whoever the day found out of doors with nothing to do goes home, and is not left standing where yesterday ended.
        foreach (int id in f.Members)
            if (_beings.TryGetValue(id, out var b) && b.Day.Count == 0 && !b.Hidden && f.Went?.Who != id && f.Trip?.Who != id && !minding.ContainsKey(id) && Map.Distance(b.At, home) > 1.5)
                b.Day.Enqueue(new Errand { Leaves = b.Going != null ? 0 : 5.5 + 2 * World.Own(r.Souls[id].Seed, day, 79), To = home, Inside = true, Says = b.Going != null ? "Is home from the road" : "Goes home" });
    }

    Point Out(Settlement s, Point from, double far, int number)
    {
        for (int i = 0; i < 5; i++) { double a = 2 * Math.PI * World.Own(number, i, 76), d = far * (0.25 + 0.75 * World.Own(number, i, 77)); var q = new Point(from.X + d * Math.Cos(a), from.Y + d * Math.Sin(a)); if (!Realm.Land.Wet(q) && s.Streets.Open(q)) return q; }
        double by = 2 * Math.PI * World.Own(number, 5, 76); return new(s.Centre.X + 3.4 * Math.Cos(by), s.Centre.Y + 3.4 * Math.Sin(by));
    }
    /// <summary>
    /// Where the dark finds somebody on the road. In at the inn if the day's reckoning gave them a bed there (<see cref="Realm.InnBy"/>),
    /// and else a few steps off the road, and down on the ground there at their bedtime: under the cart, if they drive one.
    /// </summary>
    void Benighted(Being b, Soul p, Point stop, double leaves, bool cart, bool came, bool bed)
    {
        var r = Realm;
        if (bed && r.InnBy(stop) is { } inn) { b.Day.Enqueue(new Errand { Leaves = leaves, To = inn.Place.At, Inside = true, Says = $"Stops for the night at {r.Places[inn.Settlement].Name}" }); return; }
        var beside = came ? r.Near(stop, 8, p.Seed + r.Day) : b.At;
        if (came) b.Day.Enqueue(new Errand { Leaves = leaves, To = beside, Cart = cart, Says = cart ? "Draws up beside the road for the night" : "Stops beside the road for the night" });
        Rough(b, p, beside, leaves, cart ? "Sleeps under the cart" : "Sleeps on the ground beside the road");
    }
    /// <summary>Down on the bare ground where they are, at their bedtime, for want of a bed: the poor sleep of whoever has none.</summary>
    void Rough(Being b, Soul p, Point at, double leaves, string says) =>
        b.Day.Enqueue(new Errand { Leaves = Math.Max(leaves, BedOf(p, Realm.Day, Realm.Day % World.DaysPerYear >= 90)), To = at, Says = says, Pose = Pose.Sleeps });

    /// <summary>Where a stranger sleeps in a place: at its inn, or in somebody's house.</summary>
    /// <summary>Where somebody away at a far market spends the night: with the household that took them in, at the inn, or by the cart on the market.</summary>
    (Point At, bool Inside, string Says) Night(Journey t, Soul p)
    {
        var r = Realm; var s = r.Places[r.Places[t.To].Market.Seat]; bool bed = t.BedDay >= r.Day - 1;
        if (bed && t.Host >= 0 && !r.Families[t.Host].Gone) return (r.HomeOf(r.Families[t.Host]), true, "Puts up for the night with a household");
        if (!bed) return (Map.About(s.Centre, 9, p.Seed), false, "Beds down under the cart");
        var inns = s.Families.Where(i => r.Families[i] is { Gone: false } x && x.Members.Exists(k => r.Souls[k].Calling == Job.Innkeeper)).ToList();
        return (inns.Count > 0 ? r.HomeOf(r.Families[inns[p.Seed % inns.Count]]) : Bed(r.Places[t.To], p), true, "Puts up for the night at the inn");
    }
    Point Bed(Settlement s, Soul p) => s.Works.FirstOrDefault(w => w.Plan is "inn" or "waystation" && w.Done) is { } inn ? inn.Place.At : s.Families.Count == 0 ? s.Centre : Realm.HomeOf(Realm.Families[s.Families[p.Seed % s.Families.Count]]);

    /// <summary>A trader's day: a stretch of road from morning till dusk, and then an inn if there is one near.</summary>
    void Road(Being b, Family f, int id, double wake, Point home, int behind = 0)
    {
        var r = Realm; var p = r.Souls[id]; double leaves = wake + 0.5 + 0.004 * behind; bool cart = behind == 0 && f.HasCart && f.Draws;
        if (f.Went is not { } w)
        {
            // Away at the far market they are where they found a bed: the household that took them in, the inn, or by the cart on the market.
            if (f.Trip is { Stays: >= 0 } t) { var night = Night(t, p); b.Day.Enqueue(new Errand { Leaves = 8, To = night.At, Inside = night.Inside, Says = "Waits for buyers" }); if (!night.Inside) Rough(b, p, night.At, 8, "Sleeps under the cart"); }
            return;
        }
        var from = TownPlan.Along(w.Path, w.From); b.Pace = Math.Max(1050, (w.To - w.From) / 9.5);
        double all = TownPlan.Length(w.Path); bool there = w.To >= all - 1;
        // Their own copy: the road itself may be moved while they are on it. Whoever stands a step or two off the road sets out from where they stand, and not from the road's own first stone.
        var road = new List<Point>(w.Path); double gone = w.From, until = Math.Min(all, w.To), lead = Map.Distance(b.At, from), shift = 0;
        if (lead > 3) b.Day.Enqueue(new Errand { Leaves = leaves, To = from, Cart = cart });
        else if (lead > 0.01 && until > gone + 0.01) { road = Part(w.Path, gone, until); road.Insert(0, b.At); until = until - gone + lead; gone = 0; shift = lead - w.From; }
        Along(b, road, gone, until, leaves, cart, behind > 0 ? "Walks beside the cart, and watches the trees" : f.Trip == null || f.Trip.Homeward ? $"Drives on toward {r.Places[f.Place].Name} and home" : $"Drives on toward {r.Places[f.Trip.To].Name}", HoldupOf(f.Went!.Value.Who), shift);
        if (f.Trip == null) b.Day.Enqueue(new Errand { Leaves = leaves, To = home, Inside = true, Says = "Is home from the road" });
        else if (there) b.Day.Enqueue(new Errand { Leaves = leaves, To = Bed(r.Places[f.Trip.To], p), Inside = true, Says = "Puts up for the night" });
        else Benighted(b, p, TownPlan.Along(w.Path, w.To), leaves, cart, until > gone + 1, f.Trip.BedDay >= r.Day - 1);
    }

    // ---- what stands ----

    readonly Dictionary<Common, Strip[]> _strips = new();
    Bed[] _bedsWere = Array.Empty<Bed>(); Herd[] _herds = Array.Empty<Herd>(); readonly Dictionary<int, (Point Home, Point? At)> _yards = new();

    /// <summary>
    /// What the beasts of the land look like: out at grass sheep and cows as the village keeps them
    /// (see <see cref="Settlement.Sheep"/>), and by a house whatever finds its food nearby, pigs by a wood, goats on rock, or else a cow.
    /// </summary>
    /// <summary>The household whose beasts stand by its house within <paramref name="within"/> metres of a spot, or -1. At grass they are everybody's in one herd, and nobody's to look over.</summary>
    public int HerdAt(Point at, double within = 3, Frame? shown = null)
    {
        if ((shown ?? _last) is not { } f) return -1; int best = -1; double near = within;
        foreach (var h in f.Herds) if (h.Family >= 0 && !h.Ploughs && Map.Distance(h.At, at) - h.Reach is var off && off < near) { near = off; best = h.Family; }
        return best;
    }
    Herd[] Herds()
    {
        var r = Realm; var all = new List<Herd>();
        // Whoever has a shed keeps their beasts at its open side, and they draw in under its roof at night.
        // shortcut: they stand as one knot at the shed, not each in its own stall; give each animal its place when herds are drawn animal by animal.
        Point? Stands(Family f, Settlement s) => f.Byre is { } shed ? Structure.Before(shed.Place, -0.5) : YardOf(f, s);
        foreach (var s in r.Places) if (s.Living)
        {
            // Out at grass are the animals each household does not keep by the house: the same ones every day, dealt out among whoever minds them.
            var loose = new System.Text.StringBuilder(); foreach (int i in s.Families) { var f = r.Families[i]; if (!f.Gone) loose.Append(r.CoatsOf(f, a => a.Kind != AnimalKind.Horse && !a.Yoked, int.MaxValue, (int)Math.Round(Realm.Yard(f)))); }
            int dealt = 0;
            foreach (var (herder, head, at) in s.Out)
                if ((int)Math.Round(head) is > 0 and var n) { all.Add(new(at, n, World.Own(herder >= 0 ? r.Souls[herder].Seed : s.Id, 7, 98) < s.Sheep ? Beast.Sheep : Beast.Cow, -1, herder, (float)(3 + 2.2 * Math.Sqrt(n)), false, 0, dealt < loose.Length ? loose.ToString(dealt, Math.Min(n, loose.Length - dealt)) : null)); dealt += n; }
            foreach (int i in s.Families)
            {
                var f = r.Families[i]; int n = (int)Math.Round(Realm.Yard(f));
                if (f.Oxen > 0 && f.Trip == null)
                {
                    // Before the plough of whoever had them last, and home by the house on any other day.
                    if (f.Drove >= 0 && r.Souls[f.Drove].Alive) all.Add(new(r.Souls[f.Drove].At, f.Oxen, Beast.Ox, f.Id, f.Drove, 3, true, 0, r.CoatsOf(f, a => a.Yoked, f.Oxen))); else if (Stands(f, s) is { } stands) all.Add(new(stands, f.Oxen, Beast.Ox, f.Id, -1, 2, false, 0, r.CoatsOf(f, a => a.Yoked, f.Oxen)));
                }
                if (f.Horses + f.Foals.Count > 0 && (f.Trip == null || f.Foals.Count + f.Horses > 1) && Stands(f, s) is { } stable) all.Add(new(stable, f.Horses + f.Foals.Count - (f.Trip == null ? 0 : 1), Beast.Horse, f.Id, -1, 2.5f, false, f.Foals.Count, r.CoatsOf(f, a => a.Kind == AnimalKind.Horse, f.Horses + f.Foals.Count)));
                if (n <= 0 || Stands(f, s) is not { } at) continue;
                int wood = 0, rock = 0, cells = 0; foreach (int c in Land.Round(at, 120)) { cells++; if (r.Land.Trees[c] > 60) wood++; if (r.Land.Kind[c] == Terrain.Rock) rock++; }
                double own = World.Own(f.Id, 3, 98) * cells; all.Add(new(at, n, own < rock * 2 ? Beast.Goat : own < rock * 2 + wood * 1.5 ? Beast.Pig : Beast.Cow, f.Id, -1, (float)(1 + 0.8 * Math.Sqrt(n)), false, 0, r.CoatsOf(f, a => a.Kind != AnimalKind.Horse && !a.Yoked, n)));
            }
            foreach (var h in r.Holdings) if (h.Place == s.Id)
            {
                var stands = h.Books.Byre is { } shed ? Structure.Before(shed.Place, -0.5) : h.At;
                if (h.Oxen > 0) all.Add(new(stands, h.Oxen, Beast.Ox, -2, -1, 2, false, 0, r.CoatsOf(h.Books, a => a.Yoked, h.Oxen)));
                if (h.Minded >= 1 && r.Pasture(s.Id) is { } grass) all.Add(new(grass, (int)Math.Round(h.Minded), s.Sheep > 0.5 ? Beast.Sheep : Beast.Cow, -2, -1, (float)(3 + 2.2 * Math.Sqrt(h.Minded))));
            }
        }
        if (!_herds.AsSpan().SequenceEqual(all.ToArray())) _herds = all.ToArray(); return _herds;
    }
    /// <summary>The nearest open ground to a family's door where a few beasts can stand, or null: then they are in the byre.</summary>
    Point? YardOf(Family f, Settlement s)
    {
        var home = Realm.HomeOf(f); if (_yards.TryGetValue(f.Id, out var y) && y.Home == home && (y.At is { } was ? Free(was) : Realm.Day % 10 != f.Id % 10)) return y.At;
        Point? got = null; double turn = 2 * Math.PI * World.Own(f.Id, 4, 98);
        for (int i = 0; i < 48 && got == null; i++) { double far = 7 + i / 12 * 5, a = turn + i % 12 * Math.PI / 6; var q = new Point(home.X + far * Math.Cos(a), home.Y + far * Math.Sin(a)); if (Free(q)) got = q; }
        _yards[f.Id] = (home, got); return got;
        bool Free(Point p) => !Realm.Land.Wet(p) && s.Streets.Open(p) && !s.Streets.OnPlot(p, 2.5) && Map.Distance(p, s.Centre) > s.Streets.SquareAt(Math.Atan2(p.Y - s.Centre.Y, p.X - s.Centre.X)) + 2 && !Realm.Fields.Any(x => Within(x.Edge, p)) && !Realm.Families.Any(o => !o.Gone && o.Place == s.Id && !Realm.Roofed(o) && Map.Distance(o.Tent.At, p) < 4);
    }
    static bool Within(Point[] edge, Point p)
    {
        bool inside = false; for (int i = 0, j = edge.Length - 1; i < edge.Length; j = i++) if (edge[i].Y > p.Y != edge[j].Y > p.Y && p.X < (edge[j].X - edge[i].X) * (p.Y - edge[i].Y) / (edge[j].Y - edge[i].Y) + edge[i].X) inside = !inside; return inside;
    }
    static Field Seen(Croft x, byte state) { var (along, across) = x.Spread; return new(x.At, x.Facing, (float)along, (float)across, state, x.Edge); }
    /// <summary>What a played person has done to their strips so far, as far as it can be seen.</summary>
    int Held() { int sum = 0; foreach (var h in Realm.Holdings) foreach (var x in h.Strips) sum = sum * 1009 + (int)Math.Ceiling(x.Sown * 20) + 21 * (int)(x.Reaped * 20) + 1; return sum; }
    /// <summary>Lays the fields of an hour that is being shown afresh if a played person has worked on theirs since. True if anything had changed.</summary>
    public bool SeesFields(Frame now) { if (Held() == _held) return false; Sown(now.Day); now.Fields = _still.Fields; now.Commons = _still.Commons; return true; }
    /// <summary>Puts the fields as they lie at this moment into an hour, for whoever shows the same hour to several people.</summary>
    public void FieldsNow(Frame f) { if (Held() != _held) Sown(f.Day); f.Fields = _still.Fields; f.Commons = _still.Commons; }
    /// <summary>Updates player-built stalls and structures on a frame immediately instead of waiting for the next hour.</summary>
    public void CountersNow(Frame f)
    {
        f.Counters = _counters.Where(c => c.At.Family >= 0 && _beings.TryGetValue(c.Who, out var b) && b.Works && !b.Hidden && b.Going == null && Map.Distance(b.At, c.At.At) < 2)
            .Select(c => c.At).Concat(Realm.Booths.Where(b => b.Stands && b.Plot != null).Select(PlayerCounter))
            .Select(c => c with { On = Realm.OnShow(c.Family) }).ToArray();
        f.Carts = Standing();
        f.Bodies = _bodies.Where(b => b.UntilHour < f.Day * 24 + f.Hour + 14).ToArray();
    }
    /// <summary>The same for a land just read back whose fields have moved.</summary>
    internal void LayAfresh(Frame shown, Frame? ahead) { Sown(shown.Day); foreach (var f in new[] { shown, ahead }) if (f != null) { f.Fields = _still.Fields; f.Commons = _still.Commons; } }
    int _held;
    /// <summary>The fields as they lie. It is looked at each morning, and again within the day when a played person has ploughed or reaped.</summary>
    void Sown(int day)
    {
        var r = Realm; int spring = day % World.DaysPerYear; _held = Held(); byte State(Croft x) => (byte)(x.Sown <= 0 || x.Reaped >= 1 || spring >= 90 ? 0 : spring < 22 ? 1 : spring < 60 ? 2 : 3);
        _still.Fields = r.Fields.Select(x => Seen(x, State(x))).ToArray();
        _still.Commons = r.Commons.Select(c =>
        {
            var strips = c.Strips.SelectMany(x =>
            {
                float from = (float)(x.K * c.Broad), to = (float)((x.K + 1) * c.Broad); byte state = x.Sown <= 0 && (x.Idle > 0 || spring is >= 40 and < 90) ? (byte)4 : State(x);
                // Where a played person has got half way with theirs, that much of it lies differently from the rest.
                double part = x.Holder == null || spring >= 90 ? 0 : spring < 30 ? x.Sown : x.Reaped; if (part <= 0.001 || part >= 0.999) return new[] { new Strip(x.Holder != null ? -2 : x.Family, from, to, state) };
                float half = from + (to - from) * (float)part; return new[] { new Strip(-2, from, half, spring < 30 ? state : (byte)0), new Strip(-2, half, to, spring < 30 ? (byte)0 : state) };
            }).ToArray();
            if (_strips.TryGetValue(c, out var old) && old.AsSpan().SequenceEqual(strips)) strips = old; else _strips[c] = strips;
            var by = c.Strips.Find(x => x.Family >= 0); return new OpenField(c.Id, by == null ? c.Strips.Find(x => x.Holder != null)?.Holder!.Place ?? -1 : r.Families[by.Family].Place, c.At, c.Facing, c.Edge, strips);
        }).ToArray();
        if (_strips.Count > r.Commons.Count + 50) foreach (var gone in _strips.Keys.Except(r.Commons).ToList()) _strips.Remove(gone);
    }
    /// <summary>Every house whose pieces changed since it was last looked at is looked at again. True if any had.</summary>
    bool KnowHomes()
    {
        var r = Realm; List<int>? changed = null;
        // One that is going up is looked at again when its timber changes and on a new day as well: what is wanted there, and what went up today, change with those.
        for (int i = 0; i < r.Houses.Count; i++) { var h = r.Houses[i]; if (i >= _homes.Length || _homes[i].Version != h.Version || !h.Complete && (i >= _rising.Length || _rising[i] != (h.Planks, r.Day))) (changed ??= new()).Add(i); }
        if (changed != null)
        {
            var homes = new Home[r.Houses.Count]; Array.Copy(_homes, homes, Math.Min(_homes.Length, homes.Length)); if (_rising.Length < homes.Length) Array.Resize(ref _rising, homes.Length);
            foreach (int i in changed)
            {
                var h = r.Houses[i]; int today = 0; var up = h.Complete ? null : h.Standing(r.Day - 1, out today).ToArray();       // the day that is shown is the one the land has just lived through _rising[i] = (h.Planks, r.Day);
                homes[i] = new Home(h.Pitch.Place, h.Design, up, h.Version, h.Stage == House.Finished, today, h.Complete || h.Household < 0 || h.FellOn >= 0 || h.Marked(r.Day) is not { Count: > 0 } wanted ? null : wanted.ToArray());
            }
            _homes = homes;
        }
        _still.Homes = _homes; return changed != null;
    }
    /// <summary>
    /// The houses as they stand this moment, into a frame already made. Houses are otherwise looked at as the day turns, which is when villagers
    /// work on them; somebody played changes one by hand in the middle of a day, and should see it. True if any house had changed.
    /// </summary>
    public bool HomesNow(Frame f) { bool any = KnowHomes(); f.Homes = _homes; return any; }
    void Settle(int day)
    {
        var r = Realm;
        _still = new Frame { Places = r.Places.Where(s => s.Living).Select(s => new Settled(s.Id, s.Name, s.Centre, s.Streets.Reach, s.People)).ToArray(), Wear = r.Tread.Show() };
        // Trees fall every day. It is enough to look now and then.
        if (_treesAt != r.Land.TreesVersion && (day - _treesDay >= 4 || day < _treesDay)) { _treesAt = r.Land.TreesVersion; _treesDay = day; _trees = (byte[])r.Land.Trees.Clone(); }
        _still.Trees = _trees;
        _still.Tents = r.Families.Where(f => !f.Gone && !Realm.Roofed(f) && (f.LodgesWith < 0 || r.Families[f.LodgesWith].Gone)).Select(f => new Tent(f.Tent.At, f.Tent.Facing)).ToArray();
        int walls = r.Places.Sum(s => s.Wall is { } w ? w.Works.Version * 31 + w.Works.Id * 7919 + (w.Whole ? 1 : 0) : 0);
        if (walls != _wallAt)
        {
            _wallAt = walls; var up = r.Places.Where(s => s.Wall != null).Select(s => s.Wall!).ToList(); _gates = up.SelectMany(w => w.Gates).ToArray();
            _wall = up.SelectMany(w => w.Runs.Concat(w.Keep).Select((run, i) => new WallRun(run.A, run.B, (float)Math.Clamp(w.Works.Share * (w.Runs.Count + w.Keep.Count) - i, 0, 1), (byte)(i >= w.Runs.Count ? 2 : w.Stone ? 1 : 0)))).ToArray();
        }
        _still.Wall = _wall; _still.Gates = _gates;
        _still.Camps = r.Clans.Where(c => c.Living).Select(c => new Camp(c.Id, c.Name, c.Camp, c.Members.Count, c.Huts.ToArray(), c.Folk, Hoard(c))).ToArray(); _still.Gallows = r.Places.Where(s => s.Living && s.GallowsDay > 0).Select(s => new Plot(s.GallowsAt, s.GallowsFacing, 0)).ToArray(); _still.TaxChests = r.Places.Where(s => s.Living && s.ChestDay > 0).Select(s => new Plot(s.ChestAt, s.ChestFacing, 0)).ToArray();
        _still.Herds = Herds();
        _still.Beds = r.Families.Where(f => !f.Gone && f.Garden is { Size: >= 4 }).Select(f => new Bed(f.Garden!.At, f.Garden.Facing, (float)f.Garden.Size, (byte)(f.Garden.Sown < f.Garden.Size * 0.3 ? 0 : r.Season == 3 ? 3 : f.Garden.Grown < 0.5 ? 1 : 2), f.Id))
            .Concat(r.Benches.Where(x => x.Plot is { Size: >= 4 }).Select((x, i) => new Bed(x.Plot!.At, x.Plot.Facing, (float)x.Plot.Size, (byte)(x.Plot.Sown < x.Plot.Size * 0.3 ? 0 : r.Season == 3 ? 3 : x.Plot.Grown < 0.5 ? 1 : 2), -1 - i))).ToArray();
        if (_bedsWere.AsSpan().SequenceEqual(_still.Beds)) _still.Beds = _bedsWere; else _bedsWere = _still.Beds;
        _still.Works = r.Works.Where(w => w.Plan != "wall").Select(w => new Work(w.Id, w.Place, w.Plan, w.Standing, w.Pieces, w.Version)).ToArray();
        _still.Crossings = r.Works.Where(w => w.Plan == "bridge" && w.Done).Select(Span).ToArray();
        Sown(day);
        KnowHomes();
        _still.HouseStages = r.Houses.Select(h => (byte)h.Stage).ToArray(); _still.HouseWork = r.Houses.Select(h => (byte)Math.Clamp(h.Work / House.StageWork * 255, 0, 255)).ToArray(); _still.HouseLived = r.Houses.Select(h => h.Household >= 0).ToArray(); _still.HouseLocked = r.Houses.Select(h => h.Locked).ToArray();
        var big = r.Markets.OrderByDescending(m => r.Places[m.Seat].People).First(); _still.WarePrices = big.Price.ToArray();
        foreach (var (good, ware) in new[] { (Good.Grain, Ware.Grain), (Good.Bread, Ware.Bread), (Good.Wood, Ware.Log), (Good.Ore, Ware.Ore), (Good.Tool, Ware.Iron), (Good.Cloth, Ware.Cloth) }) _still.Prices[(int)good] = big.Price[(int)ware];
    }

    /// <summary>A bridge from the last dry ground on one side to the first on the other.</summary>
    Crossing Span(Structure w)
    {
        Point End(int way) { for (double d = 4; d < 90; d += 2) { var p = new Point(w.Place.At.X + way * d * Math.Cos(w.Place.Facing), w.Place.At.Y + way * d * Math.Sin(w.Place.Facing)); if (!Realm.Land.Wet(p)) return new(p.X + way * 2 * Math.Cos(w.Place.Facing), p.Y + way * 2 * Math.Sin(w.Place.Facing)); } return w.Place.At; }
        return new(End(-1), End(1));
    }

    Frame? _last;
    /// <summary>
    /// Where somebody is at a part of an hour, and whether they are indoors. Null if they are not in the land. The hour is the last
    /// one made, unless a view that has already asked for the next hour hands in the one it is still showing.
    /// </summary>
    /// <summary>Where somebody can be spoken to at this part of the hour: where they are seen, or their place under a roof if they are awake there. Null for whoever cannot be.</summary>
    public Point? Reach(int id, double hourPart, Frame? shown = null)
    {
        if ((shown ?? _last) is not { } f) return null;
        for (int i = 0; i < f.Count; i++) if (f.Walkers[i].Id == id) return f.Walkers[i].At(hourPart, out var at, out _, out _) ? at : f.Walkers[i].Inside(hourPart, 0, out var nook, out _) && nook.Pose != Pose.Sleeps ? nook.At : null;
        return null;
    }
    /// <summary>The last hour that has been worked out, counted from the land's first day: what is changed now shows from the one after it.</summary>
    public long Reckoned => _last is { } f ? f.Day * 24L + f.Hour % 24 : -1;
    /// <summary>Calls somebody to a wagon that is about to go: they walk there from where they are and wait beside it for some hours, and then go home.</summary>
    public void Calls(int id, Point to, Point faces, string town, string? says = null, string? after = null)
    {
        if (!_beings.TryGetValue(id, out var b)) return; double now = (Reckoned + 1) % 24; b.Day.Clear();
        b.Day.Enqueue(new Errand { Leaves = now, To = to, Faces = faces, Says = says ?? $"Goes to the wagon for {town}" }); b.Day.Enqueue(new Errand { Leaves = now + 3, To = Realm.HomeOf(Realm.Families[Realm.Souls[id].Family]), Inside = true, Says = after ?? "The wagon did not go, and they went home" });
    }
    /// <summary>Somebody who was carried is set down here, and goes to where they stay.</summary>
    public void SetDown(int id, Point at)
    {
        if (!_beings.TryGetValue(id, out var b)) return; var p = Realm.Souls[id]; b.At = at; b.Going = null; b.Path = null; b.Hidden = false; b.Coach = 0; b.Day.Clear(); var away = Realm.Abroad(id) ?? Realm.Wayfarers.FirstOrDefault(w => w.Who == id && w.Stays >= 0);
        b.Day.Enqueue(new Errand { Leaves = 0, To = away == null ? Realm.HomeOf(Realm.Families[p.Family]) : Bed(Realm.Places[away.To], p), Inside = true, Says = away == null ? "Is home from the road" : $"Is staying in {Realm.Places[away.To].Name}" });
    }
    public (Point At, bool Indoors)? Where(int id, double hourPart, Frame? shown = null)
    {
        if ((shown ?? _last) is not { } f) return null; for (int i = 0; i < f.Count; i++) if (f.Walkers[i].Id == id) { bool seen = f.Walkers[i].At(hourPart, out var at, out _, out _); return (at, !seen); } return null;
    }
    /// <summary>Somebody grown of a household who is at home at this part of the hour, indoors or about the door, or -1. Home is their house, their tent, or the house they lodge in.</summary>
    public int AtHome(Family f, double hourPart, Frame? shown = null)
    {
        var home = f; for (int i = 0; i < 6 && !Realm.Roofed(home) && home.LodgesWith >= 0 && !Realm.Families[home.LodgesWith].Gone; i++) home = Realm.Families[home.LodgesWith];
        bool roofed = Realm.Roofed(home); var at = roofed ? home.Home!.Pitch.Middle : home.Tent.At; double reach = roofed ? 9 : 6;
        foreach (int i in f.Members) if (Realm.Souls[i] is { Alive: true } p && p.Grown(Realm.Day) && Where(i, hourPart, shown) is { } w && Map.Distance(w.At, at) < reach) return i;
        return -1;
    }
    /// <summary>The nearest grown one of a household who is out of doors, and where, for whoever found nobody at home.</summary>
    public (int Who, Point At)? OutOfDoors(Family f, Point from, double hourPart, Frame? shown = null)
    {
        (int, Point)? best = null; double near = double.MaxValue;
        foreach (int i in f.Members) if (Realm.Souls[i] is { Alive: true } p && p.Grown(Realm.Day) && Where(i, hourPart, shown) is { Indoors: false } w && Map.Distance(w.At, from) is var d && d < near) { near = d; best = (i, w.At); }
        return best;
    }
    (Deed? No, List<int> Saw) Eyes(Settler who, int victim, Point at, double part, Frame? shown, Stir tread = Stir.Plain)
    {
        var saw = new List<int>(); if ((shown ?? _last) is not { } f || !Realm.Settlers.Contains(who) || victim < 0 || victim >= Realm.Souls.Count || Realm.Souls[victim] is not { Alive: true, Clan: < 0 } v || Where(victim, part, f) is not { } there) return (new(false, "There is nobody there.", 0, 0, 0, 0), saw);
        if (Map.Distance(at, there.At) > HireBoard.Near && Map.Distance(at, Realm.HomeOf(Realm.Families[v.Family])) > HireBoard.Near) return (new(false, "They are too far away.", 0, 0, 0, 0), saw);
        double far = f.Hour is >= 7 and < 19 ? Justice.SeesByDay : Justice.SeesByNight;
        for (int i = 0; i < f.Count; i++) { ref var w = ref f.Walkers[i]; var p = Realm.Souls[w.Id]; if (!p.Alive || p.Clan >= 0 || p.Years(Realm.Day) < 6) continue; if (w.Id == victim ? w.At(part, out var q, out _, out _) is var _ && Map.Distance(at, q) <= HireBoard.Near : Notices(in w, part, at, f.Hour, tread, who.TorchLit)) saw.Add(w.Id); }
        return (null, saw);
    }
    /// <summary>Whoever of the land could see or hear what is done at a spot at that part of the hour: for wrongs done to nobody of the land's own.</summary>
    public List<int> Onlookers(Point at, double hourPart = 1, Frame? shown = null, Stir tread = Stir.Plain, bool lit = false, bool low = false)
    {
        var saw = new List<int>(); if ((shown ?? _last) is not { } f) return saw;
        for (int i = 0; i < f.Count; i++) { ref var w = ref f.Walkers[i]; var p = Realm.Souls[w.Id]; if (!p.Alive || p.Clan >= 0 || p.Years(Realm.Day) < 6) continue; if (Notices(in w, hourPart, at, f.Hour, tread, lit, low)) saw.Add(w.Id); }
        return saw;
    }
    /// <summary>
    /// Whether one of the land's people could see or hear what is done at a spot. They see what is in front of them, as far as the light lets them,
    /// and not through a wall. What is behind them, through a wall, or outside while they are indoors, they can only hear, and how far that carries
    /// depends on how loud whoever does it is. Crouching hides from the eye in the dark, sneaking from the ear. It is the one rule for every wrong.
    /// </summary>
    public bool Notices(in Walker w, double part, Point at, int hour, Stir tread, bool lit = false, bool low = false)
    {
        bool outside = w.At(part, out var q, out double facing, out _); if (!outside && w.Inside(part, 0, out var nook, out _)) q = nook.At;       // indoors they are where they sit, not at the door
        double d = Map.Distance(at, q), hears = Justice.HearsIndoors * (tread == Stir.Loud ? Justice.LoudCarries : tread == Stir.Soft ? Justice.SoftCarries : 1);
        if (d <= hears) return true; if (!outside || WallBetween(at, q)) return false; bool day = hour is >= 7 and < 19;
        double turn = (Math.Atan2(at.Y - q.Y, at.X - q.X) - facing) % (2 * Math.PI); if (turn > Math.PI) turn -= 2 * Math.PI; else if (turn < -Math.PI) turn += 2 * Math.PI;
        return Math.Abs(turn) <= Justice.SightArc && d <= (day || lit ? Justice.SeesByDay : Justice.SeesByNight * (low ? Justice.LowInTheDark : 1));
    }
    /// <summary>Takes the best of what a family has, where one of them is or at their house.</summary>
    public Deed Steal(Settler who, int victim, int count, Point at, double hourPart = 1, Frame? shown = null)
    {
        // What a household has is in its chest, and is taken there and nowhere else.
        if (victim >= 0 && victim < Realm.Souls.Count && Realm.Souls[victim] is { Alive: true, Clan: < 0, Family: >= 0 } v && StoreOf(v.Family) != null) return StealFrom(who, v.Family, count, at, hourPart, shown);
        var (no, saw) = Eyes(who, victim, at, hourPart, shown); return no ?? Realm.TakeGoods(who, victim, count, saw);
    }
    /// <summary>Makes somebody hand over their purse.</summary>
    public Deed Rob(Settler who, int victim, Point at, double hourPart = 1, Frame? shown = null) { var (no, saw) = Eyes(who, victim, at, hourPart, shown); return no ?? Realm.TakePurse(who, victim, saw); }
    /// <summary>Kills somebody, for good.</summary>
    public Deed Kill(Settler who, int victim, Point at, double hourPart = 1, Frame? shown = null) { var (no, saw) = Eyes(who, victim, at, hourPart, shown); if (no is { } n) return n; _beings.Remove(victim); return Realm.Murder(who, victim, saw); }
    /// <summary>
    /// Somebody demands a purse with a weapon in hand, and is answered. It is a robbery whether they get anything or not. None if there was
    /// nobody to ask, or nothing to be had.
    /// </summary>
    /// <param name="about">Grown neighbours of theirs who can see it, and <paramref name="with"/> others with something in hand who stand with the settler.</param>
    public (Answer Answer, Deed Deed) Demand(Settler who, int victim, Point at, double hourPart, Frame? shown, int about, Arm arm, int with)
    {
        var (no, saw) = Eyes(who, victim, at, hourPart, shown); if (no is { } not) return (Answer.None, not); var answer = Realm.AnswerTo(who, victim, about, arm, with, at);
        if (answer != Answer.Yields) return (answer, Realm.Wronged(CrimeKind.Robbery, who, victim, 0, 0, 0, saw)); var deed = Realm.TakePurse(who, victim, saw); return (deed.Coins > 0 ? answer : Answer.None, deed);
    }
    /// <summary>
    /// A blow has met one of the land's people. It wounds them as it would anybody, and may be their death. The first blow of a fight is a
    /// wrong, and so is a killing; <paramref name="first"/> says whether this one began it. Null if there was nobody alive to meet.
    /// </summary>
    public (bool Died, Deed? Deed)? Strike(Settler who, int victim, int harm, bool first, List<int> saw)
    {
        if (!Realm.Settlers.Contains(who) || victim < 0 || victim >= Realm.Souls.Count || Realm.Souls[victim] is not { Alive: true, Clan: < 0, Family: >= 0 }) return null;
        var (died, deed) = Realm.Beats(who, victim, harm, first, saw); if (died) _beings.Remove(victim); return (died, deed);
    }
    /// <summary>The guards near enough to know somebody for one their place wants.</summary>
    public List<int> GuardsWhoKnow(Settler who, Point at, double hourPart = 1, Frame? shown = null)
    {
        var near = new List<int>(); if ((shown ?? _last) is not { } f) return near;
        for (int i = 0; i < f.Count; i++) { ref var w = ref f.Walkers[i]; if (w.Look != Look.Guard || !Realm.Souls[w.Id].Alive || !w.At(hourPart, out var q, out _, out _) || Map.Distance(q, at) > Justice.GuardKnowsAt) continue; if (Realm.LookedFor(who, Realm.Families[Realm.Souls[w.Id].Family].Place)) near.Add(w.Id); }
        return near;
    }

    /// <summary>What a stranger could learn about someone by asking around.</summary>
    public (string Name, string Line, string[] Facts) Describe(int id)
    {
        var r = Realm; var p = r.Souls[id]; int day = Math.Max(0, r.Day - 1);
        string trade = !p.Grown(day) ? "child" : r.OnHire(id) ? "hired guard" : p.Calling == Job.Guard ? "guard" : r.Byname(p) ?? Callings.NameOf(p.Calling), line = $"{char.ToUpper(trade[0])}{trade[1..]}, aged {p.Years(day)}";
        if (p.Alive && p.Clan >= 0) { var clan = r.Clans[p.Clan]; return (p.Name, $"Troll {(p.Calling == Job.Warrior ? "warrior" : p.Years(day) < 14 ? "child" : "forager")}, aged {p.Years(day)}", new[] { p.Doing == Doing.Travel ? "Lies in wait by the road" : _ran.Contains(p.Id) ? $"Has run from {clan.Name}'s camp until the stranger is gone" : _stays.Contains(p.Id) ? $"Stays by its hut at {clan.Name}'s camp, whoever comes" : $"Lives at {clan.Name}'s camp, {clan.Members.Count} strong", clan.Food <= 0 ? p.Health < 0.9 ? p.Years(day) < 14 ? "Thin: the pot is short at the camp, and the youngest eat last" : "Thin: the pot is short at the camp, and there is not enough even for all the grown" : "The pot is short at the camp. Those who bring the food in eat first" : clan.Food < clan.Members.Count * 4 ? "They are hungry" : "They have enough to eat", p.Nature.InWords() }); }
        if (!p.Alive || p.Family < 0) return (p.Name, line, new[] { "Dead or gone." });
        if (r.GangOf(p) is { } band) return ("Somebody with their face hidden", $"A robber, aged about {p.Years(day) / 10 * 10}", new[] { p.Doing == Doing.Travel ? "Lies in wait beside the road" : $"Lives in the woods, at {band.Name}'s camp", $"{band.Members.Count} of them are together" });
        if (p.Jail >= 0) return (p.Name, line, new[] { $"Held in {r.Places[p.Jail].Name} for what they took on the road{(p.Killings > 0 ? ", and for killing" : "")}", p.HeardOn > r.Day ? "They are still to be heard" : $"To be let out in {Math.Max(1, p.FreeOn - r.Day)} days", $"From {r.Places[r.Families[p.Family].Place].Name}" });
        var f = r.Families[p.Family]; var s = r.Places[f.Place]; var facts = new List<string>();
        facts.Add(f.Trip is { } t && t.Who == id ? t.Stays >= 0 && !t.Homeward ? $"Trading in {r.Places[t.To].Name}" : t.Homeward ? $"On the road home from {r.Places[t.To].Name}" : $"On the road to {r.Places[t.To].Name}" : p.Sick ? $"Sick at home in {s.Name}" : $"Lives in {s.Name}");
        if (p.Service >= 0 && p.Service == p.Family && r.Head(f) is { } keeps && keeps != p) { int ago = r.Day - p.ServiceDay; var own = p.ServiceFrom >= 0 ? r.Families[p.ServiceFrom] : null; facts.Add($"Has lived with {keeps.Name}'s household {(ago <= 1 ? "since yesterday" : ago < 2 * World.DaysPerYear ? "for " + ago + " days" : "for " + ago / World.DaysPerYear + " years")}: {(own is { Gone: false } ? $"their own, the {r.NameOf(own)} family, could not feed them" : "their own household could not feed them")}"); }
        if (r.SeedOwedBy(f) is >= 0.5 and var owes) { var first = r.SeedDebts.First(d => d.Who == f.Id); facts.Add($"Their household owes {(r.Head(r.Families[first.To]) is { } giver ? giver.Name + "'s household" : "a neighbour")} for corn given on trust: {owes:0} coins' worth, to come out of the harvest"); }
        if (r.SeedOwedTo(f) is >= 0.5 and var owed) { int n = r.SeedDebts.Where(d => d.To == f.Id).Select(d => d.Who).Distinct().Count(); facts.Add($"Their household is owed {owed:0} coins' worth of corn by {(n == 1 ? "a neighbour" : n + " neighbours")}, given on trust against their harvest"); }
        if (f.Trip is { Stays: >= 0, Homeward: false } far && far.Who == id) facts.Add(far.BedDay < day - 1 ? "Sleeps under the cart: no bed to be had for what they can give" : far.Host >= 0 && r.Head(r.Families[far.Host]) is { } host ? $"Has a bed for the night with {host.Name}'s household, for {far.BedCost} {(far.BedCost == 1 ? "coin" : "coins")}" : "Has a bed at the inn");
        else if (f.Trip is { } onTheWay && onTheWay.Who == id && (onTheWay.Homeward || onTheWay.Gone > 0)) facts.Add(onTheWay.BedDay >= day - 1 ? "Has a bed at an inn on the road" : "Sleeps rough beside the road: no inn where the dark finds them");
        if (f.Animals.Count > 0) facts.Add($"Their household keeps {Realm.HerdInWords(f.Animals)}");
        if (p.Rough) facts.Add("Sleeps rough: put out over their drinking"); if (p.Habit >= Realm.Drunkard) facts.Add("A drunkard"); else if (p.Habit >= Realm.Hooked) facts.Add("Fond of their ale, too fond");
        if (s.Leader == id) facts.Add($"Leads {s.Name}: most of its households do as they say"); if (r.StewardInWords(id) is { } keeps_) facts.Add(keeps_); if (p.Nature.InWords() is { Length: > 0 } like) facts.Add(like);
        if (r.TiesInWords(p) is { } ties) facts.Add(ties);
        if (r.NewsInWords(f) is { } news) facts.Add(news);
        facts.Add($"Family of {f.Members.Count} with {f.Coins:N0} coins"); if (f.Thirst > 0.1) facts.Add("They go short of water"); else if (f.WaterFrom != Spring.None && f.WaterFar > 150) facts.Add($"They carry water {f.WaterFar:N0} m from the {(f.WaterFrom == Spring.Well ? "well" : f.WaterFrom == Spring.Brook ? "brook" : "river")}");
        if (f.Hunger > 0.15) facts.Add("They go hungry"); else if (f.Fields.Count > 0) facts.Add($"They work {f.Fields.Count} strip{(f.Fields.Count == 1 ? "" : "s")} in the fields");
        facts.Add(Realm.Roofed(f) ? "Has a roof of their own" : r.InATent(f) ? "Sleeps in a tent" : "Lodges with another family");
        if (r.WithoutABed(f).Contains(id)) { int beds = f.Home!.Beds; facts.Add($"Sleeps on the floor: {f.Members.Count} of them and {(beds == 1 ? "one bed" : $"{beds} beds")}"); }
        if (p.Spouse >= 0 && r.Souls[p.Spouse].Alive) facts.Add($"Married to {r.Souls[p.Spouse].Name}");
        return (p.Name, line, facts.ToArray());
    }
}
