namespace LivingWorld.Sim;

/// <summary>What a fighter has in hand. How someone fights comes from this and nothing else: there are no fighting classes.</summary>
public enum Arm { None, Spear, SwordAndShield, Maul, Axe, Pick, Hammer }

/// <summary>One thing to fight with, and what it brings: every one gives some offence, some defence or some use to others.</summary>
/// <param name="Brings">What it is good for, in a few words, for whoever is choosing.</param>
/// <param name="Reach">How far it strikes, in metres, from the middle of the one who wields it to the middle of a troll.</param>
/// <param name="Harm">What one blow takes from a troll's hundred.</param>
/// <param name="Seconds">How long the whole swing takes. The wielder stands rooted for it.</param>
/// <param name="LandsAt">How far through the swing the blow lands, from 0 to 1.</param>
/// <param name="Reel">How long a troll struck by it reels and can do nothing, in seconds.</param>
/// <param name="Fells">True if a blow lays a troll on its back.</param>
/// <param name="Guards">True if it comes with a shield to raise.</param>
/// <param name="Breaks">True if a blow stops a club that is already on its way. From anything lighter, a troll in mid-swing takes the hurt and swings on.</param>
public readonly record struct Weapon(Arm Arm, string Name, string Brings, double Reach, int Harm, double Seconds, double LandsAt, double Reel, bool Fells = false, bool Guards = false, bool Breaks = false);

/// <summary>
/// The numbers behind a fight between one person and the trolls who come at them. They are all here, and only here,
/// so they are easy to change. Nothing mends anyone during a fight: staying alive is a matter of reach, of timing,
/// of what is in the hand, of the ground, and of knowing when to leave.
/// </summary>
public static class Combat
{
    /// <summary>In the order of <see cref="Arm"/>. The tools of the trades are in the list: a woodcutter fights with the axe.</summary>
    public static readonly Weapon[] Weapons =
    {
        new(Arm.None, "nothing", "your feet: run", 0, 0, 0, 1, 0),
        new(Arm.Spear, "a spear", "reach: it strikes from beyond a troll's club", 3.3, 20, 0.7, 0.5, 0.3),
        new(Arm.SwordAndShield, "a sword and shield", "the shield: raised, it takes most of a blow from the front", 2.4, 17, 0.55, 0.4, 0.25, Guards: true),
        new(Arm.Maul, "a maul", "it lays a troll on its back, for anyone to strike", 2.6, 34, 1.15, 0.625, 0, Fells: true, Breaks: true),
        new(Arm.Axe, "a felling axe", "a heavy cut", 2.3, 27, 0.85, 0.625, 0.3),
        new(Arm.Pick, "a pick", "the heaviest blow of the tools, and the slowest", 2.3, 31, 1.05, 0.625, 0.3),
        new(Arm.Hammer, "a mason's hammer", "quick, and it stops a club in mid-swing", 2.1, 13, 0.5, 0.75, 0.8, Breaks: true),
    };
    public static Weapon Of(Arm arm) => Weapons[(int)arm];

    public const int TrollHealth = 100;
    /// <summary>What a troll's club takes from a person's hundred: the third blow kills.</summary>
    public const int TrollHarm = 34;
    /// <summary>
    /// How far a club strikes, middle to middle, and how near a troll comes before it swings. The swing is aimed
    /// when it starts and lands where it was aimed, so there is the wind-up in which to step out of its reach.
    /// </summary>
    public const double TrollReach = 2.7, TrollStandsOff = 2.2;
    /// <summary>A troll's swing in seconds, how far through it the club lands, and the breath it takes before the next.</summary>
    public const double TrollSwing = 1.05, TrollLandsAt = 0.4, TrollRests = 0.9;
    /// <summary>Metres a second. Slower than a person walks, let alone runs: nobody has to stay and fight.</summary>
    public const double TrollPace = 2.6;
    /// <summary>Half the width of the arc a club sweeps, and of the arcs a person's blow and a raised shield cover, in radians.</summary>
    public const double TrollArc = 1.05, StrikeArc = 0.9, ShieldArc = 1.3;
    /// <summary>The share of a blow that still gets through a raised shield.</summary>
    public const double ShieldLets = 0.25;
    /// <summary>How long a troll laid on its back takes to get up, in seconds, and how long a person struck is unable to strike back.</summary>
    public const double TrollDown = 2.0, Winded = 0.4;
    /// <summary>
    /// How near someone must come before a troll warrior goes for them, how far it follows them, how far it will go
    /// from its place in the band, and how many come at one person at once.
    /// </summary>
    public const double Notice = 9, Leash = 18, FromRanks = 34;
    public const int AtOnce = 3;
    /// <summary>How long a troll pushes at something in its way before giving up, and how long it then leaves its quarry alone, in seconds.</summary>
    public const double GivesUpAfter = 4, LeavesAlone = 6;
    /// <summary>How near to each other trolls will stand, and how long one walks after its band before it is counted as back in it.</summary>
    public const double Apart = 2.4, CatchesUpIn = 14;

