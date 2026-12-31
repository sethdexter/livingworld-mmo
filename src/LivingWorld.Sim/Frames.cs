namespace LivingWorld.Sim;

public enum Look { Commoner, Child, Guard, Carter, Troll, TrollWarrior }

/// <summary>
/// What somebody is doing where they are, for how they are to be drawn while they stay there. None: they stand, or work if <see cref="Walker.Works"/> says so.
/// Reaches: they have their hands in a chest, a barrel or a heap of goods. Hammers to Serves: at one particular bench or counter, whatever their own trade is seen to do.
/// Sits, Eats and Talks are done on the ground or standing, as out of doors. Whoever has a bench under them is Seated, Dines or Chats instead, and Drinks with a mug in hand.
/// </summary>
public enum Pose : byte { None, Sits, Cooks, Eats, Sleeps, Talks, Warms, Plays, Tends, Drinks, Seated, Dines, Chats, Reaches, Hammers, Saws, Chops, Kneads, Serves, Bound, Stocks }

/// <summary>
/// Somebody's own place under a roof from a part of the hour on: where it is on the map, how high its floor or bed lies, which way they face there,
/// what they are at, and whether that is their work. Nobody is nowhere: the bed, the bench, the hearth and the work bench are the ones the building is drawn with.
/// </summary>
public readonly record struct Nook(float From, Point At, float Up, float Facing, Pose Pose, bool Works, bool Enters = false);     // Enters: the doorway, where they come in from outside and not from their last place

/// <summary>One person's movement through one hour. Holds everything a client needs to draw them and nothing more.</summary>
/// <summary>What somebody takes up where they stand, from a part of the hour on.</summary>
public readonly record struct Stance(float From, Pose Pose, bool Works = false);

public enum Going : byte { Stays, Strolls, Runs, Creeps }
/// <summary>One leg of somebody's round about the place their errand put them, or a stop on it, between two parts of the hour.</summary>
public readonly record struct Round(float From, float Until, Point A, Point B, float Facing, Going Going, Pose Pose = Pose.None);
/// <summary>A child is off, at a part of the hour, from behind somebody it crept up on.</summary>
public readonly record struct Prank(float At, int Child, int On);

public struct Walker
{
    public int Id;
    public Look Look;
    public Job Job;
    public bool HiddenBefore, HiddenAfter;  // inside a building before setting off, after arriving
    public Point From, To;
    public List<Point>? Path;               // null when they stay where they are
    public double Metres0, Metres1;         // the stretch of the path walked this hour
    public float Start, Stop;               // parts of the hour, 0 to 1
    public List<Halt>? Halts;               // where they stop on the way, in order
    public bool Lane;                       // walking by themselves, a little to one side of the way
    public float Across, Behind;            // place in a marching column
    public float Facing;                    // when standing still, radians
    public bool Fights, Works;
    public bool WorksBefore;                // at work where they stand until they set off this hour
    public bool Hooded;                     // their hood is up
    public float LogsFrom, LogsTo;          // the part of the hour they carry firewood home
    public bool ByHorse;                    // a horse, and not an ox, before a carter's cart
    public bool Rides;                      // up on a horse of their household's, out at work or on the road
    public byte Coach;                      // 1 drives a passenger wagon, 2 and up rides in it on that seat; 0 for everybody else
    public float FallsAt;                   // above 1 when they live
    public float Size;                      // 1 for the full-grown, less for troll young; 0 where nobody has said, which is drawn as 1
    public Pose PoseBefore, Pose;           // what they are at before they set off, and once they are where they were going
    public List<Stance>? Stances;           // every change of pose within the hour, in order; null when there is none

    /// <summary>Their pose at a given part of the hour: what they were at when it began, until the last change before then. On the way they walk, whatever this says.</summary>
    public readonly Pose PoseAt(double t) { if (RoundAt(t) is { } round && round.Pose != Pose.None) return round.Pose; var pose = PoseBefore; if (Stances != null) foreach (var s in Stances) { if (s.From > t) break; pose = s.Pose; } return pose; }
    /// <summary>Whether they are at their work at a given part of the hour, wherever they stand then.</summary>
    public readonly bool WorksAt(double t) { if (RoundAt(t) is { } round && round.Pose != Pose.None) return false; bool works = WorksBefore; if (Stances != null) foreach (var s in Stances) { if (s.From > t) break; works = s.Works; } return works; }
    public List<Haul>? Hauls;               // the stretches of the way they go with a cart, in order
    /// <summary>The cart they have with them at a part of the hour, if they have one.</summary>
    public readonly Haul? HaulAt(double t) { if (Hauls != null) foreach (var h in Hauls) if (t >= h.From && t < h.Until) return h; return null; }
    public List<Round>? Rounds;             // how they go to and fro about where they stand, in order; null when they keep still

