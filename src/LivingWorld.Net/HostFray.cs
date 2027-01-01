using LiteNetLib;
using LiteNetLib.Utils;
using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>What has just happened to a player's own body.</summary>
public enum Blow : byte
{
    Struck, Caught, Down, Held, Freed,
    /// <summary>A blow of ours has landed; one has landed that was a heavy one; one of theirs came down where we had just sprung from; and we are better with what is in hand than we were.</summary>
    Lands, LandsHard, Slipped, Better,
    /// <summary>The tree we cut at has come down; there is no wood left where we would cut.</summary>
    TreeDown, NoTree,
    /// <summary>Wolves are heard a long way off; and a pack has our scent.</summary>
    Howls, Hunted,
    /// <summary>The bell of the place we are in: trolls are coming.</summary>
    Bell, Roped }
/// <summary>How a player's body is: health and breath from 0 to 1, the seconds left of an opening, and what the next blow takes of breath and time.</summary>
public readonly record struct Body(float Health, float Breath, float Opening, float Costs, float Seconds);

/// <summary>The numbers for players against each other. Weapons have the same reach, arc and pace as against trolls.</summary>
public static class Duel
{
    /// <summary>What a person takes of a weapon's harm: unarmoured, one or two blows put them down. What gets through armour that takes the blow is a bruise.</summary>
    public const int Bruise = Combat.Bruise;
    /// <summary>A weapon with no shield turns a blow aside only if it came up this short a while before the blow lands. Held up longer, it is just in the way.</summary>
    public const double Parry = 0.35, ParryAgain = 1.2;
    /// <summary>A shield held up takes this much breath a second and this much for every blow it catches. With no breath left it stops nothing.</summary>
    public const double ShieldTires = 0.16, CatchTires = 0.25, ShieldNeeds = 0.05;
    /// <summary>An arrow from the short bow hurts little, and whoever it strikes goes this much slower for this long.</summary>
    public const double ArrowSlows = 0.3, SlowedFor = 4;
    public const double PersonTakes = 3.4;
    /// <summary>Only a heavy blow, one that would stop a troll's club, stops a person's swing. Seconds before they can strike again, and after being laid flat by a maul.</summary>
    public const double Shaken = 0.4, Flat = 1;
    /// <summary>Seconds they lie there, for how long whoever struck first is known to have begun it, and for how long after a blow leaving the land is no way out.</summary>
    public const double Dark = 3.2, Began = 120, Fresh = 10;
    /// <summary>Seconds somebody lies who was struck down by another player and not finished, and the metres a second they can crawl.</summary>
    public const double Lies = 90, Crawl = 0.5;
    /// <summary>How long ropes hold somebody after they come round. Nobody is held longer: they always work free.</summary>
    public const double Tied = 180;
    /// <summary>How long somebody creeping is looked at before they are asked who is there, and before they are called out; how near a watcher keeps them in view; and how long unseen before it is let go.</summary>
    public const double AsksAfter = 3, CallsAfter = 8, KeepsWatch = 12, LooksAway = 20;
    /// <summary>How far off a guard hears somebody call out, and how long they stay to look.</summary>
    public const double GuardHears = 40, GuardLooks = 45, PassWait = 30, StopsWithin = 10;
    /// <summary>Real seconds in the stocks for each day of gaol: nobody sits in front of a black screen for hours.</summary>
    public const double StocksADay = 30;
}

// Blows. Every one is decided here, from where the server has everybody: a player's game only says "I strike, that way".
public sealed partial class Host
{
    /// <summary>A guard of the land who is after a player.</summary>
    sealed class Chaser { public readonly Wind Wind = new(); public Point At; public double Facing; public List<Point> Round = new(); public double Looked = -9, ReelsUntil; public bool Struck, Knew; /* Only come to look, at Goal until Until; Asked once there. */ public bool Looks, Asked; public Point Goal; public double Until, Swings = -9; }
    /// <summary>Somebody of the land who has had enough of a player's blows, and gives them back. Struck says whether it was they who were hit.</summary>
    sealed class Rival { public Chaser Goes = new(); public Look Look; public Job Job; public AllyDoing Doing; public double Clock, Since, Toward, Rests = 1.4; public bool Landed; public Arm Arm = Arm.Axe; /* One of a band of robbers. */ public bool Robs; }
    sealed class Brawl
    {
        public required Fray Fray; public Arm Arm; public bool Guards; public double GuardAt = -9, SlowedUntil; public bool Tied, Roped; public Arm HitWith; public Body Told; public double ToldAt = -9; public (Arm Arm, int Level) Was; public double DownAt = -1, ShakenUntil, HeldUntil, NerveAt, HitAt = -9, HitByAt; public Guest? HitBy; public Guest? LaidBy; public (Settler Who, Point From, double At)? Over; public Point FellAt; public int DownBy = -1; public int Hour = -1; public bool Spoilt;
        public readonly Dictionary<int, Chaser> Chasers = new(); public readonly Dictionary<int, (Look Look, Job Job)> Beside = new();
        /// <summary>Those who are striking back at them, whom they have struck of late, and who had hold of them when they went down.</summary>
        public readonly Dictionary<int, Rival> Rivals = new(); public readonly HashSet<int> Struck = new(); public double RouseAt, StruckAt = -999; public int TakenBy = -1;
        /// <summary>Where they were brought in when they went down, and what is said to them of it.</summary>
        public (Settlement Place, string Say)? BroughtTo;
        /// <summary>Robbers who have stopped them, the band that beat them down, and those who walk with them for pay.</summary>
        public Stopped? Stopped; public int RobbedBy = -1; public readonly Dictionary<int, Chaser> Escort = new(); public Settlement? Cell; public Led? Led;
        public bool Rooted(double now) => DownAt >= 0 || now < HeldUntil;
    }
    /// <summary>A troll this near has no choice but to fight; people this near count as company; from this far they see a fight; from this near those who will not fight run.</summary>
    const double Cornered = 3.4, Company = 14, SeesFight = 24, Flees = 9, OutOfReach = 1.5;
    /// <summary>As the game has it: slower than somebody running, so that a guard can be outrun.</summary>
    const double GuardPace = 3.1, LosesThem = 45, Seizes = 1.5; const int PeopleToATroll = 3;
    /// <summary>Whoever is killed among houses comes round at least this far off, and not at the feet of whoever did it.</summary>
    const double Aside = 120;

    /// <summary>How near somebody has to come to a warrior asleep in its hut before it is up. Those who sit there awake are up as soon as those outside.</summary>
    const double LairStirs = 7;
    readonly List<(int Id, Point At, double Facing)> _warriors = new(); readonly Dictionary<(Settler By, Settler To), double> _began = new();
    double _owed, _aboutAt, _chaseAt; int _spillDay = -1;

    static double Turn(double from, double to) { double d = (to - from) % (2 * Math.PI); return d > Math.PI ? d - 2 * Math.PI : d < -Math.PI ? d + 2 * Math.PI : d; }
    internal static bool Ahead(Point from, double toward, Point to, double reach, double arc) { double d = Map.Distance(from, to); return d <= reach && (d < 0.5 || Math.Abs(Turn(toward, Math.Atan2(to.Y - from.Y, to.X - from.X))) <= arc); }

    // ---- what stands in the way ----

    /// <summary>Whether a spot is inside a building of the land's own people, as they know it when they look for a way round. What players build is known wall by wall.</summary>
    bool Solid(Point p) { foreach (var s in Realm.Places) if (Math.Abs(s.Centre.X - p.X) < 700 && Math.Abs(s.Centre.Y - p.Y) < 700 && s.Streets.Knows(p) && !s.Streets.Open(p)) return Realm.BuiltBy(p) == null; return false; }
    /// <summary>Metres of building between two spots.</summary>
    double Through(Point a, Point b) { double d = Map.Distance(a, b); int n = Math.Max(1, (int)Math.Ceiling(d / 0.25)), hit = 0; for (int i = 0; i <= n; i++) if (Solid(Map.Between(a, b, i / (double)n))) hit++; return d * hit / (n + 1); }
    /// <summary>A troll or a club gets no farther into a house than its doorway.</summary>
    bool Open(Point a, Point b) => Open(a, b, 0);
    /// <summary>Whether a blow from one player, aimed that way, can land on another: the one rule for swings and for arrows.</summary>
    bool InTheWay(Guest g, Guest o, Weapon with, double toward) => o.Brawl.DownAt < 0 && !Realm.Child(g.Deals.Me) && !Realm.Child(o.Deals.Me) && Math.Abs(o.Up - g.Up) < OutOfReach && Ahead(g.At, toward, BodyAt(o), with.Reach, Combat.ArcOf(with.Arm)) && Between(g.At, BodyAt(o), Math.Min(g.Up, o.Up));
    /// <summary>Where a blow finds them: in the seat or the bed they are in, and not where they stood before they took it.</summary>
    static Point BodyAt(Guest o) => o.Deals.Body?.At ?? o.At;
    bool Open(Point a, Point b, double up) => !_yards.Between(a, b, up, true) && Through(a, b) < 0.9;
    /// <summary>Between two people: not through a house. Two who are in the same one can get at each other.</summary>
    bool Between(Point a, Point b, double up = 0) => Open(a, b, up) || Solid(a) && Solid(b) && Map.Distance(a, b) < 4 && !_yards.Between(a, b, up, true);