    /// <summary>What someone struck down wakes with, and how a wound mends: so much an hour, once so many hours have passed since the last blow.</summary>
    public const int WakesWith = 20, MendsPerHour = 3, MendsAfterHours = 2;
    /// <summary>Below this, a person limps and cannot run.</summary>
    public const int Limps = 40;
}

public enum FoeDoing { Coming, Swinging, Resting, Reeling, Down, Leaving }

/// <summary>A troll that has left its band's ranks to go for someone.</summary>
public sealed class Foe
{
    public int Id;
    public Point At;
    /// <summary>Where its band has it stand. It goes back there when the fight is over.</summary>
    public Point Home;
    public double Facing;
    public int Health = Combat.TrollHealth;
    public FoeDoing Doing;
    /// <summary>Seconds into what it is doing now, and how long that lasts when it is reeling.</summary>
    public double Clock, Lasts;
    /// <summary>Whether the swing in hand has already landed or missed.</summary>
    public bool Swung;
    /// <summary>Metres walked, for whoever draws its stride.</summary>
    public double Walked;
    /// <summary>Seconds it has been unable to get any nearer, and seconds for which it will leave its quarry alone.</summary>
    public double Stuck, Wary;
    public bool Hurt => Health < Combat.Limps;

    /// <summary>
    /// The soonest its club could land on someone who stays at a spot, in seconds from now. Whoever means to strike
    /// it first has to have a blow that lands sooner than that.
    /// </summary>
    public double ClubIn(Point at)
    {
        double lands = Combat.TrollSwing * Combat.TrollLandsAt;
        double walk = Math.Max(0, Map.Distance(At, at) - Combat.TrollStandsOff) / (Combat.TrollPace * (Hurt ? 0.7 : 1));
        return Doing switch
        {
            FoeDoing.Swinging => Swung ? Combat.TrollSwing - Clock + Combat.TrollRests + lands : lands - Clock,
            FoeDoing.Resting => Combat.TrollRests - Clock + lands,
            FoeDoing.Reeling => Lasts - Clock + walk + lands,
            FoeDoing.Down => Combat.TrollDown - Clock + walk + lands,
            FoeDoing.Leaving => double.PositiveInfinity,
            _ => walk + lands,
        };
    }
}

public enum FrayNews
{
    /// <summary>A troll is hit and reels.</summary>
    FoeStruck,
    /// <summary>A troll is laid on its back.</summary>
    FoeFelled,
    /// <summary>A troll is killed. It is no longer among the foes.</summary>
    FoeKilled,
    /// <summary>A troll has gone back to its place in the band. It is no longer among the foes.</summary>
    FoeLeft,
    /// <summary>The person's blow met nothing.</summary>
    Swished,
    /// <summary>A club lands on the person.</summary>
    Struck,
    /// <summary>A club lands on the raised shield.</summary>
    Guarded,
    /// <summary>A club comes down where the person no longer is.</summary>
    Dodged,
    /// <summary>The person is struck down.</summary>
    StruckDown,
}

public readonly record struct FrayEvent(FrayNews What, int Foe, int Harm, Point At, double Facing);

