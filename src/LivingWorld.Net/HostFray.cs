using LiteNetLib;
using LiteNetLib.Utils;
using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>What a body is seen to be doing.</summary>
public enum Act : byte { None, Go, Run, Strike, Reel, Guard, Down }
/// <summary>One of the land's own people or trolls who has left what the hour had for them: to fight, to help, to run, or to seize somebody.</summary>
public readonly record struct Mover(int Id, Look Look, Job Job, Arm Arm, float X, float Y, float Facing, Act Act, float Through);
/// <summary>What has just happened to a player's own body.</summary>
public enum Blow : byte { Struck, Caught, Down, Held, Freed }

/// <summary>The numbers for players against each other. Weapons have the same reach, arc and pace as against trolls.</summary>
public static class Duel
{
    /// <summary>The share of a weapon's harm that a person takes from it: a fight lasts long enough to turn, and to leave.</summary>
    public const double PersonTakes = 0.6;
    /// <summary>Only a heavy blow, one that would stop a troll's club, stops a person's swing. Seconds before they can strike again, and after being laid flat by a maul.</summary>
    public const double Shaken = 0.4, Flat = 1;
    /// <summary>Seconds they lie there, for how long whoever struck first is known to have begun it, and for how long after a blow leaving the land is no way out.</summary>
    public const double Dark = 3.2, Began = 120, Fresh = 10;
    /// <summary>Real seconds in the stocks for each day of gaol: nobody sits in front of a black screen for hours.</summary>
    public const double StocksADay = 30;
}

// Blows. Every one is decided here, from where the server has everybody: a player's game only says "I strike, that way".
public sealed partial class Host
{
    /// <summary>A guard of the land who is after a player.</summary>
    sealed class Chaser { public Point At; public double Facing; public List<Point> Round = new(); public double Looked = -9; }
    sealed class Brawl
    {
        public required Fray Fray; public Arm Arm; public bool Guards; public double DownAt = -1, ShakenUntil, HeldUntil, NerveAt, HitAt = -9, HitByAt; public Guest? HitBy; public int DownBy = -1; public int Hour = -1; public bool Spoilt;
        public readonly Dictionary<int, Chaser> Chasers = new(); public readonly Dictionary<int, (Look Look, Job Job)> Beside = new();
        public bool Rooted(double now) => DownAt >= 0 || now < HeldUntil;
    }
    /// <summary>A troll this near has no choice but to fight; people this near count as company; from this far they see a fight; from this near those who will not fight run.</summary>
    const double Cornered = 3.4, Company = 14, SeesFight = 24, Flees = 9, OutOfReach = 1.5;
    /// <summary>As the game has it: slower than somebody running, so that a guard can be outrun.</summary>
    const double GuardPace = 5.6, LosesThem = 45, Seizes = 1.5; const int PeopleToATroll = 3;
    /// <summary>Whoever is killed among houses comes round at least this far off, and not at the feet of whoever did it.</summary>
    const double Aside = 120;

    readonly List<(int Id, Point At, double Facing)> _warriors = new(); readonly Dictionary<(Settler By, Settler To), double> _began = new();
    double _owed, _aboutAt, _chaseAt, _moversAt; int _spillDay = -1; bool _movers;

    static double Turn(double from, double to) { double d = (to - from) % (2 * Math.PI); return d > Math.PI ? d - 2 * Math.PI : d < -Math.PI ? d + 2 * Math.PI : d; }
    static bool Ahead(Point from, double toward, Point to, double reach, double arc) { double d = Map.Distance(from, to); return d <= reach && (d < 0.5 || Math.Abs(Turn(toward, Math.Atan2(to.Y - from.Y, to.X - from.X))) <= arc); }

    // ---- what stands in the way ----

    /// <summary>Whether a spot is inside a building of the land's own people, as they know it when they look for a way round. What players build is known wall by wall.</summary>
    bool Solid(Point p) { foreach (var s in Realm.Places) if (Math.Abs(s.Centre.X - p.X) < 700 && Math.Abs(s.Centre.Y - p.Y) < 700 && s.Streets.Knows(p) && !s.Streets.Open(p)) return Realm.BuiltBy(p) == null; return false; }
    /// <summary>Metres of building between two spots.</summary>
    double Through(Point a, Point b) { double d = Map.Distance(a, b); int n = Math.Max(1, (int)Math.Ceiling(d / 0.25)), hit = 0; for (int i = 0; i <= n; i++) if (Solid(Map.Between(a, b, i / (double)n))) hit++; return d * hit / (n + 1); }
    /// <summary>A troll or a club gets no farther into a house than its doorway.</summary>
    bool Open(Point a, Point b) => Open(a, b, 0);
    bool Open(Point a, Point b, double up) => !_yards.Between(a, b, up, true) && Through(a, b) < 0.9;
    /// <summary>Between two people: not through a house. Two who are in the same one can get at each other.</summary>
    bool Between(Point a, Point b, double up = 0) => Open(a, b, up) || Solid(a) && Solid(b) && Map.Distance(a, b) < 4 && !_yards.Between(a, b, up, true);