    // ---- what a player asks ----

    void Strike(Guest g, float toward)
    {
        toward = (float)Math.IEEERemainder(toward, 2 * Math.PI); var b = g.Brawl; if (!float.IsFinite(toward) || b.Rooted(_time) || _time < b.ShakenUntil || b.Fray.Swinging && b.Fray.SwingPart < 0.5) return; g.Blow = toward; g.BlowAt = _time;
    }
    /// <summary>They mean to spring out of the way. Whether they have the breath for it is known here.</summary>
    void Spring(Guest g, float toward)
    {
        toward = (float)Math.IEEERemainder(toward, 2 * Math.PI); var b = g.Brawl; if (!float.IsFinite(toward) || b.Rooted(_time) || _time < b.ShakenUntil || g.Deals.Me.Riding || !b.Fray.Spring(toward)) return;
        // A blow holds them where they are. Whoever gives it up for this has to be let go.
        g.SlySince = _time; g.Deals.Tread = Stir.Plain; g.Deals.Low = false;       // nobody springs quietly
        g.Blow = null; g.Leave = Math.Max(g.Leave, Combat.SpringPace * Combat.SpringSeconds + 1); g.Deals.Stop(); TellBody(g, true);
    }
    /// <summary>Tells somebody how their own body is, if it is not as they were last told: ten times a second at most, or at once.</summary>
    void TellBody(Guest g, bool now = false)
    {
        var b = g.Brawl; if (!now && _time < b.ToldAt + 0.1) return; var me = g.Deals.Me; double skill = me.ArmSkill(b.Arm); static float In(double v) => (float)Math.Round(v, 2);
        double bendSlow = me.MarkOf(b.Arm) is { Bend: > 0.1f } m ? 1 + 0.22 * m.Bend : 1;
        var body = new Body(In(me.Health / 100.0), In(b.Fray.Breath), In(b.Fray.Opening), In(b.Fray.Costs(b.Arm)), In(Combat.Of(b.Arm).Seconds * Mastery.Pace(skill) * bendSlow)); if (body == b.Told) return; b.Told = body; b.ToldAt = _time;
        var w = new NetDataWriter(); w.Put((byte)Tells.Body); w.Put(body.Health); w.Put(body.Breath); w.Put(body.Opening); w.Put(body.Costs); w.Put(body.Seconds); Send(g, w);
    }
    /// <summary>Whoever has got better with what they hold is told so, whatever taught them.</summary>
    void Learns(Guest g)
    {
        var b = g.Brawl; int level = Mastery.Level(g.Deals.Me.ArmSkill(b.Arm)); var was = b.Was; b.Was = (b.Arm, level); if (was.Arm != b.Arm || was.Level == 0 || level <= was.Level) return;
        Tell(g, Blow.Better); g.Deals.Say($"You are getting better with {Combat.Of(b.Arm).Name}: {Mastery.InWords(g.Deals.Me.ArmSkill(b.Arm))} (level {level}).");
    }
    void Landed(Guest g, double harm, bool hard = false) => Tell(g, hard || harm > Combat.Of(g.Brawl.Arm).Harm * 1.35 ? Blow.LandsHard : Blow.Lands);
    /// <summary>The next thing they have to fight with, and after the last, nothing.</summary>
    void NextArm(Guest g, int to = -1)
    {
        var b = g.Brawl; if (b.Rooted(_time) || b.Fray.Swinging) return; int n = (int)b.Arm; if (to >= 0) { if (to >= Combat.Weapons.Length || !g.Deals.Me.Owns((Arm)to)) return; n = to; } else do n = (n + 1) % Combat.Weapons.Length; while (!g.Deals.Me.Owns((Arm)n));
        b.Arm = (Arm)n; g.Deals.Say(b.Arm == Arm.None ? "Your hands are empty." : $"You take {Combat.Of(b.Arm).Name}. What it brings: {Combat.Of(b.Arm).Brings}.");
    }

    // ---- the fight ----

    /// <summary>Carries every fight on. The gate is held.</summary>
    void Fights(double delta)
    {
        if (_time >= _aboutAt + 0.1)
        {
            _aboutAt = _time; _warriors.Clear();
            for (int i = 0; i < _now.Count; i++) { ref readonly var w = ref _now.Walkers[i]; if (w.Look != Look.TrollWarrior || _part >= w.FallsAt) continue; double wakes = 60; if (!w.At(_part, out var p, out double f, out _)) { if (!w.Inside(_part, 1 / (1.3 * _o.SecondsPerHour), out var lair, out _)) continue; (p, f) = (lair.At, lair.Facing); if (lair.Pose == Pose.Sleeps) wakes = LairStirs; } foreach (var g in _guests.Values) if (Map.Distance(p, g.At) < wakes) { _warriors.Add((w.Id, p, f)); break; } }
        }
        Wilds(delta);
        if (_spillDay != Realm.Day) { if (_spillDay >= 0) Realm.FindSpills(); _spillDay = Realm.Day; }
        int hour = _now.Day * 24 + _now.Hour;
        foreach (var g in _guests.Values)
        {
            var b = g.Brawl; var me = g.Deals.Me; if (b.Hour != hour) { if (b.Hour >= 0) { me.Rest(Math.Max(1, hour - b.Hour)); Meet(b); } b.Hour = hour; }
            if (!me.Owns(b.Arm)) b.Arm = Arm.None;
            // Dead for good, and in their next life: set down where that one begins.
            if (me.Reborn is { } born) { BeginsAnew(g, born); continue; } if (b.Over != null) StandsOver(g);
            if (g.Deals.Slowed > 0 && _time >= b.SlowedUntil) g.Deals.Slowed = 0;
            if (b.Guards && b.Arm == Arm.SwordAndShield && b.DownAt < 0 && !me.Riding && !b.Rooted(_time) && !b.Fray.Swinging) b.Fray.Tire(Duel.ShieldTires * delta);
            WalksThem(g, delta); if (b.HeldUntil > 0 && _time >= b.HeldUntil) { b.HeldUntil = 0; Tell(g, Blow.Freed); g.Deals.Say(b.Cell == null && b.Roped ? "You work the ropes loose." : b.Cell != null ? "The door is unbarred, and they let you out." : "They let you out of the stocks."); b.Roped = false; if (b.Cell is { } gaol) { b.Cell = null; Move(g, Clear(gaol.Centre)); } }
            me.ArmInHand = b.Arm != Arm.None; if (me.Verdict is { } verdict) { me.Verdict = null; g.Deals.Say(verdict); }
            if (b.DownAt >= 0) { if (_time >= b.DownAt + (b.LaidBy != null ? Duel.Lies : Duel.Dark)) Rise(g); }
            // A blow asked for a moment too soon follows as soon as it can.
            else if (g.Blow is { } toward) { if (_time > g.BlowAt + WaitsFor) g.Blow = null; if (b.Arm is Arm.Bow or Arm.Longbow && me.Arrows <= 0) { g.Blow = null; g.Deals.Say("You have no arrows. A joiner's bench makes them from a plank."); } else if (_time >= b.HeldUntil && b.Fray.Strike(b.Arm, toward)) { g.Blow = null; if (b.Arm is Arm.Bow or Arm.Longbow) Realm.Looses(me); if (me.Riding) Realm.Mount(me, false); g.Deals.Stop(); g.Facing = toward; b.Spoilt = false; g.Leave = Math.Min(g.Leave, 1.5); } }
            b.Fray.Runs(g.Gait == Gait.Run && b.DownAt < 0 && !b.Rooted(_time) && !me.Riding && !me.Hitched && g.Deals.Doing is not (Busy.Ride or Busy.Drive), delta, g.Deals.Effort);
            Notice(g); Learns(g); TellBody(g);
            if (b.Fray.Foes.Count == 0 && b.Fray.Allies.Count == 0 && !b.Fray.Swinging && !b.Fray.Springing && b.Fray.Breath >= 1 && b.Fray.Opening <= 0) continue;
            if (_time >= b.NerveAt + 0.4) { b.NerveAt = _time; Nerves(g); }
            // Blows on others are dealt after this one's list has been read, since they may write on it.
            Weapon? missed = null; double way = 0;
            // An arrow meant for one of their own trolls stops at a player who stands nearer in its line.
            b.Fray.ArrowStopsAt = double.MaxValue; if (b.Arm is Arm.Bow or Arm.Longbow && b.Fray.Swinging) foreach (var o in _guests.Values) if (o != g && InTheWay(g, o, b.Fray.SwungWith, b.Fray.SwungToward)) b.Fray.ArrowStopsAt = Math.Min(b.Fray.ArrowStopsAt, Map.Distance(o.At, g.At));
            foreach (var n in b.Fray.Step(delta, g.At, g.Facing, Shielded(g), g.Up < OutOfReach && _time >= b.HeldUntil, Open).ToArray())
                switch (n.What)
                {
                    case FrayNews.Swished when n.By < 0: missed = b.Fray.SwungWith; way = b.Fray.SwungToward; break;
                    case FrayNews.FoeStruck or FrayNews.FoeFelled when n.By < 0: Landed(g, n.Harm, n.What == FrayNews.FoeFelled); break;
                    case FrayNews.Slipped: Tell(g, Blow.Slipped); break;
                    case FrayNews.EdgeChipped: g.Deals.Say("[color=#d08770]Something hidden in your weapon gives under the heavy blow, chipping the edge![/color]"); break;
                    case FrayNews.FoeKilled when IsBeast(n.Foe): if (n.By < 0) Landed(g, n.Harm, true); Killed(g, n.Foe, n.At, n.Facing, n.By); break;
                    case FrayNews.FoeKilled when n.By >= 0: Dies(n.Foe, n.At, n.Facing, true); Realm.SlainBy(n.By, n.Foe, me); g.Deals.Say($"{Realm.Souls[n.By].Name} brings the troll down."); break;
                    case FrayNews.FoeKilled: Landed(g, n.Harm, true); Slain(g, n.Foe, n.At, n.Facing); break;
                    case FrayNews.AllyDown: bool dies = Realm.Struck(n.By, me); b.Beside.Remove(n.By); Dies(n.By, n.At, n.Facing, dies); g.Deals.Say($"{Realm.Souls[n.By].Name} is struck down."); break;
                    case FrayNews.AllyLeft: b.Beside.Remove(n.By); break;
                    case FrayNews.Struck: b.HitAt = _time; Tell(g, Blow.Struck); g.Deals.Stop(); break;
                    case FrayNews.Guarded: b.Fray.Tire(Duel.CatchTires); Tell(g, Blow.Caught); break;
                    case FrayNews.StruckDown: Down(g, null, n.Foe); break;
                }
            if (missed is { } with && !b.Spoilt) Reaches(g, with, way);
        }
        Waylays(); Escorts(delta);
        if (_time >= _chaseAt + 0.5) { _chaseAt = _time; foreach (var g in _guests.Values) Sought(g); }
        Outcries(); Thievery(); foreach (var g in _guests.Values) if (g.Brawl.Chasers.Count > 0) Chase(g, delta);
        foreach (var g in _guests.Values) if (g.Brawl.Rivals.Count > 0) Rivals(g, delta);
    }
    bool Parries(Guest g) => g.Brawl.Guards && g.Brawl.Arm is not (Arm.None or Arm.SwordAndShield or Arm.Bow or Arm.Longbow) && _time - g.Brawl.GuardAt <= Duel.Parry && !g.Deals.Me.Riding && !g.Brawl.Rooted(_time) && !g.Brawl.Fray.Swinging;
    bool Shielded(Guest g) => g.Brawl.Guards && g.Brawl.Arm == Arm.SwordAndShield && g.Brawl.Fray.Breath > Duel.ShieldNeeds && !g.Deals.Me.Riding && !g.Brawl.Rooted(_time) && !g.Brawl.Fray.Swinging;

