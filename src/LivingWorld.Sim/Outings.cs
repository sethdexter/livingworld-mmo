namespace LivingWorld.Sim;

/// <summary>A stop on the way: how far along, from when until when in parts of the hour, and which way they face.</summary>
public readonly record struct Halt(double Metres, float From, float Until, float Facing);

/// <summary>One person's walk through an hour: the way they chose, when they set off, and where they stopped and why.</summary>
public sealed class Outing
{
    public List<Point> Path = null!;
    public double Metres;
    public float Start, Stop;
    public List<Halt> Halts = new();
    /// <summary>Who they stopped to talk to, or -1.</summary>
    public int Met = -1;

    /// <summary>How far along the way they are at a part of the hour, and the stop they are making, if any.</summary>
    public static double Gone(double metres, float start, float stop, IReadOnlyList<Halt>? halts, double t, out Halt? at)
    {
        at = null;
        if (t <= start) return 0;
        if (t >= stop) return metres;
        double stood = 0, waits = 0;
        if (halts != null)
            foreach (var h in halts)
            {
                stood += h.Until - h.From;
                if (t >= h.Until) waits += h.Until - h.From;
                else if (t >= h.From) { at = h; return h.Metres; }
            }
        return metres * Math.Clamp((t - start - waits) / Math.Max(1e-6, stop - start - stood), 0, 1);
    }
    public Point At(double t) => TownPlan.Along(Path, Gone(Metres, Start, Stop, Halts, t, out _));

    double Speed { get { double stood = 0; foreach (var h in Halts) stood += h.Until - h.From; return Metres / Math.Max(1e-6, Stop - Start - stood); } }

    /// <summary>
    /// Breaks off at a part of the hour, steps over to a spot near by, stays there for a while and goes on. False if
    /// there is not the time for it.
    /// </summary>
    internal bool StepAside(double t, Point to, float stay, float facing)
    {
        double at = Gone(Metres, Start, Stop, Halts, t, out var halt), speed = Speed;
        if (halt != null || t <= Start || t >= Stop) return false;
        double extra = 0, left = at; int i = 1;
        while (i < Path.Count - 1 && left > Map.Distance(Path[i - 1], Path[i])) left -= Map.Distance(Path[i - 1], Path[i++]);
        var here = TownPlan.Along(Path, at);
        double there = Map.Distance(here, to);
        extra = there + Map.Distance(to, Path[i]) - Map.Distance(here, Path[i]);
        float longer = (float)(extra / speed) + stay;
        if (Stop + longer > 1) return false;
        Path.Insert(i, here); Path.Insert(i + 1, to);
        Metres += extra;
        for (int k = 0; k < Halts.Count; k++) if (Halts[k].From > t) Halts[k] = Halts[k] with { Metres = Halts[k].Metres + extra, From = Halts[k].From + longer, Until = Halts[k].Until + longer };
        float arrives = (float)(t + there / speed);
        Halts.Add(new Halt(at + there, arrives, arrives + stay, facing));
        Halts.Sort((a, b) => a.From.CompareTo(b.From));
        Stop += longer;
        return true;
    }
}

public sealed partial class World
{
    Ground? _ground;
    /// <summary>The ground they all walk on, and what their feet have made of it.</summary>
    public Ground Ground => _ground ??= Ground.Of(Houses.Count + TownPlan.InnPlots);

    Outing?[] _outings = Array.Empty<Outing?>(); int _outingsAt = -1;

    /// <summary>Gates with a warband before them or coming. People go round by another.</summary>
    int GatesShunned()
    {
        int shun = 0;
        foreach (var b in Bands)
            if (b.State != BandState.Returning)
            {
                var at = PositionOf(b);
                for (int g = 0; g < TownPlan.Gates.Length; g++) if (Map.Distance(at, TownPlan.Gates[g]) < 450) shun |= 1 << g;
            }
        return shun;
    }

    /// <summary>
    /// The walk someone took in the hour just lived, or null if they stayed put or are on the far road. They choose the way, what
    /// to look at in passing and how long to stay over it; all of it follows from who they are and the hour it is.
    /// </summary>
    public Outing? OutingOf(Person p)
    {
        if (_outingsAt == Now && p.Id < _outings.Length) return _outings[p.Id];
        if (p.Place is Place.Road or Place.Warband) return null;
        Point from = p.LastPlace is Place.Road or Place.Warband ? HomeOf(p) : p.WasAt, to = Spot(p, p.Place);
        return Map.Distance(from, to) < 1 ? null : Outing(p, from, to, _shunned);
    }
    int _shunned;