    // ---- what a player asks ----

    void Strike(Guest g, float toward)
    {
        var b = g.Brawl; if (!float.IsFinite(toward) || b.Rooted(_time) || _time < b.ShakenUntil || b.Fray.Swinging) return; g.Blow = toward;
    }
    /// <summary>The next thing they have to fight with, and after the last, nothing.</summary>
    void NextArm(Guest g)
    {
        var b = g.Brawl; if (b.Rooted(_time) || b.Fray.Swinging) return; int n = (int)b.Arm; do n = (n + 1) % Combat.Weapons.Length; while (!g.Deals.Me.Owns((Arm)n));
        b.Arm = (Arm)n; g.Deals.Say(b.Arm == Arm.None ? "Your hands are empty." : $"You take {Combat.Of(b.Arm).Name}. What it brings: {Combat.Of(b.Arm).Brings}.");
    }

    // ---- the fight ----

    /// <summary>Carries every fight on. The gate is held.</summary>
    void Fights(double delta)
    {
        if (_time >= _aboutAt + 0.1)
        {
            _aboutAt = _time; _warriors.Clear();
            for (int i = 0; i < _now.Count; i++) { ref readonly var w = ref _now.Walkers[i]; if (w.Look != Look.TrollWarrior || _part >= w.FallsAt || !w.At(_part, out var p, out double f, out _)) continue; foreach (var g in _guests.Values) if (Map.Distance(p, g.At) < 60) { _warriors.Add((w.Id, p, f)); break; } }
        }
        if (_spillDay != Realm.Day) { if (_spillDay >= 0) Realm.FindSpills(); _spillDay = Realm.Day; }
        int hour = _now.Day * 24 + _now.Hour;
        foreach (var g in _guests.Values)
        {
            var b = g.Brawl; var me = g.Deals.Me; if (b.Hour != hour) { if (b.Hour >= 0) { me.Rest(Math.Max(1, hour - b.Hour)); Meet(b); } b.Hour = hour; }
            if (!me.Owns(b.Arm)) b.Arm = Arm.None;
            if (b.HeldUntil > 0 && _time >= b.HeldUntil) { b.HeldUntil = 0; Tell(g, Blow.Freed); g.Deals.Say("They let you out of the stocks."); }
            if (b.DownAt >= 0) { if (_time >= b.DownAt + Duel.Dark) Rise(g); }
            else if (g.Blow is { } toward) { g.Blow = null; if (_time >= b.HeldUntil && b.Fray.Strike(b.Arm, toward)) { if (me.Riding) Realm.Mount(me, false); g.Deals.Stop(); g.Facing = toward; b.Spoilt = false; g.Leave = Math.Min(g.Leave, 1.5); } }
            Notice(g);
            if (b.Fray.Foes.Count == 0 && b.Fray.Allies.Count == 0 && !b.Fray.Swinging) continue;
            if (_time >= b.NerveAt + 0.4) { b.NerveAt = _time; Nerves(g); }
            // Blows on others are dealt after this one's list has been read, since they may write on it.
            Weapon? missed = null; double way = 0;
            foreach (var n in b.Fray.Step(delta, g.At, g.Facing, Shielded(g), g.Up < OutOfReach && _time >= b.HeldUntil, Open).ToArray())
                switch (n.What)
                {
                    case FrayNews.Swished when n.By < 0: missed = b.Fray.SwungWith; way = b.Fray.SwungToward; break;
                    case FrayNews.FoeKilled when n.By >= 0: Dies(n.Foe, n.At, n.Facing, true); Realm.SlainBy(n.By, n.Foe, me); g.Deals.Say($"{Realm.Souls[n.By].Name} brings the troll down."); break;
                    case FrayNews.FoeKilled: Slain(g, n.Foe, n.At, n.Facing); break;
                    case FrayNews.AllyDown: bool dies = Realm.Struck(n.By, me); b.Beside.Remove(n.By); Dies(n.By, n.At, n.Facing, dies); g.Deals.Say($"{Realm.Souls[n.By].Name} is struck down."); break;
                    case FrayNews.AllyLeft: b.Beside.Remove(n.By); break;
                    case FrayNews.Struck: b.HitAt = _time; Tell(g, Blow.Struck); g.Deals.Stop(); break;
                    case FrayNews.Guarded: Tell(g, Blow.Caught); break;
                    case FrayNews.StruckDown: Down(g, null, n.Foe); break;
                }
            if (missed is { } with && !b.Spoilt) Reaches(g, with, way);
        }
        if (_time >= _chaseAt + 0.5) { _chaseAt = _time; foreach (var g in _guests.Values) Sought(g); }
        foreach (var g in _guests.Values) if (g.Brawl.Chasers.Count > 0) Chase(g, delta);
    }
    bool Shielded(Guest g) => g.Brawl.Guards && g.Brawl.Arm == Arm.SwordAndShield && !g.Deals.Me.Riding && !g.Brawl.Rooted(_time) && !g.Brawl.Fray.Swinging;