    /// <summary>The blow met none of their own trolls. It may meet another player, or a troll that is after somebody else.</summary>
    void Reaches(Guest g, Weapon with, double toward)
    {
        // Whoever it was meant for may have sprung from under it, and has an opening then.
        var slipped = new HashSet<Guest>(); foreach (var o in _guests.Values) if (o != g && o.Brawl.DownAt < 0 && Math.Abs(o.Up - g.Up) < OutOfReach && Ahead(g.At, toward, o.At, with.Reach + Combat.SpringNear, Math.PI / 2) && Between(g.At, o.At, Math.Min(g.Up, o.Up)) && o.Brawl.Fray.Slips()) { slipped.Add(o); Tell(o, Blow.Slipped); }
        // Nobody strikes somebody under fourteen, and nobody under fourteen strikes people: a blow of theirs still meets a troll.
        double least = double.MaxValue; Guest? hit = null; int troll = -1; bool young = Realm.Child(g.Deals.Me);
        foreach (var o in _guests.Values)
        {
            if (o == g) continue; double d = Map.Distance(BodyAt(o), g.At);
            if (!slipped.Contains(o) && d < least && InTheWay(g, o, with, toward)) { least = d; hit = o; troll = -1; }
            foreach (var f in o.Brawl.Fray.Foes) if (Map.Distance(f.At, g.At) is var e && e < least && g.Up < OutOfReach && Ahead(g.At, toward, f.At, with.Reach, Combat.ArcOf(with.Arm)) && Open(g.At, f.At)) { least = e; hit = o; troll = f.Id; }
        }
        int soul = -1; var stood = default(Point); double turned = 0;
        for (int i = 0; i < _now.Count; i++)
        {
            // Nobody strikes a child, and whoever is in a fight of their own already looks after themselves.
            ref readonly var w = ref _now.Walkers[i]; if (young || w.Look is Look.Child or Look.Troll or Look.TrollWarrior || _part >= w.FallsAt) continue;
            // Whoever is under a roof is struck where they sit, lie or stand there, and not through its wall.
            double up = 0; if (!w.At(_part, out var p, out double facing, out _)) { if (!w.Inside(_part, 1 / (1.3 * _o.SecondsPerHour), out var nook, out _)) continue; (p, facing, up) = (nook.At, nook.Facing, nook.Up); if (Map.Distance(p, g.At) < least && _houses.Between(g.At, p, g.Up)) continue; }
            if (Map.Distance(p, g.At) >= least || Math.Abs(up - g.Up) >= OutOfReach) continue;
            if (Realm.Souls[w.Id] is { Alive: true, Clan: < 0, Family: >= 0 } && (!Loose(w.Id) || g.Brawl.Rivals.ContainsKey(w.Id) || g.Brawl.Chasers.ContainsKey(w.Id)) && Ahead(g.At, toward, p, with.Reach, Combat.ArcOf(with.Arm)) && Between(g.At, p)) { least = Map.Distance(p, g.At); soul = w.Id; stood = p; turned = facing; }
        }
        if (soul >= 0) { Beats(g, soul, stood, turned, with); return; }
        if (hit == null) { if (!young) StrikesAsleep(g, toward, with); return; } double opened = g.Brawl.Fray.Opened(); with = with with { Harm = (int)Math.Round(with.Harm * opened) }; g.Deals.Me.Practise(with.Arm, Mastery.PerBlow); Landed(g, with.Harm);
        if (opened > 1 && Upkeep.Of(with.Arm) is { } strikeGear && g.Deals.Me.StressChip(strikeGear)) g.Deals.Say("[color=#d08770]Something hidden in your weapon gives under the heavy blow![/color]");
        if (troll >= 0) { if (hit.Brawl.Fray.Meddle(troll, with, -1) is { What: FrayNews.FoeKilled } n) Slain(g, n.Foe, n.At, n.Facing); return; }
        // Whoever lay down to sleep sees nothing coming, and the blow wakes them.
        bool slept = hit.Deals.Me.RestsFrom > 0; if (slept) hit.Deals.Roused("A blow wakes you.");
        var v = hit.Brawl; bool front = !slept && Math.Abs(Turn(hit.Facing, Math.Atan2(g.At.Y - hit.At.Y, g.At.X - hit.At.X))) <= Combat.ShieldArc, parried = front && Parries(hit), caught = front && Shielded(hit);
        // A blow from where they could not see it coming, from somebody they were not fighting, puts them down at once. Armour that takes it saves them.
        bool unseen = !front && !caught && (slept || Math.Abs(Turn(hit.Facing, Math.Atan2(g.At.Y - hit.At.Y, g.At.X - hit.At.X))) > Justice.SightArc) && !Recently(g.Deals.Me, hit.Deals.Me) && !Recently(hit.Deals.Me, g.Deals.Me) && g.Deals.Stirs != Stir.Loud && with.Arm is not (Arm.Bow or Arm.Longbow);
        if (parried) { Tell(hit, Blow.Caught); bool chipped = Upkeep.Of(hit.Brawl.Arm) is { } pg && hit.Deals.Me.StressChip(pg); hit.Deals.Say(chipped ? "You turn it aside, [color=#d08770]though a hidden flaw in your weapon chips under the shock![/color]" : "You turn it aside."); g.Deals.Say("They turn it aside."); return; }
        int harm = Math.Max(1, (int)Math.Round(with.Harm * Duel.PersonTakes * (caught ? Combat.ShieldLets : 1) * (!front && with.Arm == Arm.Dagger ? 2 : 1))); var me = g.Deals.Me; var them = hit.Deals.Me;
        // Whoever strikes first does wrong, whether or not anybody dies of it. Whoever strikes back does not, nor is every blow of one fight another wrong.
        if (!Recently(them, me) && g.Deals.SoughtHere(them, hit.At) is { } sought)
        {
            // The village would have done the same. If they strike back they begin it.
            if (!(_forTheVillage.TryGetValue((me, them), out double told) && _time - told < Duel.Began)) g.Deals.Say($"{sought.Place.Name} is looking for them, and nobody here holds it against you."); _forTheVillage[(me, them)] = _time;
        }
        else if (!Recently(them, me))
        {
            if (!Recently(me, them) && them.Health > (!caught && them.ArmourLeft > 0 ? Duel.Bruise : harm)) { var deed = Realm.Wronged(CrimeKind.Blows, me, them, g.At, 0, g.Deals.Saw()); if (deed.Seen > 0) g.Deals.Say($"You struck first. {deed.Say}"); }
            _began[(me, them)] = _time;
        }
        bool worn = !caught && Realm.ArmourTakes(them); if (worn) { harm = Duel.Bruise; g.Deals.Say(them.ArmourLeft > 0 ? "Their armour takes it." : "Their armour takes it, and is beaten out of use."); hit.Deals.Say(them.ArmourLeft > 0 ? $"Your armour takes it. {them.ArmourLeft} more." : "Your armour takes it, and will take no more until it is mended."); }
        if (!caught && !worn && with.Arm == Arm.Bow) { v.SlowedUntil = _time + Duel.SlowedFor; hit.Deals.Slowed = Duel.ArrowSlows; }
        if (caught) v.Fray.Tire(Duel.CatchTires);
        if (unseen && !worn) harm = Math.Max(harm, them.Health);
        v.HitWith = with.Arm; Realm.Hurt(them, harm); v.HitBy = g; v.HitByAt = _time; hit.Deals.Stop(); Tell(hit, caught ? Blow.Caught : Blow.Struck);
        if (!caught) v.HitAt = _time;
        if (!caught && (with.Fells || with.Breaks)) { v.ShakenUntil = _time + (with.Fells ? Duel.Flat : Duel.Shaken); v.Spoilt = v.Fray.Swinging; }
        if (them.Health <= 0) Down(hit, g, -1);
    }
    /// <summary>One of the land's people is struck. A guard stands and may know who did it; anybody else who lives runs for home, and stays in for the hour after.</summary>
    void Beats(Guest g, int id, Point at, double facing, Weapon with)
    {
        with = with with { Harm = (int)Math.Round(with.Harm * g.Brawl.Fray.Opened()) }; g.Deals.Me.Practise(with.Arm, Mastery.PerBlow); Landed(g, with.Harm);
        if (Realm.Souls[id].Gang >= 0) { MeetsRobber(g, id, at, facing, with, with.Harm * Duel.PersonTakes); return; }
        var me = g.Deals.Me; var p = Realm.Souls[id]; string name = p.Name; bool first = !(_set.TryGetValue((me, id), out double began) && _time - began < Duel.Began);
        bool mail = Realm.GuardArmourTakes(id); if (mail) g.Deals.Say("Their mail takes it.");
        if (_frames.Strike(me, id, mail ? Duel.Bruise : Math.Max(1, (int)Math.Round(with.Harm * Duel.PersonTakes)), first, g.Deals.Saw()) is not { } came) return; _set[(me, id)] = _time;
        if (_time - g.Brawl.StruckAt > Duel.Began) g.Brawl.Struck.Clear(); g.Brawl.StruckAt = _time; g.Brawl.Struck.Add(id);
        if (came.Died) { _set.Remove((me, id)); g.Brawl.Rivals.Remove(id); g.Brawl.Chasers.Remove(id); g.Deals.Do("close", _time); Dies(id, at, facing, true); g.Deals.Say($"{name} is dead. {came.Deed?.Say}"); Rouse(g, at); return; }
        if (came.Deed is { } deed) g.Deals.Say($"You have struck {name}. {deed.Say}"); Rouse(g, at); if (p.Health <= Realm.BeatenDown) g.Deals.Say($"{name} is beaten and can take no more. Another blow would kill them.");
        if (g.Brawl.Rivals.TryGetValue(id, out var r)) { if (r.Doing != AllyDoing.Swinging || with.Fells || with.Breaks) { r.Doing = AllyDoing.Reeling; r.Clock = 0; } } else if (p.Calling != Job.Guard) { if (Upright(id) != null) _stares[id] = (g, _time + Glares, false); Flies(id, at); }
        else if (!Loose(id) || g.Brawl.Chasers.ContainsKey(id))
        {
            // A guard who is struck needs no name to go by. The blow stops them for a moment and no longer.
            if (!g.Brawl.Chasers.TryGetValue(id, out var c)) { g.Brawl.Chasers[id] = c = new() { At = at, Facing = facing }; g.Deals.Say($"{name} is a guard, and comes for you."); }
            c.Struck = true; c.ReelsUntil = _time + (with.Fells ? Duel.Flat : with.Breaks ? Combat.Winded * 2 : Combat.Winded);
        }
    }
    void Flies(int id, Point at) { if (Map.Distance(at, Realm.HomeOf(Realm.Families[Realm.Souls[id].Family])) < ByHome) Bolts(id, at); }
    /// <summary>A purse is demanded, with a weapon in hand. Whoever it is asked of answers as they are, and whoever sees it may take their side.</summary>
    string Demand(Guest g, int id)
    {
        var b = g.Brawl; var me = g.Deals.Me; if (Loose(id)) return "They are past talking."; Walker? them = null; int about = 0; var at = default(Point); double facing = 0;
        for (int i = 0; i < _now.Count; i++) if (_now.Walkers[i].Id == id && _part < _now.Walkers[i].FallsAt && _now.Walkers[i].At(_part, out at, out facing, out _)) { them = _now.Walkers[i]; break; } if (them is not { } w) return "They are gone.";
        if (Realm.Souls[id].Years(Realm.Day) < 16) return "They are a child, and have nothing.";
        for (int i = 0; i < _now.Count; i++) if (_now.Walkers[i] is { Look: Look.Commoner } o && o.Id != id && _part < o.FallsAt && o.At(_part, out var p, out _, out _) && Map.Distance(p, at) < SeesFight && Realm.Souls[o.Id] is { Alive: true, Clan: < 0 } && Open(p, at)) about++;
        var (answer, deed) = _frames.Demand(me, id, g.At, _part, _now, about, b.Arm, Beside(g)); string name = Realm.Souls[id].Name; if (answer == Answer.None) return deed.Say;
        if (_time - b.StruckAt > Duel.Began) b.Struck.Clear(); b.StruckAt = _time; b.Struck.Add(id); string say;
        switch (answer)
        {
            case Answer.Yields: say = $"{name} hands you {deed.Coins:N0} coins. {deed.Say}"; Flies(id, at); break;
            case Answer.Runs: say = $"{name} will not, and runs for it. {deed.Say}"; Flies(id, at); break;
            default:
                say = $"{name} will not, and comes at you. {deed.Say}"; if (w.Job == Job.Guard) b.Chasers[id] = new() { At = at, Facing = facing, Struck = true }; else b.Rivals[id] = new() { Goes = { At = at, Facing = facing }, Look = w.Look, Job = w.Job, Since = _time }; break;
        }
        Rouse(g, at, id); return say;
    }
    /// <summary>Other players with something in hand who stand with one.</summary>
    int Beside(Guest g) => _guests.Values.Count(o => o != g && o.Brawl.Arm != Arm.None && !o.Brawl.Rooted(_time) && Map.Distance(o.At, g.At) < Company);
    /// <summary>Everybody who sees it makes up their own mind whether to turn on whoever does this. Guards have the law to go by.</summary>
    void Rouse(Guest g, Point at, int but = -1)
    {
        var b = g.Brawl; if (b.Rooted(_time)) return; var me = g.Deals.Me; int with = Beside(g); var look = new List<(int Id, Point At, double Facing, Look Look, Job Job, double Far)>();
        for (int i = 0; i < _now.Count; i++)
        {
            ref readonly var w = ref _now.Walkers[i]; if (w.Id == but || w.Look is not Look.Commoner || w.Job == Job.Guard || _part >= w.FallsAt || !w.At(_part, out var p, out double facing, out _) || Map.Distance(p, at) is var far && far > SeesFight || Loose(w.Id) || Realm.Souls[w.Id] is not { Alive: true, Clan: < 0, Family: >= 0 }) continue;
            if (far < 2 || Open(p, at)) look.Add((w.Id, p, facing, w.Look, w.Job, far));
        }
        // Whoever was struck answers first, then the nearest.
        foreach (var w in look.OrderBy(x => b.Struck.Contains(x.Id) ? -1 : x.Far))
        {
            if (b.Rivals.Count >= PeopleToATroll) break; if (!Realm.StrikesBack(w.Id, b.Struck, b.Rivals.Keys, look.Count - 1, me, b.Arm, with, w.At)) continue;
            b.Rivals[w.Id] = new() { Goes = { At = w.At, Facing = w.Facing }, Look = w.Look, Job = w.Job, Since = _time }; g.Deals.Say(b.Struck.Contains(w.Id) ? $"{Realm.Souls[w.Id].Name} turns on you." : $"{Realm.Souls[w.Id].Name} takes their side and comes at you."); if (!b.Struck.Contains(w.Id)) _set[(me, w.Id)] = _time;
        }
    }
    /// <summary>Those who strike back, a moment further on: they come, swing, get their breath, and may think better of it.</summary>
    void Rivals(Guest g, double delta)
    {
        var b = g.Brawl; var me = g.Deals.Me; bool think = _time >= b.RouseAt + 0.4; if (think) b.RouseAt = _time; int with = think ? Beside(g) : 0;
        foreach (var (id, r) in b.Rivals.ToArray())
        {
            if (!Realm.Souls[id].Alive) { b.Rivals.Remove(id); continue; } var c = r.Goes; var arm = Combat.Of(r.Arm); double far = Map.Distance(c.At, g.At); r.Clock += delta;
            if (r.Robs && b.Stopped is { Blows: false } && !b.Rooted(_time)) { Stands(g, id, r, delta); continue; } bool done = b.Rooted(_time) || far > GivesUpFar || r.Doing == AllyDoing.Coming && _time - r.Since > GivesUpIn; if (!done && think) { var others = b.Rivals.Keys.Where(o => o != id).ToList(); done = Realm.GivesOver(id, b.Struck, others, others.Count, me, b.Arm, with, c.At); }
            if (done) { b.Rivals.Remove(id); Stays(id, c.At, c.Facing); if (Realm.Souls[id].Gang is >= 0 and var band) Bolts(id, c.At, Realm.Clans[band].Camp); else Flies(id, c.At); continue; }
            double toThem = Math.Atan2(g.At.Y - c.At.Y, g.At.X - c.At.X); bool reach = g.Up < OutOfReach && Between(c.At, g.At);
            switch (r.Doing)
            {
                case AllyDoing.Coming: if (far <= arm.Reach * 0.85 && reach) { r.Doing = AllyDoing.Swinging; r.Clock = 0; r.Landed = false; r.Toward = c.Facing = toThem; } else Follows(c, g.At, Runs, delta); break;
                case AllyDoing.Swinging:
                    if (!r.Landed && r.Clock >= arm.Seconds * arm.LandsAt)
                    {
                        r.Landed = true; r.Since = _time; if (far <= arm.Reach + Combat.SpringNear && b.Fray.Slips()) { Tell(g, Blow.Slipped); break; } if (!reach || !Ahead(c.At, r.Toward, g.At, arm.Reach, Combat.StrikeArc)) break; bool caught = Shielded(g) && Math.Abs(Turn(g.Facing, toThem + Math.PI)) <= Combat.ShieldArc;
                        Realm.Hurt(me, !caught && me.TakesOnArmour() ? Duel.Bruise : Math.Max(1, (int)Math.Round(arm.Harm * Unhandy * Duel.PersonTakes * (caught ? Combat.ShieldLets : 1)))); g.Deals.Stop(); if (caught) b.Fray.Tire(Duel.CatchTires); Tell(g, caught ? Blow.Caught : Blow.Struck); if (!caught) b.HitAt = _time;
                        if (me.Health <= 0) { if (r.Robs) b.RobbedBy = Realm.Souls[id].Gang; else b.TakenBy = id; Down(g, null, -1); }
                    }
                    if (r.Clock >= arm.Seconds) { r.Doing = AllyDoing.Resting; r.Clock = 0; } break;
                case AllyDoing.Reeling: if (r.Clock >= Combat.Winded) { r.Doing = AllyDoing.Coming; r.Clock = 0; } break;
                default: c.Facing = toThem; if (r.Clock >= r.Rests) { r.Doing = AllyDoing.Coming; r.Clock = 0; } break;
            }
            Stays(id, c.At, c.Facing);
        }
        if (b.Rivals.Count == 0) b.Struck.Clear();
    }
    /// <summary>For the rest of this hour they are where the fight has brought them, so that whatever looks for them finds them there.</summary>
    void Stays(int id, Point at, double facing, Pose pose = Pose.None) { StaysIn(_now, id, at, facing, pose); if (pose != Pose.None && _hasReady) StaysIn(_ready, id, at, facing, pose); }
    static void StaysIn(Frame f, int id, Point at, double facing, Pose pose) { for (int i = 0; i < f.Count; i++) if (f.Walkers[i] is var w && w.Id == id) { f.Walkers[i] = new Walker { Id = id, Look = w.Look, Job = w.Job, Hooded = w.Hooded, From = at, To = at, Facing = (float)facing, FallsAt = 2, Size = w.Size, PoseBefore = pose, Pose = pose }; return; } }
    /// <summary>Seconds for which a blow that cannot begin yet is kept.</summary>
    const double WaitsFor = 0.35;
    /// <summary>The share of a weapon's harm that people do who do not fight for a living, how far they will follow, and for how many seconds without getting a blow in.</summary>
    const double Unhandy = 0.6, GivesUpFar = 30, GivesUpIn = 12;
    readonly Dictionary<(Settler By, int To), double> _set = new();
    /// <summary>What they did is answered for, and that fight is over. The next blow begins another, and is another wrong.</summary>
    void Answers(Guest g) { foreach (var k in _set.Keys.Where(k => k.By == g.Deals.Me).ToList()) _set.Remove(k); g.Brawl.Struck.Clear(); }
    /// <summary>From where they stand they run home by the lanes, as fast as they can, and in at the door.</summary>
    void Bolts(int id, Point at, Point? to = null)
    {
        var home = to ?? Realm.HomeOf(Realm.Families[Realm.Souls[id].Family]); var way = Realm.Way(at, home);
        // From under a roof they go out by its door. Whoever is at home already gets up, and is there still.
        if (Upright(id) is { } up && Map.Distance(up.At, at) < 0.1)
        {
            if (_frames.Walks(at, true, home, out _) is { } round) way = round;
            else { for (int i = 0; i < _now.Count; i++) if (_now.Walkers[i] is var w && w.Id == id) _now.Walkers[i] = new Walker { Id = id, Look = w.Look, Job = w.Job, Hooded = w.Hooded, From = at, To = at, HiddenBefore = true, HiddenAfter = true, Indoors = true, Nooks = new() { up }, Facing = w.Facing, FallsAt = 2, Size = w.Size }; return; }
        }
        double far = TownPlan.Length(way), start = _part + 0.5 / _o.SecondsPerHour, takes = far / Runs / _o.SecondsPerHour;
        for (int i = 0; i < _now.Count; i++) if (_now.Walkers[i] is var w && w.Id == id)
            _now.Walkers[i] = far < 1 || start >= 0.999 ? new Walker { Id = id, Look = w.Look, Job = w.Job, Hooded = w.Hooded, From = at, To = at, Facing = w.Facing, FallsAt = 2, Size = w.Size }
                : new Walker { Id = id, Look = w.Look, Job = w.Job, Hooded = w.Hooded, From = at, To = start + takes > 1 ? TownPlan.Along(way, far * (1 - start) / takes) : home, Path = way, Metres1 = Math.Min(far, far * (1 - start) / takes), Start = (float)start, Stop = (float)Math.Min(1, start + takes), HiddenAfter = to == null && start + takes <= 1, FallsAt = 2, Size = w.Size };
        if (_hasReady && to == null) for (int i = 0; i < _ready.Count; i++) if (_ready.Walkers[i] is var w && w.Id == id) _ready.Walkers[i] = new Walker { Id = id, Look = w.Look, Job = w.Job, Hooded = w.Hooded, From = home, To = home, HiddenBefore = true, HiddenAfter = true, FallsAt = 2, Size = w.Size };
    }
    /// <summary>Where somebody is under a roof, on their feet: out of the bed and up from the bench. Null if they are not under one.</summary>
    Nook? Upright(int id)
    {
        for (int i = 0; i < _now.Count; i++) if (_now.Walkers[i] is var w && w.Id == id) return !w.At(_part, out _, out _, out _) && w.Inside(_part, 1 / (1.3 * _o.SecondsPerHour), out var n, out _) ? n with { From = 0, Up = n.Pose == Pose.Sleeps ? Math.Max(0, n.Up - BedHigh) : n.Up, Pose = Pose.None, Works = false, Enters = false } : null;
        return null;
    }
    /// <summary>Metres a second somebody makes who is running from a blow, and how far from home they still make for it. Whoever is out on the roads has only the road.</summary>
    const double Runs = 4.6, ByHome = 600;
    /// <summary>Blows on somebody a village is looking for, struck in that village, and when.</summary>
    readonly Dictionary<(Settler By, Settler To), double> _forTheVillage = new();
    bool Recently(Settler by, Settler to) => _began.TryGetValue((by, to), out double at) && _time - at < Duel.Began;