/// <summary>
/// One person on foot and the trolls who have come for them, a moment at a time. It knows nothing of how it is
/// drawn or of the rest of the world: whoever runs it says where the person is, and is told what happened.
/// </summary>
public sealed class Fray
{
    public readonly List<Foe> Foes = new();
    readonly Settler _who;
    readonly List<FrayEvent> _news = new();
    /// <summary>Trolls that went back to their band hurt. They are no better when they come again.</summary>
    readonly Dictionary<int, int> _hurt = new();
    double _swing = -1, _toward, _winded;
    bool _landed;
    Weapon _with;

    public Fray(Settler who) => _who = who;

    /// <summary>True while a blow is on its way. The wielder is rooted until it is done.</summary>
    public bool Swinging => _swing >= 0;
    /// <summary>How far through the swing, from 0 to 1.</summary>
    public double SwingPart => _swing < 0 || _with.Seconds <= 0 ? 0 : Math.Min(1, _swing / _with.Seconds);
    /// <summary>What the blow on its way is struck with, and which way.</summary>
    public Weapon SwungWith => _with;
    public double SwungToward => _toward;
    /// <summary>Seconds left of being too shaken by a blow to strike back.</summary>
    public double Winded => _winded;

    public Foe? Find(int id)
    {
        foreach (var f in Foes) if (f.Id == id) return f;
        return null;
    }

    /// <summary>A troll notices the person and comes for them, if fewer than can get at one person are doing so already.</summary>
    public bool Join(int id, Point at, double facing)
    {
        if (_who.Health <= 0 || Find(id) != null) return false;
        if (AtThem() >= Combat.AtOnce) return false;
        Foes.Add(new Foe { Id = id, At = at, Home = at, Facing = facing, Health = _hurt.TryGetValue(id, out int left) ? left : Combat.TrollHealth });
        return true;
    }

    /// <summary>The fight is over for now: every troll turns back to its band.</summary>
    public void Break()
    {
        foreach (var f in Foes)
        {
            f.Wary = Combat.LeavesAlone;
            // One already on its way back keeps the time it has been walking: it is not started again.
            if (f.Doing != FoeDoing.Leaving) { f.Doing = FoeDoing.Leaving; f.Clock = 0; }
        }
        _swing = -1;
    }

    /// <summary>How many trolls are at the person just now, not counting those on their way back to the band.</summary>
    int AtThem()
    {
        int n = 0;
        foreach (var f in Foes) if (f.Doing != FoeDoing.Leaving) n++;
        return n;
    }

    /// <summary>Starts a blow with what is in hand, toward an angle on the map. False if one is already on its way, or there is nothing to strike with.</summary>
    public bool Strike(Arm arm, double toward)
    {
        var with = Combat.Of(arm);
        if (_swing >= 0 || _winded > 0 || with.Harm <= 0 || _who.Health <= 0) return false;
        // A dull edge bites less, and every blow dulls it.
        if (Upkeep.Of(arm) is { } gear) { with = with with { Harm = (int)Math.Round(with.Harm * _who.Keenness(gear)) }; _who.Stroke(gear); }
        _with = with; _toward = toward; _swing = 0; _landed = false;
        return true;
    }

    /// <summary>How far a troll's body reaches ahead of its middle, in metres: its way is looked along that much further than it means to step.</summary>
    const double Body = 1.0;
    /// <summary>The longest moment the fight is carried on by in one go, and the most of them worked through in one call, so that a slow frame and a quick one give the same fight.</summary>
    const double Moment = 1.0 / 60;
    const int MomentsAtMost = 30;

    /// <summary>Whether a troll's body can go from one spot to another: nothing solid on the way, nor just beyond it.</summary>
    static bool Passes(Func<Point, Point, bool>? clear, Point from, Point to)
    {
        if (clear == null) return true;
        double dx = to.X - from.X, dy = to.Y - from.Y, d = Math.Sqrt(dx * dx + dy * dy);
        return d < 1e-6 || clear(from, new Point(to.X + dx / d * Body, to.Y + dy / d * Body));
    }

    static double Turn(double from, double to)
    {
        double d = (to - from) % (2 * Math.PI);
        return d > Math.PI ? d - 2 * Math.PI : d < -Math.PI ? d + 2 * Math.PI : d;
    }