    /// <summary>The leg of their round they are on, if they are on one.</summary>
    public readonly Round? RoundAt(double t) { if (Rounds != null) foreach (var r in Rounds) if (t < r.Until) return t >= r.From - 1e-5 ? r : null; return null; }
    /// <summary>
    /// They stop where they are for a part of the hour, because somebody has stepped up to them. After that they finish the step they were on
    /// and go back to their own place, and stay there until their next errand.
    /// </summary>
    public readonly void Waits(double t, double part, double perMetre)
    {
        if (Nooks != null && !At(t, out _, out _, out _))
        {
            // Under a roof they leave out what they would have gone to in that time, and the steps on the way to it, and go on to the next thing.
            int k = Nooks.FindIndex(n => n.From > t); if (k < 0) return; while (k < Nooks.Count - 1 && (Nooks[k].From <= t + part || k > 0 && Nooks[k] is { Pose: Pose.None, Works: false } && Nooks[k - 1].From <= t)) Nooks.RemoveAt(k); return;
        }
        if (Rounds == null) return; int i = Rounds.FindIndex(r => t < r.Until); if (i < 0 || t < Rounds[i].From) return; var now = Rounds[i]; if (now.Going == Going.Stays && now.Until >= t + part) return;
        // The stretch of standing they are in: rounds that follow on one another. Its last stop is their own place.
        int last = i; while (last + 1 < Rounds.Count && Rounds[last + 1].From - Rounds[last].Until < 1e-6f) last++; var home = Rounds[last].B; double end = Rounds[last].Until;
        var here = Map.Between(now.A, now.B, now.Going == Going.Stays ? 0 : (t - now.From) / Math.Max(1e-9, now.Until - now.From)); var to = now.Going == Going.Stays && i < last ? Rounds[i + 1].B : now.B;
        double go = t + part, at = go + Map.Distance(here, to) * perMetre, back = at + Map.Distance(to, home) * perMetre; if (back > end) return;      // they are due elsewhere, and do not stop
        Rounds.RemoveRange(i, last - i + 1); int n = i; var legs = Rounds; float looks = now.Facing; void Leg(double a, double b, Point p, Point q, Going how) { if (b > a) legs.Insert(n++, new((float)a, (float)b, p, q, how == Going.Stays ? looks : (float)Math.Atan2(q.Y - p.Y, q.X - p.X), how)); }
        Leg(t, go, here, here, Going.Stays); Leg(go, at, here, to, Going.Strolls); Leg(at, back, to, home, Going.Strolls); Leg(back, end, home, home, Going.Stays);
    }
    public List<Nook>? Nooks;               // every place they take under a roof within the hour, in order; null for whoever is never out of sight, or under no roof anybody knows

    /// <summary>
    /// Where they are under a roof while <see cref="At"/> says they are out of sight, and what they are at there. False if nobody knows.
    /// From one place to the next they walk: <paramref name="perMetre"/> is the part of an hour a metre takes them, and <paramref name="moving"/> says they are on the way.
    /// </summary>
    public readonly bool Inside(double t, double perMetre, out Nook at, out bool moving)
    {
        at = default; moving = false; if (Nooks == null) return false; int i = -1; for (int k = 0; k < Nooks.Count && Nooks[k].From <= t; k++) i = k; if (i < 0) return false;
        at = Nooks[i];
        // Setting out, they first cross the room to where the way begins; coming in, from where it ended to their place.
        if (Path != null && t <= Start && TownPlan.Along(Path, Metres0) is var door && Map.Distance(at.At, door) * perMetre is var leaves && leaves > Start - t) { Walk(ref at, at.At, at.Up, door, at.Up, 1 - (Start - t) / leaves); moving = true; }
        else if (i > 0 && !at.Enters && Nooks[i - 1].At is var from && Map.Distance(from, at.At) * perMetre is var takes && takes > t - at.From) { Walk(ref at, from, Nooks[i - 1].Up, at.At, at.Up, (t - at.From) / takes); moving = true; }
        return true;
        static void Walk(ref Nook s, Point a, float up0, Point b, float up1, double k) => s = s with { At = Map.Between(a, b, k), Up = (float)(up0 + (up1 - up0) * k), Facing = (float)Math.Atan2(b.Y - a.Y, b.X - a.X), Pose = Pose.None, Works = false };
    }
    public bool Indoors;                    // under a roof at the end of the hour: at home, in somebody's house, in the inn or the chapel