    void Slain(Guest g, int troll, Point at, double facing) { if (IsBeast(troll)) { Killed(g, troll, at, facing, -1); return; } Dies(troll, at, facing, true); long had = Realm.Slay(g.Deals.Me, troll); g.Deals.Say(had > 0 ? $"The troll is down. It had {had:N0} coins on it." : "The troll is down."); }

    void Down(Guest g, Guest? by, int troll)
    {
        var b = g.Brawl; var me = g.Deals.Me; b.DownAt = _time; b.DownBy = troll; b.Fray.Break(); b.Chasers.Clear(); g.Blow = null; g.Deals.LetGo(); g.Deals.Stop(); g.Deals.Do("close", _time); if (me.Riding) Realm.Mount(me, false); Tell(g, Blow.Down);
        string again = Realm.GoesDown(me, by != null ? "blows" : IsBeast(troll) ? "beasts" : troll >= 0 ? "trolls" : "blows", by != null ? Realm.Leaves(b.HitBy == by ? b.HitWith : by.Brawl.Arm) : IsBeast(troll) ? Wound.Cut : Wound.Break) ? " You were wounded already: once death is for good, this could have been yours." : "";
        // Struck down with a wound still on them: that was their death.
        if (me.Reborn != null) { by?.Deals.Say("They were wounded already, and that was more than they could take. They are dead." + Killing(by, me, g.At, Recently(me, by.Deals.Me))); return; }
        if (by == null) { g.Deals.Say("You are struck down." + again); return; }
        bool fair = Recently(me, by.Deals.Me);
        if (BroughtIn(g, by) is { } said) { Realm.Fall(me, g.At, _o.Falls, fair); by.Deals.Say(said); _began.Remove((me, by.Deals.Me)); _began.Remove((by.Deals.Me, me)); return; }
        // Down is not dead: they lie where they fell, and whoever stands over them chooses what comes of it.
        b.LaidBy = by; b.FellAt = g.At; g.Deals.Say("You are struck down. You can crawl, call out and plead. Left alone, you come round in a minute or two." + again);
        by.Deals.Say("They are down. Bend over them (F) to take what you want or to finish it, or leave them be.");
    }
    /// <summary>Whether somebody lying struck down may drag themselves to there: slowly, from where they fell.</summary>
    bool Crawls(Guest g, Point to) => g.Brawl is { LaidBy: not null, DownAt: >= 0 } b && _time >= b.HeldUntil && Map.Distance(to, b.FellAt) <= Duel.Crawl * (_time - b.DownAt) + 1;
    /// <summary>The finishing blow, chosen by whoever stands over them. It is a killing unless they began it. Until death is for good they come round as the dead did before.</summary>
    /// <summary>Somebody struck down is bound where they lie. When they come round the ropes hold them a few minutes, and then they work free.
    /// shortcut: the rope is a length of cloth, and nobody can cut them loose sooner; give ropes and a knife to it when those are things.</summary>
    string Ties(Guest by, Settler victim)
    {
        var g = _guests.Values.FirstOrDefault(o => o.Deals.Me == victim); if (g == null || g == by || g.Brawl.LaidBy == null || g.Brawl.DownAt < 0 || Map.Distance(g.At, by.At) > Realm.HandsReach * 2) return "They are gone.";
        if (g.Brawl.Tied || g.Brawl.Roped) return "They are bound already."; if (!by.Deals.Me.Spend(Ware.Cloth, 1)) return "You have nothing to bind them with. A length of cloth would do.";
        g.Brawl.Tied = true; g.Deals.Say("Somebody binds your hands and feet."); bool fair = Recently(victim, by.Deals.Me);
        return "You bind them hand and foot. It will hold a few minutes after they come round." + (fair ? "" : " " + Realm.Wronged(CrimeKind.Blows, by.Deals.Me, victim, by.At, 0, by.Deals.Saw()).Say);
    }
    /// <summary>Anybody near can cut somebody loose who is bound.</summary>
    string CutsLoose(Guest by, int id)
    {
        if (_guests.Values.FirstOrDefault(o => o.Id == id) is not { } g || g == by || !g.Brawl.Roped || g.Brawl.HeldUntil <= _time || Map.Distance(g.At, by.At) > Realm.HandsReach || Math.Abs(g.Up - by.Up) > 1 || !Between(by.At, g.At)) return "They are not bound.";
        g.Brawl.HeldUntil = 0; g.Brawl.Roped = false; Tell(g, Blow.Freed); g.Deals.Say("Somebody cuts you loose."); return "You cut them loose.";
    }
    public const double FinishTakes = 3;
    /// <summary>They stand over somebody struck down and raise what they have in hand: it takes a while, all can see it, and it comes to nothing if they are moved, struck or stopped.</summary>
    string Finish(Guest by, Settler victim)
    {
        if (_guests.Values.FirstOrDefault(o => o.Deals.Me == victim) is not { } g || g == by || g.Brawl.LaidBy == null || g.Brawl.DownAt < 0 || Map.Distance(g.At, by.At) > Realm.HandsReach * 2) return "They are gone.";
        if (by.Brawl.Over != null) return "You are at it already."; by.Blow = null; by.Brawl.Over = (victim, by.At, _time); by.Deals.Stands((int)(FinishTakes * 1000)); g.Deals.Say("They stand over you to finish it. Plead, or hope that somebody comes."); return "You stand over them. Hold still.";
    }
    void StandsOver(Guest by)
    {
        var (victim, from, since) = by.Brawl.Over!.Value; if (Map.Distance(from, by.At) > 0.5 || by.Brawl.DownAt >= 0 || by.Brawl.HitAt > since || by.Blow != null) { by.Brawl.Over = null; by.Deals.Stands(0); by.Deals.Say("You leave it."); return; }
        if (_time < since + FinishTakes) return; by.Brawl.Over = null; by.Deals.Say(Finished(by, victim));
    }
    /// <summary>What a killing is held as, unless they who died began it. The dead tell nobody who it was.</summary>
    string Killing(Guest by, Settler victim, Point at, bool fair) => fair ? "" : " " + Realm.Wronged(CrimeKind.Killing, by.Deals.Me, victim, at, 0, by.Deals.Saw(), unaware: true).Say;
    /// <summary>Dead for good, and in their next life: the body stays where it fell, and they are set down where that life begins.</summary>
    void BeginsAnew(Guest g, Point born)
    {
        var b = g.Brawl; var me = g.Deals.Me; if (g.Stood != null) LiesDead(g.Face, g.Worn.Figure, g.Worn.Seed, g.At, g.Facing); NewFace(g);
        me.Reborn = null; b.LaidBy = null; b.BroughtTo = null; b.TakenBy = b.RobbedBy = b.DownBy = -1; b.Stopped = null; b.DownAt = -1; b.HitBy = null; b.Over = null; b.Tied = b.Roped = false; b.HeldUntil = 0; b.Cell = null; b.Led = null; b.Fray.Foes.Clear(); b.Fray.Allies.Clear(); b.Beside.Clear(); b.Chasers.Clear();
        foreach (var (id, r) in b.Rivals) Flies(id, r.Goes.At); b.Rivals.Clear(); g.Blow = null; g.Deals.LetGo(); g.Deals.Stop(); Tell(g, Blow.Freed); Move(g, Clear(born)); g.Deals.Dead();
    }
    string Finished(Guest by, Settler victim)
    {
        var g = _guests.Values.FirstOrDefault(o => o.Deals.Me == victim); if (g == null || g == by || g.Brawl.LaidBy == null || g.Brawl.DownAt < 0 || Map.Distance(g.At, by.At) > Realm.HandsReach * 2) return "They are gone.";
        bool fair = Recently(victim, by.Deals.Me); g.Brawl.Tied = false; Realm.Finish(victim); if (_o.DeathIsFinal) { _began.Remove((victim, by.Deals.Me)); _began.Remove((by.Deals.Me, victim)); return "It is done. They are dead." + (fair ? " They began it, and nobody can hold it against you." : Killing(by, victim, g.At, false)); }
        Realm.Fall(victim, g.At, _o.Falls, fair); g.Brawl.LaidBy = null; g.Brawl.DownAt = _time; _began.Remove((victim, by.Deals.Me)); _began.Remove((by.Deals.Me, victim));
        g.Deals.Say("You are given the finishing blow. Death is not for good yet, so you will come round, and it has been counted.");
        return fair ? "It is done. They began it, and nobody can hold it against you." : "It is done. " + Realm.Wronged(CrimeKind.Killing, by.Deals.Me, victim, g.At, 0, by.Deals.Saw()).Say;
    }
    /// <summary>
    /// If the village they fall in is looking for them, its people take them from whoever struck them down, and give the price for it.
    /// They pay out of their purse before it falls, and stand in the stocks for the rest. Returns what is said to whoever did it.
    /// </summary>
    string? BroughtIn(Guest g, Guest by)
    {
        var b = g.Brawl; var me = g.Deals.Me; Realm.Drink(me, g.At); Realm.Drink(by.Deals.Me, by.At); if (Realm.PlaceAt(g.At) is not { } place || Realm.WhyNotBringIn(by.Deals.Me, me, place.Id) != null) return null;
        var (paid, _, days, say) = Realm.BringIn(by.Deals.Me, me, place.Id); Answers(g); if (days > 0) { b.Roped = false; b.HeldUntil = _time + Duel.Dark + days * Duel.StocksADay; }
        b.BroughtTo = (place, $"{place.Name} was looking for you, and you have been brought in. {Answered(paid, days)}"); g.Deals.Say($"You are struck down, and {place.Name} was looking for you."); return say;
    }
    /// <summary>The people they set about have beaten them down. They keep what they carry, and answer for what they did where those people live.</summary>
    void HandedOver(Guest g)
    {
        var b = g.Brawl; var me = g.Deals.Me; int by = b.TakenBy; var (place, paid, days) = Realm.HandedOver(me, by); me.ComeRound(); b.TakenBy = -1; b.DownAt = -1; b.HitBy = null; Answers(g); g.Deals.Say($"The people of {place.Name} have beaten you down and hold you for what you did. {Answered(paid, days)}");
        if (days > 0) LedOff(g, place, by, days * Duel.StocksADay); else Move(g, Clear(place.Centre));
    }
    static string Answered(long paid, int days) => $"{(paid > 0 ? $"You pay {paid:N0} coins. " : "")}{(days > 0 ? $"For the rest you are held for {days * Duel.StocksADay:0} seconds." : "That is the end of it.")}";
    /// <summary>They come round where the nearest people live, badly hurt, and with whatever they were left.</summary>
    void Rise(Guest g)
    {
        var b = g.Brawl; var me = g.Deals.Me; bool bound = b.Tied; b.Tied = false; if (b.TakenBy >= 0) { b.Roped = false; HandedOver(g); return; }
        if (b.LaidBy != null && b.BroughtTo == null)
        {
            b.LaidBy = null; me.ComeRound(); b.DownAt = -1; b.HitBy = null; b.Fray.Foes.Clear(); b.Fray.Allies.Clear(); b.Beside.Clear(); Move(g, g.At);
            g.Deals.Say($"You come round where you fell. You carry a wound for {Realm.WoundLeft(me)} days; herbs bound on it shorten that.");
            if (bound && b.HeldUntil <= _time) { b.Roped = true; b.HeldUntil = _time + Duel.Tied; Tell(g, Blow.Held); Tell(g, Blow.Roped); g.Deals.Say("You are bound hand and foot. You will have the ropes worked loose in a few minutes."); }
            return;
        }
        b.LaidBy = null;
        if (b.BroughtTo is { } to)
        {
            me.ComeRound(); b.BroughtTo = null; b.DownAt = -1; b.HitBy = null; b.Fray.Foes.Clear(); b.Fray.Allies.Clear(); b.Beside.Clear(); g.Deals.Say(to.Say + (_o.Falls == Falls.Nothing ? "" : " What else you had on you lies where you fell."));
            if (b.HeldUntil > _time) LedOff(g, to.Place, -1, b.HeldUntil - _time); else Move(g, Clear(to.Place.Centre)); return;
        }
        var place = Realm.PlaceAt(g.At, 1e9)!; string lost = _o.Falls == Falls.Nothing ? "" : _o.Falls == Falls.Goods ? "Your coins and goods lie where you fell. " : "All you had on you lies where you fell. ";
        if (b.RobbedBy >= 0) { var (where, coins) = Realm.StrippedBy(Realm.Clans[b.RobbedBy], Realm.Clans[b.RobbedBy].Members.Take(AtOnce).ToList(), me, g.At); b.RobbedBy = -1; b.Stopped = null; place = where; lost = $"The robbers took {coins:N0} coins and most of what you carried. "; }
        else if (IsBeast(b.DownBy)) { var (where, meat) = Realm.Mauled(me, b.DownBy, g.At); place = where; lost = meat > 0 ? "The wolves had the meat out of your pack. " : ""; }
        else if (b.DownBy >= 0) { var (where, coins, food) = Realm.Beaten(me, b.DownBy, g.At); place = where; lost = coins > 0 && food > 0 ? $"The trolls took {coins:N0} coins and your food. " : coins > 0 ? $"The trolls took {coins:N0} coins. " : food > 0 ? "The trolls took your food. " : ""; } else me.ComeRound();
        b.DownAt = -1; b.HitBy = null; b.Fray.Foes.Clear(); b.Fray.Allies.Clear(); b.Beside.Clear(); var spot = place.Centre; if (Map.Distance(spot, g.At) < Aside) { double way = 2 * Math.PI * _dice.NextDouble(); spot = Enumerable.Range(0, 16).Select(i => new Point(g.At.X + Aside * Math.Cos(way + i * Math.PI / 8), g.At.Y + Aside * Math.Sin(way + i * Math.PI / 8))).Where(p => !Realm.Land.Wet(p) && !Solid(p)).DefaultIfEmpty(spot).First(); }
        Move(g, Clear(spot)); g.Deals.Say($"You come round in {place.Name}, where they carried you. {lost}Time mends a wound, and herbs help.");
    }
    /// <summary>Nobody saves what they carry by pulling the plug: whoever goes with a blow from another player still fresh on them is killed by it.</summary>
    void Quits(Guest g)
    {
        var me = g.Deals.Me; var by = g.Brawl.HitBy;
        if (by != null && g.Brawl.DownAt < 0 && _time - g.Brawl.HitByAt < Duel.Fresh) { Realm.Hurt(me, 1000); Down(g, by, -1); }
        bool lay = g.Brawl.LaidBy != null;
        // Whoever goes while they lie struck down leaves what they carry where they lay, as if it had been finished.
        if (g.Brawl.LaidBy is { } over) { Realm.Fall(me, g.At, _o.Falls, Recently(me, over.Deals.Me)); g.Brawl.LaidBy = null; }
        foreach (var (id, r) in g.Brawl.Rivals) Flies(id, r.Goes.At); g.Brawl.Rivals.Clear();
        if (me.Reborn is { } born) g.At = born;
        // Going away while they lie there is no way out: they stay where they fell, robbed and open to whoever stands over them.
        else if (_o.DeathIsFinal && lay) me.ComeRound();
        else if (me.Health <= 0) g.At = Clear(Realm.PlaceAt(g.At, 1e9)!.Centre);
    }
    void Move(Guest g, Point to) { if (Map.Distance(to, g.At) > 8) NewFace(g); g.At = to; g.Trod = null; g.Up = 0; g.Leave = 4; g.Puts++; g.Stepped = 0; var w = new NetDataWriter(); w.Put((byte)Tells.Put); w.Put(g.Puts); w.Put((float)to.X); w.Put((float)to.Y); Send(g, w); }
    void Tell(Guest g, Blow what) { var w = new NetDataWriter(); w.Put((byte)Tells.Blow); w.Put((byte)what); Send(g, w); }