    /// <summary>Carries the fight on by a moment.</summary>
    /// <param name="at">Where the person is, and <paramref name="facing"/> which way they face, as an angle on the map.</param>
    /// <param name="guarding">True while a shield is held up. It is not, while a blow of their own is on its way.</param>
    /// <param name="inReach">False while the person is somewhere a troll cannot get at them: up a stair, on a wall.</param>
    /// <param name="clear">Whether the straight line between two spots is free of anything solid, at about chest height. Null on open ground. Neither a troll, nor a club, nor the person's own blow goes through a wall.</param>
    /// <returns>What happened, in order. The list is the same one each time: read it before the next call.</returns>
    public IReadOnlyList<FrayEvent> Step(double seconds, Point at, double facing, bool guarding, bool inReach = true, Func<Point, Point, bool>? clear = null)
    {
        _news.Clear();
        // Time that is not a time changes nothing. A long frame is worked through in short moments, so that a blow
        // lands at its own instant whatever the frame rate, and a frame longer than half a second is cut to that.
        if (!(seconds > 0) || double.IsInfinity(seconds)) return _news;
        int moments = Math.Min(MomentsAtMost, (int)Math.Ceiling(seconds / Moment - 1e-9));
        double each = Math.Min(seconds, MomentsAtMost * Moment) / moments;
        for (int i = 0; i < moments; i++) Carry(each, at, facing, guarding, inReach, clear);
        return _news;
    }