    /// <summary>Where they are at a given part of the hour, and which way they face. False if out of sight.</summary>
    public readonly bool At(double t, out Point at, out double facing, out bool moving)
    {
        facing = Facing; moving = false;
        if (t < FallsAt && RoundAt(t) is { } round) { at = Map.Between(round.A, round.B, Math.Clamp((t - round.From) / Math.Max(1e-9, round.Until - round.From), 0, 1)); facing = round.Facing; moving = round.Going != Going.Stays; return true; }
        if (Path == null || t >= Stop) { at = To; return !(HiddenAfter && t >= Stop || Path == null && HiddenAfter); }
        if (t <= Start) { at = From; return !HiddenBefore; }
        double d = Gone(t, out var halt) - Behind;
        at = TownPlan.Along(Path, d);
        var ahead = TownPlan.Along(Path, d + 2);
        double dx = ahead.X - at.X, dy = ahead.Y - at.Y, n = Math.Sqrt(dx * dx + dy * dy);
        // Nobody is off to one side at a door: the lane opens over the first few metres and closes over the last.
        double across = Lane ? Across * Math.Clamp(Math.Min(d - Metres0, Metres1 - d) / 8, 0, 1) : Across;
        if (n > 0.01) { facing = Math.Atan2(dy, dx); at = new(at.X - dy / n * across, at.Y + dx / n * across); }
        // Join and leave the column smoothly.
        double blend = Math.Min(0.06, (Stop - Start) / 3);
        if (!Lane && (Behind != 0 || Across != 0))
        {
            if (t < Start + blend) at = Map.Between(From, at, (t - Start) / blend);
            if (t > Stop - blend) at = Map.Between(at, To, (t - Stop + blend) / blend);
        }
        moving = halt == null;
        if (halt is { } here) facing = here.Facing;
        return true;
    }

    /// <summary>How many metres along the path they are at a part of the hour, and the stop they are making there, if any.</summary>
    public readonly double Gone(double t, out Halt? halt) => Metres0 + Outing.Gone(Metres1 - Metres0, Start, Stop, Halts, t, out halt);
    /// <summary>How fast they go while they are moving, in metres for a whole hour.</summary>
    public readonly double Speed
    {
        get { double stood = 0; if (Halts != null) foreach (var h in Halts) stood += h.Until - h.From; return (Metres1 - Metres0) / Math.Max(1e-6, Stop - Start - stood); }
    }
}

/// <summary>Someone who fell and lies where they fell, as they were when they fell: who they were says what they wore.</summary>
public readonly record struct Body(Point At, Look Look, float Facing, int UntilHour, int Id = -1, Job Job = Job.None);

/// <summary>A fire burning out of doors for a part of an hour: a household's that lives in a tent, or one somebody lit on the green of an evening (<paramref name="Family"/> -1). <paramref name="Cooks"/>: a pot hangs over it.</summary>
public readonly record struct Fire(Point At, int Family, float From, float Until, bool Cooks);

/// <summary>
/// One house as it stands. <paramref name="Standing"/> lists its pieces while it is being built, changed or mended, measured from
/// the middle of its plot with the front toward +z. It is null for one that is complete: <see cref="Architect.Draw"/> then gives every piece.
/// </summary>
/// <param name="Today">How many of the standing pieces, the last of them, the village's own builders put up today: those go up through the working day.</param>
/// <param name="Wanted">The pieces a day's building there would put up next, for whoever comes to lend a hand; null where nothing is wanted.</param>
public readonly record struct Home(Plot Place, Design Design, Laid[]? Standing, int Version, bool Livable, int Today = 0, Laid[]? Wanted = null)
{
    /// <summary>The hours of the day in which a day's building goes up, piece after piece, with the builders' midday rest between them.</summary>
    public const double BuildsFrom = 9, Rests = 11.75, BuildsAgain = 13.25, BuildsUntil = 15.5;
    /// <summary>The hour at which one of so many pieces of the day has gone up, counted from 0.</summary>
    public static double GoesUpAt(int piece, int of) { double at = BuildsFrom + (piece + 1.0) * (Rests - BuildsFrom + BuildsUntil - BuildsAgain) / (of + 1); return at <= Rests ? at : at + BuildsAgain - Rests; }
    /// <summary>How many of today's pieces are not up yet at this hour of the day.</summary>
    public int StillToGoUp(float hour) { int left = 0; while (left < Today && GoesUpAt(Today - 1 - left, Today) > hour) left++; return left; }
}

