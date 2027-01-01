namespace LivingWorld.Sim;

/// <summary>What a fighter has in hand. How someone fights comes from this and nothing else: there are no fighting classes.</summary>
public enum Arm { None, Spear, SwordAndShield, Maul, Axe, Pick, Hammer, Bow, Longbow, Dagger }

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
        // shortcut: an arrow strikes the first body in its line at once and arrows are not counted; give it a flight and a quiver when arrows are things.
        new(Arm.Bow, "a short bow", "quick arrows from far off, that hurt little", 18, 6, 0.6, 0.9, 0.4),
        new(Arm.Longbow, "a long bow", "a slow arrow from very far off: two put down anybody without armour", 30, 15, 1.6, 0.9, 0.3),
        new(Arm.Dagger, "a dagger", "quick and close, and twice as deep from behind", 1.7, 10, 0.38, 0.5, 0.15),
    };
    public static Weapon Of(Arm arm) => Weapons[(int)arm];

    /// <summary>What gets through armour that takes a blow.</summary>
    public const int Bruise = 2;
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
    public const double TrollArc = 1.05, StrikeArc = 0.9, ShieldArc = 1.3, ArrowArc = 0.07;
    /// <summary>How far to either side of where it is aimed a weapon still strikes: a swing sweeps, an arrow goes where it is pointed.</summary>
    public static double ArcOf(Arm arm) => arm is Arm.Bow or Arm.Longbow ? ArrowArc : StrikeArc;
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

    /// <summary>
    /// A spring out of the way, for whoever fights with their breath in mind (<see cref="Fray.Winds"/>): how long it lasts, for how much of that
    /// nothing touches them, how fast it carries them, and the breath it takes out of a chestful of 1.
    /// </summary>
    public const double SpringSeconds = 0.38, SpringClear = 0.3, SpringPace = 8, SpringBreath = 0.4;
    /// <summary>How far beyond a club's reach a spring may already have carried somebody for it still to have been that club they sprang from.</summary>
    public const double SpringNear = 1.8;
    /// <summary>The breath a blow takes for each second it lasts, what comes back in a second, how long after an effort it starts to, and how much of it wears them out for longer (<see cref="Wind"/>).</summary>
    public const double BlowBreath = 0.26, BreathBack = 0.3, Wears = 0.4, BreathAfter = 0.35;
    /// <summary>How long an opening lasts after a club has been slipped, and how much harder a blow into it lands.</summary>
    public const double OpeningSeconds = 1.5, OpeningHarm = 1.7;
}

public enum FoeDoing { Coming, Swinging, Resting, Reeling, Down, Leaving }

/// <summary>
/// How something that goes for people fights: what it can take and what it deals, how near it comes, how long its blow takes and when in that
/// it lands, and the breath it needs. A beast also gathers itself and rushes, and goes round its quarry between one time and the next.
/// </summary>
/// <param name="Notice">How near somebody has to be for it to turn on them, how far it follows (<paramref name="Leash"/>), and how far from its own.</param>
public sealed record Breed(string Name, int Health, int Harm, double Reach, double StandsOff, double Swing, double LandsAt, double Rests, double Pace, double Arc, double Down, double Apart, double Notice, double Leash, double FromHome, double Gathers = 0, double Rush = 0, double Circles = 0)
{
    public static readonly Breed Troll = new("troll", Combat.TrollHealth, Combat.TrollHarm, Combat.TrollReach, Combat.TrollStandsOff, Combat.TrollSwing, Combat.TrollLandsAt, Combat.TrollRests, Combat.TrollPace, Combat.TrollArc, Combat.TrollDown, Combat.Apart, Combat.Notice, Combat.Leash, Combat.FromRanks);
    /// <summary>Quick and soon hurt: in, a bite, and out again. One is no great matter. It is never one.</summary>
    public static readonly Breed Wolf = new("wolf", 40, 10, 1.8, 3.4, 0.75, 0.62, 2.1, 8, 0.95, 1.4, 1.2, 16, 45, 140, 0.22, 8.5, 4.2);
    /// <summary>Paws the ground, puts its head down and comes straight. Whoever steps aside has its flank.</summary>
    public static readonly Breed Boar = new("boar", 80, 27, 1.8, 6.5, 1.35, 0.8, 2.2, 4.4, 0.8, 1.8, 1.4, 7, 30, 60, 0.45, 9.5, 6);
    public static readonly Breed Goblin = Wolf with { Name = "goblin", Health = 32, Harm = 8 };
    public static readonly Breed Bear = Boar with { Name = "bear", Health = 110, Notice = 18, Leash = 55 };
    public static readonly Breed Werewolf = Wolf with { Name = "werewolf", Health = 90, Harm = 20 };
    public static readonly Breed Vampire = Wolf with { Name = "vampire", Health = 75, Harm = 18 };
    public static Breed Of(Threat kind) => kind switch { Threat.Goblin => Goblin, Threat.Bear => Bear, Threat.Werewolf => Werewolf, _ => Vampire };
}