    /// <summary>The same, for somebody who was last seen somewhere else than their day had them, after a fight for one.</summary>
    internal Outing OutingFrom(Person p, Point from) => OutingOf(p) is { } o && Map.Distance(o.Path[0], from) < 1 ? o : Outing(p, from, Spot(p, p.Place), _shunned);

    Outing Outing(Person p, Point from, Point to, int shun)
    {
        if (p.Side != Side.Town) return Plain(new() { from, to });
        double R(int n) => Own(p.Seed, Now, 40 + n);
        // What they stop for on the way: other stalls before the one they end at, or a turn round the houses for its own sake.
        var via = new List<(Point At, double Stay, Point Faces)>();
        if (p.Place == Place.Market)
        {
            int looks = R(0) < 0.3 + 0.5 * p.Nature.Careful ? 1 + (int)(R(1) * 2) : 0;       // the careful compare prices
            for (int i = 0; i < looks; i++) { var s = TownPlan.Stalls[(int)(R(2 + i) * TownPlan.Stalls.Length)]; via.Add((Map.About(s.Front, 1.5, p.Seed + Now + i), 0.03 + 0.1 * R(5 + i), s.At)); }
        }
        else if (p.Place == Place.Out)
        {
            int turns = (int)(R(0) * (1 + 2.6 * p.Nature.Restless));
            for (int i = 0; i < turns; i++) { var at = Map.About(to, 60 + 120 * p.Nature.Restless, p.Seed + Now * 3 + i); if (Ground.Open(at) && TownPlan.InTown(at) == TownPlan.InTown(to)) via.Add((at, 0.02 + 0.08 * R(5 + i), Map.About(at, 9, p.Seed + Now + i))); }
        }
        double pace = PaceOf(p);
        while (true)
        {
            var path = new List<Point>(); var stops = new List<(double Metres, double Stay, float Facing)>();
            var at = from; double metres = 0, stands = 0;
            foreach (var (stop, stay, faces) in via)
            {
                var leg = Ground.Way(at, stop, p.Seed, shun); metres += TownPlan.Length(leg);
                path.AddRange(path.Count > 0 ? leg.Skip(1) : leg);
                stops.Add((metres, stay, (float)Math.Atan2(faces.Y - stop.Y, faces.X - stop.X))); stands += stay; at = stop;
            }
            var last = Ground.Way(at, to, p.Seed, shun); metres += TownPlan.Length(last); path.AddRange(path.Count > 0 ? last.Skip(1) : last);
            double takes = metres / pace + stands;
            if (takes > 0.97 && via.Count > 0) { via.RemoveAt(via.Count - 1); continue; }
            takes = Math.Min(1, takes);
            double start = (1 - takes) * Own(p.Seed, Now, 14) * 0.95, moving = Math.Max(1e-6, takes - stands), waited = 0;
            var o = new Outing { Path = path, Metres = metres, Start = (float)start, Stop = (float)(start + takes) };
            foreach (var (m, stay, facing) in stops) { double t = start + moving * m / metres + waited; o.Halts.Add(new Halt(m, (float)t, (float)(t + stay), facing)); waited += stay; }
            return o;
        }
        Outing Plain(List<Point> path)
        {
            double m = TownPlan.Length(path), t = Math.Min(1, m / PaceOf(p)), s = (1 - t) * Own(p.Seed, Now, 14) * 0.95;
            return new Outing { Path = path, Metres = m, Start = (float)s, Stop = (float)(s + t) };
        }
    }

    /// <summary>How near friends have to pass, in metres, to see each other and stop.</summary>
    const double InSight = 16;