/// <summary>A part of the hour in which somebody has a cart with them: what draws it, and what is on it in kilograms.</summary>
public readonly record struct Haul(float From, float Until, Team By, int Kg);
/// <summary>A household's cart where it stands for a part of the hour: its axle, which way its shafts point, what is on it, and what is still before it.</summary>
public readonly record struct CartStands(int Family, Point At, float Facing, int Kg, Team By, float From, float Until);

/// <summary>Everything visible in the world for one hour, copied out so the simulation can run ahead on another thread.</summary>
public sealed class Frame
{
    /// <summary>The same moment again, to be changed in part. What is not changed is shared.</summary>
    public Frame Copy() => (Frame)MemberwiseClone();
    public int Day, Hour, Season;
    public Walker[] Walkers = Array.Empty<Walker>();
    public int Count;
    public Body[] Bodies = Array.Empty<Body>();
    public byte[] HouseStages = Array.Empty<byte>();
    /// <summary>How far each house has got with the stage it is on, from 0 to 255.</summary>
    public byte[] HouseWork = Array.Empty<byte>();
    public bool[] HouseLived = Array.Empty<bool>();
    /// <summary>Whether a lock hangs on the door.</summary>
    public bool[] HouseLocked = Array.Empty<bool>();
    public WorldEvent[] News = Array.Empty<WorldEvent>();
    /// <summary>The land's own carts, wherever one stands and nobody has it by the shafts.</summary>
    public CartStands[] Carts = Array.Empty<CartStands>();
    public Battle[] Battles = Array.Empty<Battle>();
    public (Point From, Point To, BandGoal Goal, BandState State, int Size)[] Bands = Array.Empty<(Point, Point, BandGoal, BandState, int)>();
    public string[] Diary = Array.Empty<string>();
    /// <summary>Whose diary that is, or -1 for nobody.</summary>
    public int DiaryOf = -1;
    public double[] Prices = new double[World.Goods];
    public int Population, Trolls;
    public bool NorthHeld, EastHeld;
    /// <summary>How worn the ground is, cell by cell as <see cref="Tread"/> lays them out: 0 for grass, 255 for bare earth. The same array until the day it changes.</summary>
    public byte[] Ground = Array.Empty<byte>();
    public int GroundVersion;
    /// <summary>The town's own ground, finer: see <see cref="Sim.Ground.WornInTown"/>. It changes with <see cref="GroundVersion"/>.</summary>
    public byte[] TownGround = Array.Empty<byte>();
    /// <summary>Every house, by its number: where it stands and what of it is up. The same array until a house changes.</summary>
    public Home[] Homes = Array.Empty<Home>();