    /// <summary>Somebody of the land falls here and now. They lie as they fell for the rest of this hour, and the next if they are dead.</summary>
    void Dies(int id, Point at, double facing, bool dead)
    {
        var floor = Upright(id) is { } up ? new List<Nook> { up } : null; _warriors.RemoveAll(w => w.Id == id); Lay(_now, (float)_part); if (dead && _hasReady) Lay(_ready, 0);
        void Lay(Frame f, float falls)
        {
            for (int i = 0; i < f.Count; i++) if (f.Walkers[i].Id == id) { ref var w = ref f.Walkers[i]; w = new Walker { Id = id, Look = w.Look, Job = w.Job, Hooded = w.Hooded, From = at, To = at, Facing = (float)facing, FallsAt = falls, Size = w.Size, Nooks = floor }; }
        }
    }

    // ---- who comes, who helps, who has had enough ----

    void Notice(Guest g)
    {
        var b = g.Brawl; if (b.Rooted(_time) || g.Up >= OutOfReach) return;
        foreach (var (id, at, facing) in _warriors)
        {
            if (b.Fray.Find(id) is { } known) { known.Home = at; continue; }
            double far = Map.Distance(at, g.At); foreach (var a in b.Fray.Allies) if (a.Stands) far = Math.Min(far, Map.Distance(at, a.At)); if (far > Combat.Notice || _guests.Values.Any(o => o.Brawl.Fray.Find(id) != null)) continue;
            // It makes up its mind a few times a second, not at every step of the clock.
            if (far < Cornered || _time >= b.NerveAt + 0.35 && Realm.ComesFor(id, 1, _warriors.Count(o => o.Id != id && Map.Distance(o.At, at) < Company), g.Deals.Me, b.Arm, With(g), at)) if (b.Fray.Join(id, at, facing)) { g.Deals.Do("close", _time); }
        }
    }
    /// <summary>Who stands with a player, as far as a troll can tell: those who have come to help, and other players with something in hand.</summary>
    int With(Guest g) => g.Brawl.Escort.Count + g.Brawl.Fray.Allies.Count(a => a.Stands) + _guests.Values.Count(o => o != g && o.Brawl.Arm != Arm.None && !o.Brawl.Rooted(_time) && Map.Distance(o.At, g.At) < Company);