    void Carry(double seconds, Point at, double facing, bool guarding, bool inReach, Func<Point, Point, bool>? clear)
    {
        bool alive = _who.Health > 0;
        _winded = Math.Max(0, _winded - seconds);
        if (!alive) _swing = -1;

        // The person's own blow.
        if (_swing >= 0)
        {
            _swing += seconds;
            if (!_landed && _swing >= _with.Seconds * _with.LandsAt)
            {
                _landed = true;
                Foe? best = null;
                double nearest = double.MaxValue;
                // Whoever is out of the trolls' reach has them out of their own, and no blow goes through a wall.
                if (inReach)
                    foreach (var f in Foes)
                    {
                        double d = Map.Distance(at, f.At);
                        if (d > _with.Reach || d >= nearest) continue;
                        if (d > 0.5 && Math.Abs(Turn(_toward, Math.Atan2(f.At.Y - at.Y, f.At.X - at.X))) > Combat.StrikeArc) continue;
                        if (clear != null && !clear(at, f.At)) continue;
                        best = f; nearest = d;
                    }
                if (best == null) _news.Add(new(FrayNews.Swished, -1, 0, at, _toward));
                else
                {
                    best.Health -= _with.Harm;
                    best.Stuck = 0; best.Wary = 0;
                    if (best.Health <= 0)
                    {
                        Foes.Remove(best);
                        _news.Add(new(FrayNews.FoeKilled, best.Id, _with.Harm, best.At, best.Facing));
                    }
                    else if (_with.Fells)
                    {
                        best.Doing = FoeDoing.Down; best.Clock = 0;
                        _news.Add(new(FrayNews.FoeFelled, best.Id, _with.Harm, best.At, best.Facing));
                    }
                    else
                    {
                        // A troll already on its back stays there for as long as it had left, one in mid-swing swings
                        // on unless the blow is heavy enough to stop it, and one on its way back to the band turns
                        // round only if there is room for another at the person.
                        bool turns = best.Doing != FoeDoing.Leaving || AtThem() < Combat.AtOnce;
                        if (turns && best.Doing != FoeDoing.Down && (best.Doing != FoeDoing.Swinging || _with.Breaks))
                        {
                            // A blow never brings the next club sooner. A troll struck while it gets its breath reels
                            // and then has the rest of its breath still to get, and one struck while it reels goes on
                            // reeling for whichever is longer.
                            double owed = best.Doing == FoeDoing.Resting ? Combat.TrollRests - best.Clock : best.Doing == FoeDoing.Reeling ? best.Lasts - best.Clock - _with.Reel : 0;
                            best.Doing = FoeDoing.Reeling; best.Clock = 0; best.Lasts = _with.Reel + Math.Max(0, owed);
                        }
                        _news.Add(new(FrayNews.FoeStruck, best.Id, _with.Harm, best.At, best.Facing));
                    }
                }
            }
            if (_swing >= _with.Seconds) _swing = -1;
        }
        bool shield = guarding && _swing < 0 && alive;

        for (int i = Foes.Count - 1; i >= 0; i--)
        {
            var f = Foes[i];
            f.Clock += seconds;
            f.Wary = Math.Max(0, f.Wary - seconds);
            double gap = Map.Distance(f.At, at), toPerson = Math.Atan2(at.Y - f.At.Y, at.X - f.At.X);
            switch (f.Doing)
            {
                case FoeDoing.Leaving:
                    // Anyone who comes close again, or strikes it, has its attention back.
                    if (alive && inReach && f.Wary <= 0 && gap < Combat.Notice * 0.7 && Map.Distance(f.At, f.Home) < Combat.FromRanks && AtThem() < Combat.AtOnce) { f.Doing = FoeDoing.Coming; f.Clock = 0; f.Stuck = 0; break; }
                    // Back in its place, or its band has gone on faster than it can follow and it is taken to have caught up.
                    if (Walk(f, f.Home, seconds, null) < 0.6 || f.Clock > Combat.CatchesUpIn)
                    {
                        if (f.Health < Combat.TrollHealth) _hurt[f.Id] = f.Health;
                        Foes.RemoveAt(i);
                        _news.Add(new(FrayNews.FoeLeft, f.Id, 0, f.At, f.Facing));
                    }
                    break;

                case FoeDoing.Coming:
                    if (!alive || gap > Combat.Leash || Map.Distance(f.At, f.Home) > Combat.FromRanks) { f.Doing = FoeDoing.Leaving; f.Clock = 0; break; }
                    f.Facing += Turn(f.Facing, toPerson) * Math.Min(1, seconds * 8);
                    // Near enough to swing, if nothing solid stands between.
                    if (gap <= Combat.TrollStandsOff && inReach && (clear == null || clear(f.At, at))) { f.Doing = FoeDoing.Swinging; f.Clock = 0; f.Swung = false; f.Facing = toPerson; f.Stuck = 0; break; }
                    double before = gap;
                    if (inReach && gap > Combat.TrollStandsOff) Walk(f, at, seconds, clear, Combat.TrollStandsOff * 0.9);
                    // A wall in the way, or a quarry out of reach overhead: it pushes for a while and then gives it up.
                    if (Map.Distance(f.At, at) > before - Combat.TrollPace * seconds * 0.2) f.Stuck += seconds; else f.Stuck = 0;
                    if (f.Stuck > Combat.GivesUpAfter) { f.Doing = FoeDoing.Leaving; f.Clock = 0; f.Wary = Combat.LeavesAlone; }
                    break;

                case FoeDoing.Swinging:
                    if (!f.Swung && f.Clock >= Combat.TrollSwing * Combat.TrollLandsAt)
                    {
                        f.Swung = true;
                        // Whoever has stepped out of reach, out of the arc or behind a wall since it was aimed is missed.
                        bool lands = alive && inReach && gap <= Combat.TrollReach && Math.Abs(Turn(f.Facing, toPerson)) <= Combat.TrollArc && (clear == null || clear(f.At, at));
                        if (!lands) _news.Add(new(FrayNews.Dodged, f.Id, 0, f.At, f.Facing));
                        else
                        {
                            // A shield covers the front: it has to be turned toward the blow.
                            bool caught = shield && Math.Abs(Turn(facing, toPerson + Math.PI)) <= Combat.ShieldArc;
                            int harm = caught ? (int)Math.Ceiling(Combat.TrollHarm * Combat.ShieldLets) : Combat.TrollHarm;
                            _who.Wound(harm);
                            if (!caught) { _swing = -1; _winded = Combat.Winded; }       // a blow in the making is lost
                            _news.Add(new(caught ? FrayNews.Guarded : FrayNews.Struck, f.Id, harm, f.At, f.Facing));
                            if (_who.Health <= 0)
                            {
                                alive = false;
                                _news.Add(new(FrayNews.StruckDown, f.Id, harm, at, facing));
                            }
                        }
                    }
                    if (f.Clock >= Combat.TrollSwing) { f.Doing = FoeDoing.Resting; f.Clock = 0; }
                    break;

                case FoeDoing.Resting:
                    f.Facing += Turn(f.Facing, toPerson) * Math.Min(1, seconds * 4);
                    if (f.Clock >= Combat.TrollRests) { f.Doing = FoeDoing.Coming; f.Clock = 0; }
                    break;

                case FoeDoing.Reeling:
                    if (f.Clock >= f.Lasts) { f.Doing = FoeDoing.Coming; f.Clock = 0; }
                    break;

                case FoeDoing.Down:
                    if (f.Clock >= Combat.TrollDown) { f.Doing = FoeDoing.Coming; f.Clock = 0; }
                    break;
            }
        }
        if (!alive && Foes.Count > 0) Break();

        // Trolls do not stand inside one another, and are not shouldered through a wall.
        for (int i = 0; i < Foes.Count; i++)
            for (int k = i + 1; k < Foes.Count; k++)
            {
                Foe a = Foes[i], b = Foes[k];
                double dx = b.At.X - a.At.X, dy = b.At.Y - a.At.Y, d = Math.Sqrt(dx * dx + dy * dy);
                if (d >= Combat.Apart) continue;
                if (d < 0.01) { dx = 1; dy = 0; d = 1; }
                double push = (Combat.Apart - d) / 2 * Math.Min(1, seconds * 6);
                Shove(a, new(a.At.X - dx / d * push, a.At.Y - dy / d * push));
                Shove(b, new(b.At.X + dx / d * push, b.At.Y + dy / d * push));
            }

        void Shove(Foe f, Point to)
        {
            if (f.Doing is not (FoeDoing.Coming or FoeDoing.Leaving or FoeDoing.Resting)) return;
            // One on its way back to the band is let through, as its walk home is: it must always get there.
            if (f.Doing != FoeDoing.Leaving && !Passes(clear, f.At, to)) return;
            f.At = to;
        }
    }