    // ---- of the wider land only; see RealmFrames ----
    public Settled[] Places = Array.Empty<Settled>();
    /// <summary>Trodden ground, tile by tile. A tile that has not changed is the same object as before.</summary>
    public WearTile[] Wear = Array.Empty<WearTile>();
    /// <summary>How much wood stands on each cell of the land, 0 to 255. The same array until it is looked at again.</summary>
    public byte[] Trees = Array.Empty<byte>();
    public Tent[] Tents = Array.Empty<Tent>();
    public Crossing[] Crossings = Array.Empty<Crossing>();
    public Work[] Works = Array.Empty<Work>();
    public Field[] Fields = Array.Empty<Field>(); public OpenField[] Commons = Array.Empty<OpenField>();
    public Counter[] Counters = Array.Empty<Counter>();
    /// <summary>Palisades, run by run, and the gates in them. The same arrays until one is begun or gets further.</summary>
    public WallRun[] Wall = Array.Empty<WallRun>(); public Gate[] Gates = Array.Empty<Gate>();
    public Camp[] Camps = Array.Empty<Camp>();
    /// <summary>The gallows that stand on the squares of places where somebody was put to death.</summary>
    public Plot[] Gallows = Array.Empty<Plot>();
    /// <summary>The chests places keep what they gather in.</summary>
    public Plot[] TaxChests = Array.Empty<Plot>();
    /// <summary>Beasts: those out at grass, and the few each family keeps about the house. The same array until it changes, which is once a day at most.</summary>
    public Herd[] Herds = Array.Empty<Herd>();
    /// <summary>The kitchen gardens. The same array until something in one changes.</summary>
    public Bed[] Beds = Array.Empty<Bed>();
    /// <summary>Fights in this hour. Whoever is in one has <see cref="Walker.Fights"/> set.</summary>
    public Fight[] Fights = Array.Empty<Fight>();
    /// <summary>Whom children creep up on in this hour, and when they are off again.</summary>
    public Prank[] Pranks = Array.Empty<Prank>();
    /// <summary>Fires burning out of doors in this hour. Whoever sits by one is a walker like any other, standing still and turned to it.</summary>
    public Fire[] Fires = Array.Empty<Fire>();
    /// <summary>The houses, by their number in <see cref="Homes"/>, whose hearth is lit in this hour: somebody cooks, or they keep warm.</summary>
    public int[] Smoke = Array.Empty<int>();
    /// <summary>What each <see cref="Ware"/> goes for in the largest market.</summary>
    public double[] WarePrices = Array.Empty<double>();
}

/// <summary>
/// Steps a world and turns each hour into a <see cref="Frame"/>. Each person starts where the last frame left them,
/// so nobody ever jumps.
/// </summary>
public sealed class FrameMaker
{
    public readonly World World;
    /// <summary>The person whose diary to keep. A view may set this from its own thread: each hour reads it once.</summary>
    public volatile int Follow = -1;
    int _following = -1;
    readonly Dictionary<int, (Point At, bool Hidden)> _last = new();
    readonly Dictionary<Warband, double> _marched = new();
    readonly List<Body> _bodies = new();
    readonly List<string> _diary = new();
    int _news, _battles, _groundAt = -1;
    byte[] _groundWas = Array.Empty<byte>(), _townWas = Array.Empty<byte>();
    Home[] _homes = Array.Empty<Home>();

    public FrameMaker(World world)
    {
        World = world;
        world.Watcher = (p, what) => { if (p.Id == _following) _diary.Add(what); };
        _news = world.Events.Count; _battles = world.Battles.Count;
    }

    /// <summary>Runs without making frames, for skipping time. Stops early when <paramref name="until"/> says so.</summary>
    public void Skip(int hours, Func<World, bool>? until = null)
    {
        for (int i = 0; i < hours && !(until?.Invoke(World) ?? false); i++) World.StepHour();
        _last.Clear(); _marched.Clear(); _bodies.Clear(); _diary.Clear();
        _news = Math.Max(0, World.Events.Count - 6); _battles = World.Battles.Count;
    }

    static Look LookOf(Person p, int day) => p.Side == Side.Trolls ? p.Job == Job.Warrior ? Look.TrollWarrior : Look.Troll
        : !p.IsAdult(day) ? Look.Child : p.Job == Job.Guard ? Look.Guard : p.TripDays > 0 && p.Place == Place.Road ? Look.Carter : Look.Commoner;