    /// <summary>
    /// Works out everybody's walk through the hour just lived, and then who ran into whom: friends and family who pass in sight of one
    /// another cross over and talk, for as long as the two of them have time for. Only wanted where somebody is watching.
    /// </summary>
    internal void WalkEveryone()
    {
        if (_outingsAt == Now) return;
        _outingsAt = -1;
        var all = new Outing?[People.Count];
        _ = Ground;        // there before the others want it
        Parallel.For(0, People.Count, i => { if (People[i].Alive) all[i] = OutingOf(People[i]); });      // nobody's way depends on another's, so the order does not matter
        foreach (var p in People)
        {
            if (all[p.Id] is not { Met: < 0 } mine || p.Side != Side.Town) continue;
            if (p.Spouse >= 0) Pass(p.Spouse);
            foreach (var m in p.Memories) if (m.Kind == MemoryKind.Friend && m.Who >= 0 && mine.Met < 0 && FeelingAbout(p, m.Who) > 0) Pass(m.Who);

            void Pass(int id)
            {
                var other = People[id];
                if (!other.Alive || other.Side != Side.Town || other.Place is Place.Road or Place.Warband or Place.Jail) return;
                var theirs = all[id];
                if (theirs is { Met: >= 0 } || theirs == null && Indoors(other)) return;
                // The talkative and the unhurried stop for longer. Some only nod.
                float talk = (float)((p.Nature.Sociable + other.Nature.Sociable) * (1.3 - 0.5 * (p.Nature.Brisk + other.Nature.Brisk)) * 0.16 * (0.3 + 0.7 * Own(p.Seed, Now, 47)));
                if (talk < 0.02) return;
                if (mine.Path is var mp && theirs != null && !Near(mp, theirs.Path)) return;
                for (float t = Math.Max(mine.Start, theirs?.Start ?? 0) + 0.02f; t < Math.Min(mine.Stop, theirs?.Stop ?? 1); t += 0.02f)
                {
                    Point a = mine.At(t), b = theirs?.At(t) ?? Spot(other, other.Place);
                    double d = Map.Distance(a, b);
                    if (d > 250) { t += (float)((d - 100) / 7500); continue; }        // they cannot meet for a while yet
                    if (d > InSight || !Ground.Open(a) || !Ground.Open(b)) continue;
                    double ux = d < 0.1 ? 1 : (b.X - a.X) / d, uy = d < 0.1 ? 0 : (b.Y - a.Y) / d, facing = Math.Atan2(uy, ux);
                    talk = Math.Min(talk, 0.985f - mine.Stop - 0.01f); if (theirs != null) talk = Math.Min(talk, 0.985f - theirs.Stop - 0.01f);
                    if (talk < 0.02) return;
                    if (theirs == null) { if (mine.StepAside(t, new(b.X - ux * 1.3, b.Y - uy * 1.3), talk, (float)facing)) mine.Met = id; return; }
                    Point mid = Map.Between(a, b, 0.5);
                    if (!mine.StepAside(t, new(mid.X - ux * 0.65, mid.Y - uy * 0.65), talk, (float)facing)) return;
                    mine.Met = id;
                    if (theirs.StepAside(t, new(mid.X + ux * 0.65, mid.Y + uy * 0.65), talk, (float)(facing + Math.PI))) theirs.Met = p.Id;
                    return;
                }
            }
        }
        _outings = all; _outingsAt = Now;
    }

    /// <summary>Whether two ways come anywhere near each other at all.</summary>
    static bool Near(List<Point> a, List<Point> b)
    {
        double ax0 = a.Min(p => p.X), ax1 = a.Max(p => p.X), ay0 = a.Min(p => p.Y), ay1 = a.Max(p => p.Y);
        return b.Max(p => p.X) > ax0 - InSight && b.Min(p => p.X) < ax1 + InSight && b.Max(p => p.Y) > ay0 - InSight && b.Min(p => p.Y) < ay1 + InSight;
    }

    /// <summary>The hour's feet on the ground. A few walks are followed for all the rest; now and then the grass is seen to have grown.</summary>
    void TreadGround()
    {
        _shunned = Bands.Count > 0 ? GatesShunned() : 0;
        for (int i = (int)(Own(Now, 71) * Tread.OneIn); i < People.Count; i += Tread.OneIn)
            if (People[i] is { Alive: true, Side: Side.Town } p && p.Place is not (Place.Road or Place.Warband) && Map.Distance(p.WasAt, Spot(p, p.Place)) is > 1 and < 4000) Ground.Walked(Ground.Way(p.WasAt, Spot(p, p.Place), p.Seed, _shunned));
        if (Hour == 0 && Day % Tread.Every == 0) Ground.Grow(Houses.Count + TownPlan.InnPlots);
    }
}