    void Nerves(Guest g)
    {
        var b = g.Brawl; var fray = b.Fray; var me = g.Deals.Me; int trolls = Weigh(fray), foes = fray.Foes.Count(f => f.Doing != FoeDoing.Leaving); if (trolls == 0) return; int folk = With(g); NerveOfBeasts(g);
        foreach (var f in fray.Foes) if (!IsBeast(f.Id) && f.Doing == FoeDoing.Coming && Realm.LosesHeart(f.Id, f.Health / (double)Combat.TrollHealth, Math.Max(0, foes - 1), me, b.Arm, folk, f.Home)) { f.Doing = FoeDoing.Leaving; f.Clock = 0; f.Wary = Combat.LeavesAlone; }
        // Everybody who can see it makes up their own mind: to help, to keep away, or to run. Those in it may think again.
        var beside = fray.Allies.Where(a => a.Stands).Select(a => a.Id).ToList(); var look = new List<(int Id, Point At, double Facing, Look Look, Job Job, double Far)>();
        bool belled = Roused(g.At);     // the bell brings guards from all over the village
        for (int i = 0; i < _now.Count; i++)
        {
            ref readonly var w = ref _now.Walkers[i]; if (w.Look is Look.TrollWarrior or Look.Troll or Look.Carter || w.FallsAt < 2 || !w.At(_part, out var p, out double facing, out _) || Map.Distance(p, g.At) > (belled && w.Job == Job.Guard ? 150 : SeesFight + 10)) continue;
            if (fray.Side(w.Id) is { } known) { known.Home = p; continue; } if (Loose(w.Id) || !Realm.Souls[w.Id].Alive) continue;
            double far = fray.Foes.Min(f => Map.Distance(f.At, p)); if (far < SeesFight || belled && w.Job == Job.Guard) look.Add((w.Id, p, facing, w.Look, w.Job, far));
        }
        int about = look.Count(w => w.Look != Look.Child);
        foreach (var a in fray.Allies) if (a.Stands && Realm.Falter(a.Id, a.Health / 100.0, trolls, beside, about, me, b.Arm, a.At)) { a.Doing = AllyDoing.Running; a.Clock = 0; beside.Remove(a.Id); }
        foreach (var w in look.OrderBy(x => x.Far))
        {
            bool guard = w.Job == Job.Guard, comes = beside.Count < trolls * PeopleToATroll && Realm.StandsBy(w.Id, 1, trolls, beside, about - 1, me, b.Arm, w.At); if (!comes && (guard || w.Far > Flees)) continue;
            // What people have to hand is an axe, and they are slower with it than those who fight for a living.
            if (fray.Stand(w.Id, w.At, w.Facing, guard && Realm.Souls[w.Id].Armed ? Arm.SwordAndShield : Arm.Axe, guard ? 1 : 0.6, guard ? 0.8 : 1.4, !comes) == null) continue;
            b.Beside[w.Id] = (w.Look, w.Job); if (!comes) continue; if (beside.Count == 0) g.Deals.Say($"{Realm.Souls[w.Id].Name} comes to your side."); beside.Add(w.Id);
        }
    }
    /// <summary>Whether somebody has already left what the hour had for them.</summary>
    bool Loose(int id) => _guests.Values.Any(o => o.Brawl.Fray.Side(id) != null || o.Brawl.Chasers.ContainsKey(id) || o.Brawl.Rivals.ContainsKey(id) || o.Brawl.Escort.ContainsKey(id)) || _porters.ContainsKey(id) || AtADoor(id) || Leads(id);
    /// <summary>The hour has turned. Whoever the land no longer has, dead or gone, is let go.</summary>
    void Meet(Brawl b)
    {
        if (b.Fray.Foes.Count == 0 && b.Fray.Allies.Count == 0 && b.Chasers.Count == 0 && b.Rivals.Count == 0) return; var here = new HashSet<int>(); for (int i = 0; i < _now.Count; i++) here.Add(_now.Walkers[i].Id);
        b.Fray.Foes.RemoveAll(f => !IsBeast(f.Id) && !here.Contains(f.Id)); b.Fray.Allies.RemoveAll(a => !here.Contains(a.Id)); foreach (int id in b.Chasers.Keys.Where(id => !here.Contains(id)).ToList()) b.Chasers.Remove(id);
        foreach (int id in b.Rivals.Keys.Where(id => !here.Contains(id)).ToList()) b.Rivals.Remove(id);
    }