    public Frame Next()
    {
        var w = World;
        _diary.Clear();
        _following = Follow;
        var f = new Frame { Day = w.Day, Hour = w.Hour, Season = w.Season, DiaryOf = _following };
        int now = w.Day * 24 + w.Hour;
        w.StepHour();
        var walkers = new Walker[w.People.Count];
        int n = 0;
        var placed = new HashSet<int>();

        f.Battles = w.Battles.Skip(_battles).ToArray(); _battles = w.Battles.Count;
        var fell = new Dictionary<int, Walker>();
        foreach (var b in f.Battles) StageBattle(b);
        var bands = new List<(Point, Point, BandGoal, BandState, int)>();
        foreach (var b in w.Bands) MoveBand(b);
        foreach (var gone in _marched.Keys.Where(b => !w.Bands.Contains(b)).ToList()) _marched.Remove(gone);
        f.Bands = bands.ToArray();

        w.WalkEveryone();
        foreach (var p in w.People)
        {
            if (!p.Alive || placed.Contains(p.Id)) continue;
            if (p.Side == Side.Trolls) f.Trolls++; else f.Population++;
            var to = w.PositionOf(p);
            bool hidden = World.Indoors(p);
            var walker = New(p, to, hidden);
            walker.Works = p.Place == Place.Work;
            walker.Facing = (float)w.FacingOf(p);
            if (Map.Distance(walker.From, to) > 1)
            {
                if (p.Place == Place.Road) { walker.Path = w.Ground.Way(walker.From, to, p.Seed); walker.Metres1 = TownPlan.Length(walker.Path); walker.Start = 0; walker.Stop = 1; }
                else
                {
                    var o = w.OutingFrom(p, walker.From);
                    walker.Path = o.Path; walker.Metres1 = o.Metres; walker.Start = o.Start; walker.Stop = o.Stop; walker.Halts = o.Halts.Count > 0 ? o.Halts : null;
                }
                // Each keeps to a side of the way, and wagons to the middle of their lane.
                if (p.Side == Side.Town) { walker.Lane = true; walker.Across = (float)((World.Own(p.Seed, 15) - 0.5) * 2.2); }
            }
            Add(walker);
        }

        f.Walkers = walkers; f.Count = n;
        _bodies.RemoveAll(b => b.UntilHour <= now);
        f.Bodies = _bodies.ToArray();
        // The fallen lie as they fell: the same way round, and dressed as they were in the fight.
        foreach (var b in f.Battles)
            foreach (int id in b.Fallen)
                if (_last.Remove(id, out var at))
                    _bodies.Add(fell.TryGetValue(id, out var x) ? new Body(at.At, x.Look, x.Facing, now + 14, id, x.Job)
                        : new Body(at.At, LookOf(w.People[id], w.Day), id * 2.4f % 6.283f, now + 14, id, w.People[id].Job));
        f.HouseStages = new byte[w.Houses.Count]; f.HouseWork = new byte[w.Houses.Count]; f.HouseLived = new bool[w.Houses.Count];
        for (int i = 0; i < w.Houses.Count; i++)
        {
            var h = w.Houses[i];
            f.HouseStages[i] = (byte)h.Stage; f.HouseLived[i] = h.Household >= 0;
            f.HouseWork[i] = (byte)Math.Clamp(h.Work / House.StageWork * 255, 0, 255);
        }
        List<int>? changed = null;
        for (int i = 0; i < w.Houses.Count; i++) if (i >= _homes.Length || _homes[i].Version != w.Houses[i].Version) (changed ??= new()).Add(i);
        if (changed != null)
        {
            var homes = new Home[w.Houses.Count]; Array.Copy(_homes, homes, Math.Min(_homes.Length, homes.Length));
            foreach (int i in changed) { var h = w.Houses[i]; homes[i] = new Home(h.Pitch.Place, h.Design, h.Complete ? null : h.Standing().ToArray(), h.Version, h.Stage == House.Finished); }
            _homes = homes;
        }
        f.Homes = _homes;
        f.News = w.Events.Skip(_news).ToArray(); _news = w.Events.Count;
        f.Diary = _diary.ToArray();
        Array.Copy(w.AveragePrice, f.Prices, World.Goods);
        if (_groundAt != w.Ground.Version) { _groundAt = w.Ground.Version; _groundWas = w.Ground.Worn(); _townWas = w.Ground.WornInTown(); }
        f.Ground = _groundWas; f.TownGround = _townWas; f.GroundVersion = _groundAt;
        f.NorthHeld = w.Held(Site.NorthBridge); f.EastHeld = w.Held(Site.EastBridge);
        return f;

        Walker New(Person p, Point to, bool hidden)
        {
            var from = _last.TryGetValue(p.Id, out var was) ? was : (At: to, Hidden: hidden);
            return new Walker { Id = p.Id, Look = LookOf(p, w.Day), Job = p.Job, From = from.At, To = to, HiddenBefore = from.Hidden, HiddenAfter = hidden, FallsAt = 2, Facing = p.Id * 2.4f % 6.283f };
        }
        void Add(Walker x) { placed.Add(x.Id); walkers[n++] = x; _last[x.Id] = (x.To, x.HiddenAfter); }

        // Both sides run to the place, meet in ranks, and the fallen drop one by one.
        void StageBattle(Battle b)
        {
            var falls = new Dictionary<int, float>();
            for (int i = 0; i < b.Fallen.Count; i++) falls[b.Fallen[i]] = 0.42f + 0.5f * (i + 0.5f) / b.Fallen.Count;
            Rank(b.Trolls, false); Rank(b.Defenders, true);

            void Rank(List<int> side, bool town)
            {
                for (int i = 0; i < side.Count; i++)
                {
                    var p = w.People[side[i]];
                    if (placed.Contains(p.Id)) continue;
                    if (p.Alive) { if (p.Side == Side.Trolls) f.Trolls++; else f.Population++; }
                    var (spot, facing) = Ranks.Spot(b.Site, i, side.Count, town);
                    var x = New(p, spot, false);
                    x.Look = p.Side == Side.Trolls ? Look.TrollWarrior : p.Job == Job.Guard ? Look.Guard : Look.Commoner;
                    // Whoever is in their place already stands there; the rest run to it.
                    if (Map.Distance(x.From, x.To) > 0.5)
                    {
                        x.Path = p.Side == Side.Trolls ? new() { x.From, x.To } : w.Ground.Way(x.From, x.To, p.Seed);
                        x.Metres1 = TownPlan.Length(x.Path);
                        x.Stop = Math.Min(0.3f + 0.08f * (p.Id * 0.618f % 1), (float)(0.02 + x.Metres1 / 400));
                    }
                    x.Facing = facing;
                    x.Fights = true;
                    if (falls.TryGetValue(p.Id, out float at)) { x.FallsAt = at; fell[p.Id] = x; }
                    Add(x);
                }
            }
        }

        void MoveBand(Warband b)
        {
            var road = Map.MarchRoute(b.Target);
            double length = TownPlan.Length(road), whole = Math.Ceiling(length / Map.WarbandMetresPerHour);
            bool fought = b.Members.Count > 0 && placed.Contains(b.Members[0]);
            bool back = b.State == BandState.Returning;
            bool forming = b.State == BandState.Forming;
            double to = b.State == BandState.Holding || forming ? length : back ? length * (b.HoursLeft / whole) : length * (1 - b.HoursLeft / whole);
            double from = _marched.TryGetValue(b, out double m) ? m : b.State == BandState.Marching ? Math.Max(0, to - length / whole) : to;
            _marched[b] = to;
            bands.Add((TownPlan.Along(road, from), TownPlan.Along(road, to), b.Goal, b.State, b.Members.Count));
            if (fought) { return; }
            if (back) { road.Reverse(); from = length - from; to = length - to; }
            bool holding = b.State == BandState.Holding;
            for (int i = 0; i < b.Members.Count; i++)
            {
                var p = w.People[b.Members[i]];
                f.Trolls++;
                const int files = 3;
                float across = (i % files - 1f) * 3.1f, behind = i / files * 3.6f + p.Id * 0.618f % 1.2f;
                var at = TownPlan.Along(road, to - behind);
                var before = TownPlan.Along(road, to - behind - 2);
                double dx = at.X - before.X, dy = at.Y - before.Y, n1 = Math.Max(0.01, Math.Sqrt(dx * dx + dy * dy));
                if (holding) { dx = b.Target == Site.EastBridge ? -1 : 0; dy = b.Target == Site.EastBridge ? 0 : -1; n1 = 1; var c = Map.Of(b.Target); double d = 14 - i / files * 3.4; at = new(c.X + dx * d, c.Y + dy * d); }
                var end = new Point(at.X - dy / n1 * across, at.Y + dx / n1 * across);
                float facing = (float)Math.Atan2(dy, dx);
                // Forming up, they stand in the line they will fight in, so that nobody shifts when the fight begins.
                if (forming) (end, facing) = Ranks.Spot(b.Target, i, b.Members.Count, false);
                var x = New(p, end, false);
                x.Look = Look.TrollWarrior;
                x.Facing = facing;
                if (!_last.ContainsKey(p.Id) && !forming) { var s = TownPlan.Along(road, from - behind); x.From = new(s.X - dy / n1 * across, s.Y + dx / n1 * across); }
                if (forming)
                {
                    // Off the road and into line: the last stretch of the march takes most of an hour, closing a gap takes a moment.
                    double far = Map.Distance(x.From, end);
                    if (far > 0.5) { x.Path = new() { x.From, end }; x.Metres1 = far; x.Stop = far > 60 ? 0.8f + 0.15f * (p.Id * 0.618f % 1) : 0.1f; }
                }
                else if (Math.Abs(to - from) > 1)
                {
                    x.Path = road; x.Metres0 = from; x.Metres1 = to; x.Across = across; x.Behind = behind; x.Stop = holding ? 0.95f : 1;
                }
                else if (Map.Distance(x.From, end) > 0.5) { x.Path = new() { x.From, end }; x.Metres1 = Map.Distance(x.From, end); x.Stop = 0.1f; }   // close ranks
                Add(x);
            }
        }
    }