    /// <summary>The blow met none of their own trolls. It may meet another player, or a troll that is after somebody else.</summary>
    void Reaches(Guest g, Weapon with, double toward)
    {
        double least = double.MaxValue; Guest? hit = null; int troll = -1;
        foreach (var o in _guests.Values)
        {
            if (o == g) continue; double d = Map.Distance(o.At, g.At);
            if (o.Brawl.DownAt < 0 && d < least && Math.Abs(o.Up - g.Up) < OutOfReach && Ahead(g.At, toward, o.At, with.Reach, Combat.StrikeArc) && Between(g.At, o.At, Math.Min(g.Up, o.Up))) { least = d; hit = o; troll = -1; }
            foreach (var f in o.Brawl.Fray.Foes) if (Map.Distance(f.At, g.At) is var e && e < least && g.Up < OutOfReach && Ahead(g.At, toward, f.At, with.Reach, Combat.StrikeArc) && Open(g.At, f.At)) { least = e; hit = o; troll = f.Id; }
        }
        if (hit == null) return;
        if (troll >= 0) { if (hit.Brawl.Fray.Meddle(troll, with, -1) is { What: FrayNews.FoeKilled } n) Slain(g, n.Foe, n.At, n.Facing); return; }
        var v = hit.Brawl; bool caught = Shielded(hit) && Math.Abs(Turn(hit.Facing, Math.Atan2(g.At.Y - hit.At.Y, g.At.X - hit.At.X))) <= Combat.ShieldArc;
        int harm = Math.Max(1, (int)Math.Round(with.Harm * Duel.PersonTakes * (caught ? Combat.ShieldLets : 1))); var me = g.Deals.Me; var them = hit.Deals.Me;
        if (!Recently(them, me)) _began[(me, them)] = _time;
        Realm.Hurt(them, harm); v.HitBy = g; v.HitByAt = _time; hit.Deals.Stop(); Tell(hit, caught ? Blow.Caught : Blow.Struck);
        if (!caught) v.HitAt = _time;
        if (!caught && (with.Fells || with.Breaks)) { v.ShakenUntil = _time + (with.Fells ? Duel.Flat : Duel.Shaken); v.Spoilt = v.Fray.Swinging; }
        if (them.Health <= 0) Down(hit, g, -1);
    }
    bool Recently(Settler by, Settler to) => _began.TryGetValue((by, to), out double at) && _time - at < Duel.Began;

    void Slain(Guest g, int troll, Point at, double facing) { Dies(troll, at, facing, true); long had = Realm.Slay(g.Deals.Me, troll); g.Deals.Say(had > 0 ? $"The troll is down. It had {had:N0} coins on it." : "The troll is down."); }