/// <summary>A troll that has left its band's ranks to go for someone.</summary>
public sealed class Foe
{
    public int Id;
    public Point At;
    /// <summary>Where its band has it stand. It goes back there when the fight is over.</summary>
    public Point Home;
    public double Facing;
    public Breed Breed = Breed.Troll;
    public int Health = Combat.TrollHealth;
    public FoeDoing Doing;
    /// <summary>Seconds into what it is doing now, and how long that lasts when it is reeling.</summary>
    public double Clock, Lasts;
    /// <summary>Whether the swing in hand has already landed or missed.</summary>
    public bool Swung;
    /// <summary>Whether it threw itself at somebody and met nothing: then it has to find its feet before it goes on.</summary>
    public bool Off;
    /// <summary>Metres walked, for whoever draws its stride.</summary>
    public double Walked;
    /// <summary>Seconds it has been unable to get any nearer, and seconds for which it will leave its quarry alone.</summary>
    public double Stuck, Wary;
    public bool Hurt => Health * Combat.TrollHealth < Combat.Limps * Breed.Health;
    /// <summary>Who it is after: one of those who stand with the person, by number, or -1 for the person.</summary>
    public int Against = -1;

    /// <summary>
    /// The soonest its club could land on someone who stays at a spot, in seconds from now. Whoever means to strike
    /// it first has to have a blow that lands sooner than that.
    /// </summary>
    public double ClubIn(Point at)
    {
        double lands = Breed.Swing * Breed.LandsAt;
        double walk = Math.Max(0, Map.Distance(At, at) - Breed.StandsOff) / (Breed.Pace * (Hurt ? 0.7 : 1));
        return Doing switch
        {
            FoeDoing.Swinging => Swung ? Breed.Swing - Clock + Breed.Rests + lands : lands - Clock,
            FoeDoing.Resting => Breed.Rests - Clock + lands,
            FoeDoing.Reeling => Lasts - Clock + walk + lands,
            FoeDoing.Down => Breed.Down - Clock + walk + lands,
            FoeDoing.Leaving => double.PositiveInfinity,
            _ => walk + lands,
        };
    }
}

public enum AllyDoing { Coming, Swinging, Resting, Reeling, Running, Leaving }

/// <summary>Somebody who has come to stand beside the person, or who is only getting out of the way.</summary>
public sealed class Ally
{
    public int Id;
    public Point At, Home;
    public double Facing, Clock, Walked, Stuck, Toward;
    public int Health = 100;
    public Arm Arm;
    /// <summary>What share of a weapon's harm they do with it, and the breath they need between blows, in seconds.</summary>
    public double Skill = 1, Rests = 0.9;
    public AllyDoing Doing;
    public bool Landed;
    public bool Stands => Doing is not (AllyDoing.Running or AllyDoing.Leaving);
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
    /// <summary>A club lands on somebody who stands with the person. Foe is the troll, and By is who was hit.</summary>
    AllyStruck,
    /// <summary>They are struck down, and no longer among the allies.</summary>
    AllyDown,
    /// <summary>They have gone back to what they were at.</summary>
    AllyLeft,
    /// <summary>A club comes down where the person has just sprung from. For a moment there is an opening.</summary>
    Slipped,
    /// <summary>A blow has taught the person something: Harm is the level it brought them to with what is in hand.</summary>
    Learnt,
    /// <summary>A concealed internal flaw gave way under a heavy blow, chipping the weapon's condition.</summary>
    EdgeChipped,
}

public readonly record struct FrayEvent(FrayNews What, int Foe, int Harm, Point At, double Facing, int By = -1);

/// <summary>
/// One person on foot and the trolls who have come for them, a moment at a time. It knows nothing of how it is
/// drawn or of the rest of the world: whoever runs it says where the person is, and is told what happened.
/// </summary>
public sealed class Fray
{
    public readonly List<Foe> Foes = new();
    public readonly List<Ally> Allies = new();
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
    /// <summary>How far their arrow gets before somebody else's body stops it. Whoever runs the fight sets it; nothing stops it otherwise.</summary>
    public double ArrowStopsAt = double.MaxValue;
    /// <summary>Seconds left of being too shaken by a blow to strike back.</summary>
    public double Winded => _winded;