    // ---- the law ----

    void Sought(Guest g)
    {
        var b = g.Brawl; if (b.Rooted(_time)) return;
        foreach (int id in _frames.GuardsWhoKnow(g.Deals.Me, g.At, _part, _now)) if (!Loose(id) && _frames.Where(id, _part, _now) is { } from) { if (b.Chasers.Count == 0) g.Deals.Say("A guard knows you, and is coming."); b.Chasers[id] = new() { At = from.At, Knew = true }; }
    }
    void Chase(Guest g, double delta)
    {
        foreach (var (id, c) in g.Brawl.Chasers.ToArray())
        {
            // A guard who only came to look goes to where the shout was, asks, and goes back to their round. If it is somebody they are looking for, they come for them.
            if (c.Looks)
            {
                if (_time > c.Until) { g.Brawl.Chasers.Remove(id); continue; }
                if (Map.Distance(c.At, g.At) < Justice.GuardKnowsAt && Realm.LookedFor(g.Deals.Me, Realm.Families[Realm.Souls[id].Family].Place)) { c.Looks = false; c.Knew = true; g.Deals.Say("A guard knows you, and is coming."); }
                else { if (Map.Distance(c.At, c.Goal) > 2) Follows(c, c.Goal, GuardPace, delta); else if (!c.Asked) { c.Asked = true; Says(id, c.At, "What's going on here?", 1); } Stays(id, c.At, c.Facing); continue; }
            }
            // They have paid, or it is settled some other way: whoever only came for that goes back to their round.
            if (c is { Knew: true, Struck: false } && !Realm.LookedFor(g.Deals.Me, Realm.Families[Realm.Souls[id].Family].Place)) { g.Brawl.Chasers.Remove(id); continue; }
            double far = Map.Distance(c.At, g.At); if (far > LosesThem) { g.Brawl.Chasers.Remove(id); if (g.Brawl.Chasers.Count == 0) g.Deals.Say("You have lost them, for now."); continue; }
            if (_time < c.ReelsUntil) { Stays(id, c.At, c.Facing); continue; }
            if (far < Seizes && g.Up < OutOfReach && Between(c.At, g.At)) { Seize(g, id); return; }
            Follows(c, g.At, GuardPace, delta); Stays(id, c.At, c.Facing);
        }
    }
    /// <summary>A step nearer to somebody, straight if nothing is in the way, and by the lanes otherwise.</summary>
    void Follows(Chaser c, Point to, double pace, double delta)
    {
        // They run for as long as anybody can, and then walk until they have their wind again.
        if (!c.Wind.Runs(pace > Map.WalksASecond * 1.2, delta)) pace = Math.Min(pace, Map.WalksASecond); pace *= Realm.Tread.Quickens(c.At);
        if (_time >= c.Looked + 1) { c.Looked = _time; c.Round = (Open(c.At, to) ? Realm.Skirt(new() { c.At, to }) : Realm.Skirt(Realm.Way(c.At, to))).Skip(1).ToList(); }
        while (c.Round.Count > 0 && Map.Distance(c.Round[0], c.At) < 0.5) c.Round.RemoveAt(0);
        var goal = c.Round.Count > 0 ? c.Round[0] : to; double d = Map.Distance(c.At, goal); if (d < 0.01) return; c.Facing = Math.Atan2(goal.Y - c.At.Y, goal.X - c.At.X); c.At = Map.Between(c.At, goal, Math.Min(1, pace * delta / d));
    }
    /// <summary>Where a place has a jail, a player is held behind its bars like anybody. Where it has none they stand in the stocks on the square.</summary>
    void Gaoled(Guest g, Settlement place)
    {
        var b = g.Brawl; var (at, inside, faces) = BarsOf(g, place); b.Led = null; Move(g, at); g.Facing = (float)faces; b.Cell = inside ? place : null; b.Roped = inside; Tell(g, Blow.Held); if (inside) Tell(g, Blow.Roped);
    }
    void Seize(Guest g, int guard)
    {
        var place = Realm.Places[Realm.Families[Realm.Souls[guard].Family].Place]; long paid; int days; if (g.Brawl.Chasers.TryGetValue(guard, out var by) && by.Struck) (_, paid, days) = Realm.HandedOver(g.Deals.Me, guard); else (paid, days) = Realm.Arrest(g.Deals.Me, place.Id); Answers(g); g.Brawl.Chasers.Clear(); g.Deals.Stop(); g.Deals.Do("close", _time); g.Brawl.Fray.Break(); if (g.Deals.Me.Riding) Realm.Mount(g.Deals.Me, false);
        if (days > 0) { g.Deals.Say($"The guards of {place.Name} have you. {Answered(paid, days)}"); LedOff(g, place, guard, days * Duel.StocksADay); return; }
        g.Deals.Say($"The guards of {place.Name} have you. {Answered(paid, days)}");
    }
}