    /// <summary>Takes a troll a moment's walk toward a spot, stopping a little short of it. Returns how far it still has to go.</summary>
    static double Walk(Foe f, Point to, double seconds, Func<Point, Point, bool>? clear, double shortOf = 0)
    {
        double dx = to.X - f.At.X, dy = to.Y - f.At.Y, d = Math.Sqrt(dx * dx + dy * dy);
        double step = Math.Min(Math.Max(0, d - shortOf), Combat.TrollPace * (f.Hurt ? 0.7 : 1) * seconds);
        if (step <= 0 || d < 0.001) return d;
        var next = new Point(f.At.X + dx / d * step, f.At.Y + dy / d * step);
        if (!Passes(clear, f.At, next)) return d;
        f.Facing += Turn(f.Facing, Math.Atan2(dy, dx)) * Math.Min(1, seconds * 8);
        f.At = next; f.Walked += step;
        return d - step;
    }
}

public sealed partial class World
{
    /// <summary>What the town pays for a troll brought down: the rate it pays those it sends to clear a bridge.</summary>
    public const long TrollBounty = 300;

    /// <summary>
    /// A settler has brought down a troll. It is dead, its band is one fewer, and the town pays for it there and
    /// then out of its treasury, whether or not the place is held in the end.
    /// </summary>
    /// <returns>The coins paid, or -1 if that troll was not there to be brought down.</returns>
    public long Fell(Settler who, int troll)
    {
        if (!_settlers.Contains(who) || troll < 0 || troll >= People.Count) return -1;
        var p = People[troll];
        if (!p.Alive || p.Side != Side.Trolls) return -1;
        foreach (var b in Bands.ToArray())
        {
            if (!b.Members.Remove(p.Id) || b.Members.Count > 0) continue;
            Bands.Remove(b);
            if (b.State != BandState.Returning) Log(b.Goal == BandGoal.HoldBridge ? "bridge" : "siege", $"The last of the trolls at {NameOf(b.Target)} is cut down by a settler.");
        }
        Today.Killed++;
        Die(p, "is cut down by a settler");
        long bounty = Math.Min(TrollBounty, Math.Max(0, Treasury));
        Treasury -= bounty;
        who.Pay(bounty);
        return bounty;
    }
}