    public Foe? Find(int id)
    {
        foreach (var f in Foes) if (f.Id == id) return f;
        return null;
    }

    /// <summary>A troll notices the person and comes for them, if fewer than can get at one person are doing so already.</summary>
    public bool Join(int id, Point at, double facing, Breed? breed = null)
    {
        if (_who.Health <= 0 || Find(id) != null) return false;
        if (AtThem() >= Combat.AtOnce) return false;
        Foes.Add(new Foe { Id = id, At = at, Home = at, Facing = facing, Breed = breed ??= Breed.Troll, Health = _hurt.TryGetValue(id, out int left) ? left : breed.Health });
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
        foreach (var f in Foes) if (f.Doing != FoeDoing.Leaving && f.Against < 0) n++;
        return n;
    }

    // ---- breath, and springing out of the way ----

    /// <summary>
    /// Whether this person fights with their breath in mind, can spring out of the way, and fights as well as they have learnt to. Off, a fight goes
    /// as it did before there was such a thing: every blow alike, as fast as they can be struck.
    /// </summary>
    public bool Winds;
    /// <summary>How much breath they have, from 1 down to nothing.</summary>
    public double Breath { get; private set; } = 1;
    /// <summary>What running leaves them. They never have more breath than this.</summary>
    public readonly Wind Wind = new();
    /// <summary>A moment of running, or of not running.</summary>
    public void Runs(bool runs, double seconds, double effort = 0) { Wind.Runs(runs, seconds, _who.DaysHungry > 0 ? 0.6 : 1, effort); Breath = Math.Min(Breath, Wind.Left); }
    double _spring = -1, _springs, _restIn, _opening; Arm _arm;
    /// <summary>True while they are springing out of the way, and which way, as an angle on the map.</summary>
    public bool Springing => _spring >= 0;
    public double SpringsToward => _springs;
    /// <summary>How far through it, from 0 to 1.</summary>
    public double SpringPart => _spring < 0 ? 0 : Math.Min(1, _spring / Combat.SpringSeconds);
    /// <summary>Seconds left of an opening: a blow landed in it is a heavy one.</summary>
    public double Opening => _opening;
    /// <summary>Springs out of the way. A blow that has not landed yet is given up for it. False without the breath, or while they reel.</summary>
    public bool Spring(double toward)
    {
        if (!Winds || _spring >= 0 || _winded > 0 || _who.Health <= 0 || _who.Limps && Breath < 0.6 || Breath < Combat.SpringBreath || _swing >= 0 && _landed && SwingPart < 0.8) return false;
        _swing = -1; _spring = 0; _springs = toward; Breath -= Combat.SpringBreath; Wind.Takes(Combat.SpringBreath * Combat.Wears); _restIn = Combat.BreathAfter; return true;
    }
    /// <summary>
    /// A blow that this fight knows nothing of, another player's or a villager's, comes down where they stood. True if they have just sprung from
    /// there: it does nothing, and there is an opening.
    /// </summary>
    public bool Slips()
    {
        if (!Winds || _spring < 0 || _spring >= Combat.SpringClear) return false; _opening = Combat.OpeningSeconds; _who.Practise(_arm, Mastery.PerSlip); return true;
    }
    /// <summary>How much harder than usual a blow lands that this fight did not see land, because of an opening. The opening is used up by it.</summary>
    public double Opened() { double by = _opening > 0 ? Combat.OpeningHarm : 1; _opening = 0; return by; }
    /// <summary>What a blow with this takes out of them.</summary>
    /// <summary>Something other than a blow or a spring takes their breath, and none comes back for a moment.</summary>
    public void Tire(double breath) { Breath = Math.Max(0, Breath - breath); Wind.Takes(breath * Combat.Wears); _restIn = Combat.BreathAfter; }
    public double Costs(Arm arm) => Combat.BlowBreath * Combat.Of(arm).Seconds * Mastery.Breath(_who.ArmSkill(arm));
    void Breathe(double seconds)
    {
        _opening = Math.Max(0, _opening - seconds); if (_spring >= 0 && (_spring += seconds) >= Combat.SpringSeconds) _spring = -1;
        if (_swing < 0 && _spring < 0 && (_restIn -= seconds) <= 0) Breath = Math.Min(1, Breath + Combat.BreathBack * (_who.DaysHungry > 0 ? 0.6 : 1) * seconds);
    }