    static readonly string[] Trades = { "no trade", "farmer", "baker", "woodcutter", "miner", "smith", "carter", "builder", "guard", "healer", "innkeeper", "forager", "warrior" };

    /// <summary>What a stranger could learn about someone by asking around.</summary>
    public (string Name, string Line, string[] Facts) Describe(int id)
    {
        var w = World; var p = w.People[id];
        string trade = p.Side == Side.Trolls ? p.Job == Job.Warrior ? "troll warrior" : "troll forager" : p.IsAdult(w.Day) ? Trades[(int)p.Job] : "child";
        string line = $"{char.ToUpper(trade[0])}{trade[1..]}, aged {p.AgeYears(w.Day)}";
        if (!p.Alive) return (p.Name, line, new[] { "Dead or gone." });
        var facts = new List<string>();
        facts.Add(p.Place switch
        {
            Place.Home => w.Asleep(p) ? "Asleep at home" : "At home", Place.Out => "Out and about", Place.Visit => p.With >= 0 ? $"Visiting {w.People[p.With].Name}" : "Visiting a friend", Place.Work => "At work", Place.Market => "Shopping at the market", Place.Inn => "Drinking at an inn",
            Place.Road => "On the north road with a cart", Place.Jail => "In the gaol", Place.Camp => "At the camp in the hills", _ => "Marching with a warband"
        } + (p.Health < 60 ? ", wounded" : p.Sick ? ", unwell" : p.HungryDays > 0 ? ", hungry" : ""));
        if (p.Side == Side.Town && p.Nature.InWords() is { Length: > 0 } like) facts.Add(like);
        if (p.Household >= 0)
        {
            var h = w.Households[p.Household];
            facts.Add($"Household of {h.Members.Count} with {h.Coins:N0} coins and {h.Bread} loaves");
            facts.Add(h.House >= 0 ? "Has a roof of their own" : "Sleeps in a tent outside the walls");
            if (p.Spouse >= 0) facts.Add($"Married to {w.People[p.Spouse].Name}");
        }
        foreach (var m in p.Memories)
        {
            if (m.Kind == MemoryKind.None || w.FeelingAbout(p, m.Who) == 0) continue;
            string who = m.Who >= 0 ? w.People[m.Who].Name : "";
            facts.Add(m.Kind switch
            {
                MemoryKind.GoodTrade => $"Trusts {who} for a fair deal", MemoryKind.Robbed => $"Was robbed by {who}",
                MemoryKind.Friend => $"Friends with {who}", _ => "Hates the trolls for what they did"
            });
        }
        return (p.Name, line, facts.ToArray());
    }
}