    void Down(Guest g, Guest? by, int troll)
    {
        var b = g.Brawl; var me = g.Deals.Me; b.DownAt = _time; b.DownBy = troll; b.Fray.Break(); b.Chasers.Clear(); g.Blow = null; g.Deals.Stop(); g.Deals.Do("close", _time); if (me.Riding) Realm.Mount(me, false); Tell(g, Blow.Down);
        if (by == null) { g.Deals.Say("You are struck down."); return; }
        bool fair = Recently(me, by.Deals.Me); Realm.Fall(me, g.At, _o.Falls, fair); g.Deals.Say("You are killed.");
        by.Deals.Say(fair ? "They are dead. They began it, and nobody can hold it against you." : "They are dead. " + Realm.Wronged(CrimeKind.Killing, by.Deals.Me, me, g.At, 0, by.Deals.Saw()).Say); _began.Remove((me, by.Deals.Me)); _began.Remove((by.Deals.Me, me));
    }
    /// <summary>They come round where the nearest people live, badly hurt, and with whatever they were left.</summary>
    void Rise(Guest g)
    {
        var b = g.Brawl; var me = g.Deals.Me; var place = Realm.PlaceAt(g.At, 1e9)!; string lost = _o.Falls == Falls.Nothing ? "" : _o.Falls == Falls.Goods ? "Your coins and goods lie where you fell. " : "All you had on you lies where you fell. ";
        if (b.DownBy >= 0) { var (where, coins, food) = Realm.Beaten(me, b.DownBy, g.At); place = where; lost = coins > 0 && food > 0 ? $"The trolls took {coins:N0} coins and your food. " : coins > 0 ? $"The trolls took {coins:N0} coins. " : food > 0 ? "The trolls took your food. " : ""; } else me.ComeRound();
        b.DownAt = -1; b.HitBy = null; b.Fray.Foes.Clear(); b.Fray.Allies.Clear(); b.Beside.Clear(); var spot = place.Centre; if (Map.Distance(spot, g.At) < Aside) { double way = 2 * Math.PI * _dice.NextDouble(); spot = Enumerable.Range(0, 16).Select(i => new Point(g.At.X + Aside * Math.Cos(way + i * Math.PI / 8), g.At.Y + Aside * Math.Sin(way + i * Math.PI / 8))).Where(p => !Realm.Land.Wet(p) && !Solid(p)).DefaultIfEmpty(spot).First(); }
        Move(g, Clear(spot)); g.Deals.Say($"You come round in {place.Name}, where they carried you. {lost}Time mends a wound, and herbs help.");
    }
    /// <summary>Nobody saves what they carry by pulling the plug: whoever goes with a blow from another player still fresh on them is killed by it.</summary>
    void Quits(Guest g)
    {
        var me = g.Deals.Me; var by = g.Brawl.HitBy;
        if (by != null && g.Brawl.DownAt < 0 && _time - g.Brawl.HitByAt < Duel.Fresh) { Realm.Hurt(me, 1000); Down(g, by, -1); }
        if (me.Health <= 0) g.At = Clear(Realm.PlaceAt(g.At, 1e9)!.Centre);
    }
    void Move(Guest g, Point to) { g.At = to; g.Up = 0; g.Leave = 4; g.Puts++; var w = new NetDataWriter(); w.Put((byte)Tells.Put); w.Put(g.Puts); w.Put((float)to.X); w.Put((float)to.Y); Send(g, w); }
    void Tell(Guest g, Blow what) { var w = new NetDataWriter(); w.Put((byte)Tells.Blow); w.Put((byte)what); Send(g, w); }

    /// <summary>Somebody of the land falls here and now. They lie as they fell for the rest of this hour, and the next if they are dead, and everybody within sight is told.</summary>
    void Dies(int id, Point at, double facing, bool dead)
    {
        _warriors.RemoveAll(w => w.Id == id); Lay(_now, (float)_part); if (dead && _hasReady) Lay(_ready, 0); foreach (var g in _guests.Values) { TellOfPeople(g, _now, _part); if (_hasReady) TellOfPeople(g, _ready, 0); }
        void Lay(Frame f, float falls)
        {
            for (int i = 0; i < f.Count; i++) if (f.Walkers[i].Id == id) { ref var w = ref f.Walkers[i]; w = new Walker { Id = id, Look = w.Look, Job = w.Job, From = at, To = at, Facing = (float)facing, FallsAt = falls }; }
            foreach (var g in _guests.Values) if (g.Told.TryGetValue(Protocol.HourOf(f), out var told)) told.Remove(id);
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
            if (far < Cornered || _time >= b.NerveAt + 0.35 && Realm.ComesFor(id, 1, _warriors.Count(o => o.Id != id && Map.Distance(o.At, at) < Company), g.Deals.Me, b.Arm, Folk(g), at)) if (b.Fray.Join(id, at, facing)) { g.Deals.Do("close", _time); }
        }
    }
    /// <summary>Who stands with a player, as far as a troll can tell: those who have come to help, and other players with something in hand.</summary>
    int Folk(Guest g) => g.Brawl.Fray.Allies.Count(a => a.Stands) + _guests.Values.Count(o => o != g && o.Brawl.Arm != Arm.None && !o.Brawl.Rooted(_time) && Map.Distance(o.At, g.At) < Company);