    /// <summary>Starts a blow with what is in hand, toward an angle on the map. False if one is already on its way, or there is nothing to strike with.</summary>
    public bool Strike(Arm arm, double toward)
    {
        var with = Combat.Of(arm);
        if (_swing >= 0 || _winded > 0 || with.Harm <= 0 || _who.Health <= 0) return false;
        if (Winds)
        {
            // Out of breath nobody can lift it. What is left is enough for one more blow, and then there is none.
            _arm = arm; if (_spring >= 0 || Breath < Costs(arm) * 0.5) return false; Tire(Costs(arm));
            double skill = _who.ArmSkill(arm); with = with with { Harm = (int)Math.Round(with.Harm * Mastery.Harm(skill)), Seconds = with.Seconds * Mastery.Pace(skill) };
        }
        // Visible geometry crookedness (Bend) slows handling and swing recovery; dull edges bite less.
        if (_who.MarkOf(arm) is { Bend: > 0.1f } bent)
            with = with with { Seconds = with.Seconds * (1 + 0.22 * bent.Bend) };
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

    /// <summary>A blow lands on a troll, from the person or from somebody beside them.</summary>
    void Lands(Foe f, Weapon with, int harm, int by)
    {
        f.Health -= harm;
        f.Stuck = 0; f.Wary = 0;
        if (f.Health <= 0)
        {
            Foes.Remove(f);
            _news.Add(new(FrayNews.FoeKilled, f.Id, harm, f.At, f.Facing, by));
        }
        else if (with.Fells)
        {
            f.Doing = FoeDoing.Down; f.Clock = 0;
            _news.Add(new(FrayNews.FoeFelled, f.Id, harm, f.At, f.Facing, by));
        }
        else
        {
            // A troll already on its back stays there for as long as it had left, one in mid-swing swings
            // on unless the blow is heavy enough to stop it, and one on its way back to the band turns
            // round only if there is room for another at the person.
            bool turns = f.Doing != FoeDoing.Leaving || AtThem() < Combat.AtOnce;
            if (turns && f.Doing != FoeDoing.Down && (f.Doing != FoeDoing.Swinging || with.Breaks))
            {
                // A blow never brings the next club sooner. A troll struck while it gets its breath reels
                // and then has the rest of its breath still to get, and one struck while it reels goes on
                // reeling for whichever is longer.
                double owed = f.Doing == FoeDoing.Resting ? f.Breed.Rests - f.Clock : f.Doing == FoeDoing.Reeling ? f.Lasts - f.Clock - with.Reel : 0;
                f.Doing = FoeDoing.Reeling; f.Clock = 0; f.Lasts = with.Reel + Math.Max(0, owed);
            }
            _news.Add(new(FrayNews.FoeStruck, f.Id, harm, f.At, f.Facing, by));
        }
    }

    /// <summary>Somebody who is not in this fight strikes one of its trolls: another player, whose own trolls are elsewhere.</summary>
    public FrayEvent? Meddle(int foe, Weapon with, int by) { if (Find(foe) is not { } f) return null; Lands(f, with, with.Harm, by); var what = _news[^1]; _news.RemoveAt(_news.Count - 1); return what; }

    /// <summary>Metres a second for somebody hurrying to help or away, and how near each other people will stand.</summary>
    const double Hurries = 4.4, Elbows = 0.9, Clear = 20;

    /// <summary>Somebody beside the person, a moment further on: they go for the nearest troll, strike, get their breath, or run.</summary>
    void Carry(Ally a, double seconds, Point person, Func<Point, Point, bool>? clear)
    {
        a.Clock += seconds; Foe? foe = null; double gap = double.MaxValue; var with = Combat.Of(a.Arm);
        foreach (var f in Foes) if (f.Doing != FoeDoing.Leaving && Map.Distance(f.At, a.At) is var d && d < gap) { foe = f; gap = d; }
        switch (a.Doing)
        {
            case AllyDoing.Coming:
                if (foe == null || a.Stuck > Combat.GivesUpAfter) { a.Doing = AllyDoing.Leaving; a.Clock = 0; break; }
                double toFoe = Math.Atan2(foe.At.Y - a.At.Y, foe.At.X - a.At.X); a.Facing += Turn(a.Facing, toFoe) * Math.Min(1, seconds * 10);
                if (gap <= with.Reach * 0.9 && (clear == null || clear(a.At, foe.At))) { a.Doing = AllyDoing.Swinging; a.Clock = 0; a.Landed = false; a.Toward = a.Facing = toFoe; a.Stuck = 0; break; }
                a.Stuck = Goes(a, foe.At, Math.Min(Hurries * seconds, Math.Max(0, gap - with.Reach * 0.85)), clear) ? 0 : a.Stuck + seconds; break;
            case AllyDoing.Swinging:
                if (!a.Landed && a.Clock >= with.Seconds * with.LandsAt)
                {
                    a.Landed = true;
                    if (foe != null && gap <= with.Reach && Math.Abs(Turn(a.Toward, Math.Atan2(foe.At.Y - a.At.Y, foe.At.X - a.At.X))) <= Combat.StrikeArc && (clear == null || clear(a.At, foe.At))) Lands(foe, with, Math.Max(1, (int)Math.Round(with.Harm * a.Skill)), a.Id);
                }
                if (a.Clock >= with.Seconds) { a.Doing = AllyDoing.Resting; a.Clock = 0; }
                break;
            case AllyDoing.Resting:
                if (foe != null) a.Facing += Turn(a.Facing, Math.Atan2(foe.At.Y - a.At.Y, foe.At.X - a.At.X)) * Math.Min(1, seconds * 6);
                if (a.Clock >= a.Rests) { a.Doing = AllyDoing.Coming; a.Clock = 0; } break;
            case AllyDoing.Reeling: if (a.Clock >= Combat.Winded) { a.Doing = AllyDoing.Coming; a.Clock = 0; } break;
            case AllyDoing.Running:
                if (foe == null || gap > Clear) { a.Doing = AllyDoing.Leaving; a.Clock = 0; break; }
                // Away from the troll, and round whatever is in the way.
                double away = Math.Atan2(a.At.Y - foe.At.Y, a.At.X - foe.At.X);
                foreach (double turn in Swerves) if (Goes(a, new Point(a.At.X + 10 * Math.Cos(away + turn), a.At.Y + 10 * Math.Sin(away + turn)), Hurries * seconds, clear)) break;
                break;
            case AllyDoing.Leaving:
                Goes(a, a.Home, Math.Min(Hurries * 0.6 * seconds, Map.Distance(a.At, a.Home)), null);
                if (Map.Distance(a.At, a.Home) < 0.6 || a.Clock > Combat.CatchesUpIn) { Allies.Remove(a); _news.Add(new(FrayNews.AllyLeft, -1, 0, a.At, a.Facing, a.Id)); }
                break;
        }
        if (a.Doing is not (AllyDoing.Coming or AllyDoing.Resting)) return;
        foreach (var o in Allies) if (o != a) Room(o.At);
        Room(person);
        void Room(Point p) { double dx = a.At.X - p.X, dy = a.At.Y - p.Y, d = Math.Sqrt(dx * dx + dy * dy); if (d >= Elbows || d < 0.01) return; double by = (Elbows - d) * Math.Min(1, seconds * 6); var to = new Point(a.At.X + dx / d * by, a.At.Y + dy / d * by); if (Passes(clear, a.At, to)) a.At = to; }
    }
    static readonly double[] Swerves = { 0, 0.6, -0.6, 1.2, -1.2, 1.7, -1.7 };
    static bool Goes(Ally a, Point to, double step, Func<Point, Point, bool>? clear)
    {
        double dx = to.X - a.At.X, dy = to.Y - a.At.Y, d = Math.Sqrt(dx * dx + dy * dy); if (d < 0.001 || step <= 0) return true;
        var next = new Point(a.At.X + dx / d * step, a.At.Y + dy / d * step); if (!Passes(clear, a.At, next)) return false;
        a.Facing += Turn(a.Facing, Math.Atan2(dy, dx)) * Math.Min(1, TurnsIn); a.At = next; a.Walked += step; return true;
    }
    /// <summary>The share of a turn made in one moment by somebody on the move.</summary>
    const double TurnsIn = 10 * Moment;

    /// <summary>Somebody comes to stand with the person, or runs from the trolls if <paramref name="runs"/>.</summary>
    public Ally? Stand(int id, Point at, double facing, Arm arm, double skill, double rests, bool runs)
    {
        if (Side(id) != null) return null; var a = new Ally { Id = id, At = at, Home = at, Facing = facing, Arm = arm, Skill = skill, Rests = rests, Doing = runs ? AllyDoing.Running : AllyDoing.Coming }; Allies.Add(a); return a;
    }
    public Ally? Side(int id) { foreach (var a in Allies) if (a.Id == id) return a; return null; }

    /// <summary>Whom a troll goes for: whoever is nearest, and it does not change its mind over a step or two.</summary>
    void Choose(Foe f, Point at, bool person)
    {
        if (Allies.Count == 0) { f.Against = -1; return; }
        int best = -2; double least = double.MaxValue;
        if (person && (f.Against < 0 || AtThem() < Combat.AtOnce)) { best = -1; least = Map.Distance(f.At, at) - (f.Against < 0 ? 1 : 0); }
        foreach (var a in Allies) { if (!a.Stands && Map.Distance(f.At, a.At) > 4) continue; double d = Map.Distance(f.At, a.At) - (f.Against == a.Id ? 1 : 0); if (d < least) { best = a.Id; least = d; } }
        f.Against = Math.Max(best, -1);
    }

    void Carry(double seconds, Point person, double facing, bool guarding, bool inReach, Func<Point, Point, bool>? clear)
    {
        bool awake = _who.Health > 0, reached = inReach; var at = person;
        bool alive = awake;
        _winded = Math.Max(0, _winded - seconds);
        if (Winds) Breathe(seconds);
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
                double arc = Combat.ArcOf(_with.Arm) * (1 - 0.22 * (_who.MarkOf(_with.Arm)?.Bend ?? 0f));
                if (inReach)
                    foreach (var f in Foes)
                    {
                        double d = Map.Distance(at, f.At);
                        if (d > _with.Reach || d >= nearest || d > ArrowStopsAt) continue;
                        if (d > 0.5 && Math.Abs(Turn(_toward, Math.Atan2(f.At.Y - at.Y, f.At.X - at.X))) > arc) continue;
                        if (clear != null && !clear(at, f.At)) continue;
                        best = f; nearest = d;
                    }
                if (best == null) _news.Add(new(FrayNews.Swished, -1, 0, at, _toward));
                else
                {
                    bool heavy = _opening > 0;
                    Lands(best, _with, heavy ? (int)Math.Round(_with.Harm * Combat.OpeningHarm) : _with.Harm, -1); _opening = 0;
                    if (heavy && Upkeep.Of(_with.Arm) is { } stressed && _who.StressChip(stressed))
                        _news.Add(new(FrayNews.EdgeChipped, best.Id, 0, at, _toward));
                    if (Winds && _who.Practise(_with.Arm, Mastery.PerBlow) is > 0 and var level) _news.Add(new(FrayNews.Learnt, -1, level, at, _toward));
                }
            }
            if (_swing >= _with.Seconds) _swing = -1;
        }
        bool shield = guarding && _swing < 0 && alive;
        for (int i = Allies.Count - 1; i >= 0; i--) Carry(Allies[i], seconds, at, clear);