/// <summary>Where each fighter stands when two sides meet at a place: the trolls in line on the side they came from, the place's own people facing them.</summary>
public static class Ranks
{
    /// <summary>The spot and the facing of the fighter numbered <paramref name="i"/> of <paramref name="count"/> on one side.</summary>
    public static (Point At, float Facing) Spot(Site site, int i, int count, bool town)
    {
        var road = Map.MarchRoute(site);
        var centre = road[^1];
        double dx = centre.X - road[^2].X, dy = centre.Y - road[^2].Y, len = Math.Sqrt(dx * dx + dy * dy);
        if (site == Site.NorthBridge) { dx = 0; dy = -1; len = 1; }
        if (site == Site.EastBridge) { dx = -1; dy = 0; len = 1; }
        dx /= len; dy /= len;                                    // the way the trolls are facing
        bool narrow = site is Site.NorthBridge or Site.EastBridge;      // a bridge is nine metres wide
        int sign = town ? 1 : -1, files = town ? narrow ? 5 : 40 : narrow ? 3 : 30;
        double gap = town ? 1.6 : 3.1;
        double depth = sign * (1.1 + i / files * gap), across = (i % files - (Math.Min(files, count) - 1) / 2.0) * gap + (i / files % 2) * 0.5;
        return (new(centre.X + dx * depth - dy * across, centre.Y + dy * depth + dx * across), (float)Math.Atan2(-dy * sign, -dx * sign));
    }
}