    void Nerves(Guest g)
    {
        var b = g.Brawl; var fray = b.Fray; var me = g.Deals.Me; int trolls = fray.Foes.Count(f => f.Doing != FoeDoing.Leaving); if (trolls == 0) return; int folk = Folk(g);
        foreach (var f in fray.Foes) if (f.Doing == FoeDoing.Coming && Realm.LosesHeart(f.Id, f.Health / (double)Combat.TrollHealth, Math.Max(0, trolls - 1), me, b.Arm, folk, f.Home)) { f.Doing = FoeDoing.Leaving; f.Clock = 0; f.Wary = Combat.LeavesAlone; }
        // Everybody who can see it makes up their own mind: to help, to keep away, or to run. Those in it may think again.
        var beside = fray.Allies.Where(a => a.Stands).Select(a => a.Id).ToList(); var look = new List<(int Id, Point At, double Facing, Look Look, Job Job, double Far)>();
        for (int i = 0; i < _now.Count; i++)
        {
            ref readonly var w = ref _now.Walkers[i]; if (w.Look is Look.TrollWarrior or Look.Troll or Look.Carter || w.FallsAt < 2 || !w.At(_part, out var p, out double facing, out _) || Map.Distance(p, g.At) > SeesFight + 10) continue;
            if (fray.Side(w.Id) is { } known) { known.Home = p; continue; } if (Loose(w.Id) || !Realm.Souls[w.Id].Alive) continue;
            double far = fray.Foes.Min(f => Map.Distance(f.At, p)); if (far < SeesFight) look.Add((w.Id, p, facing, w.Look, w.Job, far));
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
    bool Loose(int id) => _guests.Values.Any(o => o.Brawl.Fray.Side(id) != null || o.Brawl.Chasers.ContainsKey(id));
    /// <summary>The hour has turned. Whoever the land no longer has, dead or gone, is let go.</summary>
    void Meet(Brawl b)
    {
        if (b.Fray.Foes.Count == 0 && b.Fray.Allies.Count == 0 && b.Chasers.Count == 0) return; var here = new HashSet<int>(); for (int i = 0; i < _now.Count; i++) here.Add(_now.Walkers[i].Id);
        b.Fray.Foes.RemoveAll(f => !here.Contains(f.Id)); b.Fray.Allies.RemoveAll(a => !here.Contains(a.Id)); foreach (int id in b.Chasers.Keys.Where(id => !here.Contains(id)).ToList()) b.Chasers.Remove(id);
    }

    // ---- the law ----

    void Sought(Guest g)
    {
        var b = g.Brawl; if (b.Rooted(_time)) return;
        foreach (int id in _frames.GuardsWhoKnow(g.Deals.Me, g.At, _part, _now)) if (!Loose(id) && _frames.Where(id, _part, _now) is { } from) { if (b.Chasers.Count == 0) g.Deals.Say("A guard knows you, and is coming."); b.Chasers[id] = new() { At = from.At }; }
    }
    void Chase(Guest g, double delta)
    {
        foreach (var (id, c) in g.Brawl.Chasers.ToArray())
        {
            double far = Map.Distance(c.At, g.At); if (far > LosesThem) { g.Brawl.Chasers.Remove(id); if (g.Brawl.Chasers.Count == 0) g.Deals.Say("You have lost them, for now."); continue; }
            if (far < Seizes && g.Up < OutOfReach && Between(c.At, g.At)) { Seize(g, id); return; }
            if (_time >= c.Looked + 1) { c.Looked = _time; c.Round = Open(c.At, g.At) ? new() : Realm.Way(c.At, g.At).Skip(1).ToList(); }
            while (c.Round.Count > 0 && Map.Distance(c.Round[0], c.At) < 0.5) c.Round.RemoveAt(0);
            var goal = c.Round.Count > 0 ? c.Round[0] : g.At; double d = Map.Distance(c.At, goal); if (d < 0.01) continue; c.Facing = Math.Atan2(goal.Y - c.At.Y, goal.X - c.At.X); c.At = Map.Between(c.At, goal, Math.Min(1, GuardPace * delta / d));
        }
    }
    void Seize(Guest g, int guard)
    {
        var place = Realm.Places[Realm.Families[Realm.Souls[guard].Family].Place]; var (paid, days) = Realm.Arrest(g.Deals.Me, place.Id); g.Brawl.Chasers.Clear(); g.Deals.Stop(); g.Deals.Do("close", _time); g.Brawl.Fray.Break(); if (g.Deals.Me.Riding) Realm.Mount(g.Deals.Me, false);
        if (days > 0) { g.Brawl.HeldUntil = _time + days * Duel.StocksADay; Move(g, Clear(place.Centre)); Tell(g, Blow.Held); }
        g.Deals.Say($"The guards of {place.Name} have you. {(paid > 0 ? $"You pay {paid:N0} coins. " : "")}{(days > 0 ? $"For the rest you stand in the stocks: {days * Duel.StocksADay:0} seconds." : "That is the end of it.")}");
    }

    // ---- what is seen of it ----

    Act ActOf(Guest g, out float through)
    {
        var b = g.Brawl; through = 0; if (b.DownAt >= 0) { through = (float)(_time - b.DownAt); return Act.Down; } if (b.Fray.Swinging) { through = (float)b.Fray.SwingPart; return Act.Strike; }
        if (_time < b.HitAt + 0.35) { through = (float)(_time - b.HitAt); return Act.Reel; } return Shielded(g) ? Act.Guard : Act.None;
    }
    /// <summary>Ten times a second, to each player: those of the land who are loose within sight, the nearest forty.</summary>
    void SendMovers()
    {
        if (_time < _moversAt + 0.1) return; _moversAt = _time; var all = new List<Mover>();
        foreach (var g in _guests.Values)
        {
            var b = g.Brawl;
            foreach (var f in b.Fray.Foes) { var (act, k) = f.Doing switch { FoeDoing.Swinging => (Act.Strike, f.Clock / Combat.TrollSwing), FoeDoing.Reeling => (Act.Reel, f.Clock), FoeDoing.Down => (Act.Down, f.Clock / Combat.TrollDown), FoeDoing.Resting => (Act.None, 0), _ => (Act.Go, 0) }; all.Add(new(f.Id, Look.TrollWarrior, Job.Warrior, Arm.None, (float)f.At.X, (float)f.At.Y, (float)f.Facing, act, (float)k)); }
            foreach (var a in b.Fray.Allies) { var (look, job) = b.Beside.GetValueOrDefault(a.Id); var (act, k) = a.Doing switch { AllyDoing.Swinging => (Act.Strike, a.Clock / Combat.Of(a.Arm).Seconds), AllyDoing.Reeling => (Act.Reel, a.Clock), AllyDoing.Resting => (Act.None, 0), AllyDoing.Leaving => (Act.Go, 0), _ => (Act.Run, 0) }; all.Add(new(a.Id, look, job, a.Doing is AllyDoing.Running or AllyDoing.Leaving ? Arm.None : a.Arm, (float)a.At.X, (float)a.At.Y, (float)a.Facing, act, (float)k)); }
            foreach (var (id, c) in b.Chasers) all.Add(new(id, Look.Guard, Job.Guard, Arm.SwordAndShield, (float)c.At.X, (float)c.At.Y, (float)c.Facing, Act.Run, 0));
        }
        if (all.Count == 0 && !_movers) return; _movers = all.Count > 0;
        foreach (var g in _guests.Values)
        {
            var near = all.Where(m => Map.Distance(new(m.X, m.Y), g.At) <= Protocol.SeesPlayers).OrderBy(m => Map.Distance(new(m.X, m.Y), g.At)).Take(40).ToList(); if (near.Count == 0 && !g.SawMovers) continue; g.SawMovers = near.Count > 0;
            // The word that nobody is loose any more must arrive; what moves is said again a moment later.
            var w = new NetDataWriter(); w.Put((byte)Tells.Movers); w.Put(++g.MoversSaid); w.Put((byte)near.Count); foreach (var m in near) { w.Put(m.Id); w.Put((byte)m.Look); w.Put((byte)m.Job); w.Put((byte)m.Arm); w.Put(m.X); w.Put(m.Y); w.Put(m.Facing); w.Put((byte)m.Act); w.Put(m.Through); }
            Send(g, w, near.Count == 0 ? DeliveryMethod.ReliableOrdered : DeliveryMethod.Unreliable);
        }
    }
}