        for (int i = Foes.Count - 1; i >= 0; i--)
        {
            var f = Foes[i];
            f.Clock += seconds;
            f.Wary = Math.Max(0, f.Wary - seconds);
            // Who it has to do with just now: the person, or somebody beside them.
            if (f.Doing == FoeDoing.Coming) Choose(f, person, awake && reached);
            var ally = f.Against < 0 ? null : Side(f.Against); if (ally == null) f.Against = -1;
            at = ally?.At ?? person; alive = ally != null || awake; inReach = ally != null || reached;
            double gap = Map.Distance(f.At, at), toPerson = Math.Atan2(at.Y - f.At.Y, at.X - f.At.X);
            switch (f.Doing)
            {
                case FoeDoing.Leaving:
                    // Anyone who comes close again, or strikes it, has its attention back.
                    if (alive && inReach && f.Wary <= 0 && gap < f.Breed.Notice * 0.7 && Map.Distance(f.At, f.Home) < f.Breed.FromHome && AtThem() < Combat.AtOnce) { f.Doing = FoeDoing.Coming; f.Clock = 0; f.Stuck = 0; break; }
                    // Back in its place, or its band has gone on faster than it can follow and it is taken to have caught up.
                    if (Walk(f, f.Home, seconds, null) < 0.6 || f.Clock > Combat.CatchesUpIn)
                    {
                        if (f.Health < f.Breed.Health) _hurt[f.Id] = f.Health;
                        Foes.RemoveAt(i);
                        _news.Add(new(FrayNews.FoeLeft, f.Id, 0, f.At, f.Facing));
                    }
                    break;

                case FoeDoing.Coming:
                    if (!alive || gap > f.Breed.Leash || Map.Distance(f.At, f.Home) > f.Breed.FromHome) { f.Doing = FoeDoing.Leaving; f.Clock = 0; break; }
                    f.Facing += Turn(f.Facing, toPerson) * Math.Min(1, seconds * 8);
                    // Near enough to swing, if nothing solid stands between.
                    if (gap <= f.Breed.StandsOff && inReach && (clear == null || clear(f.At, at))) { f.Doing = FoeDoing.Swinging; f.Clock = 0; f.Swung = false; f.Facing = toPerson; f.Stuck = 0; break; }
                    double before = gap;
                    if (inReach && gap > f.Breed.StandsOff) Walk(f, at, seconds, clear, f.Breed.StandsOff * 0.9);
                    // A wall in the way, or a quarry out of reach overhead: it pushes for a while and then gives it up.
                    if (Map.Distance(f.At, at) > before - f.Breed.Pace * seconds * 0.2) f.Stuck += seconds; else f.Stuck = 0;
                    if (f.Stuck > Combat.GivesUpAfter) { f.Doing = FoeDoing.Leaving; f.Clock = 0; f.Wary = Combat.LeavesAlone; }
                    break;

                case FoeDoing.Swinging:
                    // A beast throws itself at whoever it is after, and straight on past them if they are no longer there.
                    if (f.Breed.Rush > 0 && f.Clock > f.Breed.Gathers) { Rushes(f, seconds, clear, f.Swung ? 0 : 0.7, at); gap = Map.Distance(f.At, at); toPerson = Math.Atan2(at.Y - f.At.Y, at.X - f.At.X); }
                    if (!f.Swung && (f.Clock >= f.Breed.Swing * f.Breed.LandsAt || f.Breed.Rush > 0 && f.Clock > f.Breed.Gathers && (gap <= f.Breed.Reach * 0.75 || Math.Abs(Turn(f.Facing, toPerson)) > Math.PI / 2)))
                    {
                        f.Swung = f.Off = true;
                        // Whoever has stepped out of reach, out of the arc or behind a wall since it was aimed is missed.
                        bool lands = alive && inReach && gap <= f.Breed.Reach && Math.Abs(Turn(f.Facing, toPerson)) <= f.Breed.Arc && (clear == null || clear(f.At, at));
                        // A charge that has gone by leaves an opening however it was got out of the way of.
                        bool sprung = _spring >= 0 && _spring < Combat.SpringClear && gap <= f.Breed.Reach + Combat.SpringNear;
                        if (ally == null && (sprung || Winds && !lands && awake && f.Breed.Rush > 0 && gap <= f.Breed.Reach + Combat.SpringNear)) { _opening = Combat.OpeningSeconds; _news.Add(new(FrayNews.Slipped, f.Id, 0, f.At, f.Facing)); if (_arm != Arm.None && _who.Practise(_arm, Mastery.PerSlip) is > 0 and var level) _news.Add(new(FrayNews.Learnt, -1, level, at, _toward)); }
                        else if (!lands) _news.Add(new(FrayNews.Dodged, f.Id, 0, f.At, f.Facing));
                        else if (ally != null)
                        {
                            bool caught = Combat.Of(ally.Arm).Guards && ally.Doing is AllyDoing.Coming or AllyDoing.Resting && Math.Abs(Turn(ally.Facing, toPerson + Math.PI)) <= Combat.ShieldArc; int harm = caught ? (int)Math.Ceiling(f.Breed.Harm * Combat.ShieldLets) : f.Breed.Harm;
                            ally.Health -= harm; if (!caught && ally.Stands) { ally.Doing = AllyDoing.Reeling; ally.Clock = 0; }
                            if (ally.Health > 0) _news.Add(new(FrayNews.AllyStruck, f.Id, harm, ally.At, ally.Facing, ally.Id)); else { Allies.Remove(ally); _news.Add(new(FrayNews.AllyDown, f.Id, harm, ally.At, ally.Facing, ally.Id)); }
                        }
                        else
                        {
                            // A shield covers the front: it has to be turned toward the blow.
                            bool caught = shield && Math.Abs(Turn(facing, toPerson + Math.PI)) <= Combat.ShieldArc;
                            int harm = caught ? (int)Math.Ceiling(f.Breed.Harm * Combat.ShieldLets) : _who.TakesOnArmour() ? Combat.Bruise : f.Breed.Harm;
                            _who.Wound(harm);
                            if (!caught) { _swing = -1; _winded = Combat.Winded; }       // a blow in the making is lost
                            f.Off = caught; _news.Add(new(caught ? FrayNews.Guarded : FrayNews.Struck, f.Id, harm, f.At, f.Facing));
                            if (_who.Health <= 0)
                            {
                                alive = awake = false;
                                _news.Add(new(FrayNews.StruckDown, f.Id, harm, at, facing));
                            }
                        }
                    }
                    if (f.Clock >= f.Breed.Swing) { f.Doing = FoeDoing.Resting; f.Clock = 0; }
                    break;

                case FoeDoing.Resting:
                    if (f.Breed.Circles > 0) { if (f.Clock > (f.Off ? 1.1 : 0.4)) Circles(f, at, seconds, clear); } else f.Facing += Turn(f.Facing, toPerson) * Math.Min(1, seconds * 4);
                    if (f.Clock >= f.Breed.Rests) { f.Doing = FoeDoing.Coming; f.Clock = 0; }
                    break;

                case FoeDoing.Reeling:
                    if (f.Clock >= f.Lasts) { f.Doing = FoeDoing.Coming; f.Clock = 0; }
                    break;

                case FoeDoing.Down:
                    if (f.Clock >= f.Breed.Down) { f.Doing = FoeDoing.Coming; f.Clock = 0; }
                    break;
            }
        }
        if (!awake && Foes.Count > 0) Break();

        // Trolls do not stand inside one another, and are not shouldered through a wall.
        for (int i = 0; i < Foes.Count; i++)
            for (int k = i + 1; k < Foes.Count; k++)
            {
                Foe a = Foes[i], b = Foes[k];
                double dx = b.At.X - a.At.X, dy = b.At.Y - a.At.Y, d = Math.Sqrt(dx * dx + dy * dy);
                double apart = Math.Min(a.Breed.Apart, b.Breed.Apart); if (d >= apart) continue;
                if (d < 0.01) { dx = 1; dy = 0; d = 1; }
                double push = (apart - d) / 2 * Math.Min(1, seconds * 6);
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

    /// <summary>Metres a second for a beast going round somebody, neither running nor walking.</summary>
    const double Round = 3.6;
    /// <summary>A beast goes round whoever it is after, near enough to come in again and too far to be struck, each its own way about.</summary>
    static void Circles(Foe f, Point round, double seconds, Func<Point, Point, bool>? clear)
    {
        double dx = f.At.X - round.X, dy = f.At.Y - round.Y, d = Math.Max(0.01, Math.Sqrt(dx * dx + dy * dy)), side = f.Id % 2 == 0 ? 1 : -1, out_ = Math.Clamp(f.Breed.Circles - d, -1, 1);
        double x = dx / d * out_ - dy / d * side * (1 - Math.Abs(out_) * 0.6), y = dy / d * out_ + dx / d * side * (1 - Math.Abs(out_) * 0.6), n = Math.Max(0.01, Math.Sqrt(x * x + y * y)), step = Round * (f.Hurt ? 0.7 : 1) * seconds;
        var next = new Point(f.At.X + x / n * step, f.At.Y + y / n * step); if (!Passes(clear, f.At, next)) return; f.Facing += Turn(f.Facing, Math.Atan2(y, x)) * Math.Min(1, seconds * 9); f.At = next; f.Walked += step;
    }
    /// <summary>Straight on the way it threw itself, checking itself once it has missed, and stopping short of whoever is still in front of it.</summary>
    static void Rushes(Foe f, double seconds, Func<Point, Point, bool>? clear, double shortOf, Point at)
    {
        double step = f.Breed.Rush * (f.Swung ? 0.4 : 1) * seconds; if (shortOf > 0 && Map.Distance(f.At, at) - step < shortOf) return;
        var next = new Point(f.At.X + step * Math.Cos(f.Facing), f.At.Y + step * Math.Sin(f.Facing)); if (!Passes(clear, f.At, next)) return; f.At = next; f.Walked += step;
    }

    /// <summary>Takes a troll a moment's walk toward a spot, stopping a little short of it. Returns how far it still has to go.</summary>
    static double Walk(Foe f, Point to, double seconds, Func<Point, Point, bool>? clear, double shortOf = 0)
    {
        double dx = to.X - f.At.X, dy = to.Y - f.At.Y, d = Math.Sqrt(dx * dx + dy * dy);
        double step = Math.Min(Math.Max(0, d - shortOf), f.Breed.Pace * (f.Hurt ? 0.7 : 1) * seconds);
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
