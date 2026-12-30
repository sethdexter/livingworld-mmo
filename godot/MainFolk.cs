using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace LivingWorld.View;

// The player on foot in the wider land. They trade with the families they meet, take on what somebody needs done, keep a
// stall, fell trees, and rob and kill if they are that sort, with whatever comes of being seen at it. All the rules are in
// the simulation library (RealmPlayer, RealmFrames); this part finds what is at hand, asks them, and fills the page.
public partial class RealmMain
{
    Player _me = null!;
    /// <summary>Who the player is in the simulation. They come into the land the first time they set foot in it.</summary>
    Settler? _self;
    bool _afoot;
    int _paceAbove = 1;
    string _page = "", _prompt = "";
    double _lookedAt, _pagedAt, _guardsAt;
    /// <summary>People the frame has who must not be drawn as it has them: the freshly dead, and guards who have left their round to give chase.</summary>
    readonly HashSet<int> _unseen = new(), _dead = new();
    readonly List<Crowd.Extra> _others = new();

    const float PersonReach = 3, StallReach = 4.5f, DoorReach = 3.5f, WellReach = 8;
    const long NewcomersCoins = 500;
    const float GuardSpeed = 3.1f, LosesThemAt = 45, CatchesAt = 1.5f;

    /// <summary>What F would do here.</summary>
    enum Hand { Nothing, Job, Person, Stall, Door, Board, Tree, Water, Ground, Herd, Shop, Site, Bed, Store, Beasts }
    Hand _hand;
    int _handId;
    Undertaking? _handJob, _heading;

    Point MyPoint => new(_me.Feet.X, -_me.Feet.Z);
    double Part => Math.Min(_hourPart, 1);

    void BeginFolk(string[] args)
    {
        AddChild(_me = new Player { Name = "Player", Visible = false }); BeginFeel(args);
        _me.Ladders = _houses.Ladders = new Ladders();
        for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "--folk-shots" && !_opened) { _shots = args[i + 1]; Callable.From(() => RunFolkShots(_shots)).CallDeferred(); }      // once everything else is set up
    }

    /// <summary>Runs something with the simulation held still. False if it is busy and the caller would not wait.</summary>
    bool Ask(Action what, bool wait)
    {
        if (_skip != null || !Monitor.TryEnter(_gate, wait ? Timeout.Infinite : 0)) return false;
        try { what(); return true; }
        finally { Monitor.Exit(_gate); }
    }

    // ---- going on foot ----

    void Walk(bool on)
    {
        if (on == _afoot) return; if (_self is { } who) who.Lodges = !on;
        if (on)
        {
            if (_skip != null) return;
            // From high above, "here" is the nearest place. Closer in, it is where the view is looking.
            var look = new Point(_rig.Goal.X, -_rig.Goal.Z);
            if (_rig.Dist > 1200 && _frame.Places.Length > 0) look = _frame.Places.OrderBy(p => Map.Distance(p.Centre, look)).First().Centre;
            if (_self == null || Map.Distance(look, MyPoint) > 60) { if (Clear(look) is not { } spot) { _hud.Flash("There is nowhere to stand there."); return; } _me.Teleport(Main.V(spot)); }
            if (_self == null)
            {
                Ask(() => _self = _realm.Settle(NewcomersCoins), wait: true);
                _hud.Flash("You have come into the land with 500 coins. F does what is nearest, J shows your things and jobs, Tab goes back up.");
            }
            Follow(-1);
            _paceAbove = _speed; _speed = 0; _running = false;
            _rig.Tactical = false;
            _houses.SetPlayer(_me.Feet); _houses.MakeSolid();
            _rig.Fly(_me.Feet + new Vector3(0, 1.1f, 0), 30);
        }
        else
        {
            if (_speed == 0) _speed = _paceAbove;
            if (_downFor >= 0) ComeRound(); EndFray(); ClosePage(); StopFelling(); _chase.Clear(); _me.Goal = null;
            _hud.SetPrompt(null); _hud.SetPurse(null); _hud.SetWay(null);
            _houses.SetPlayer(null);
            _rig.Fly(new Vector3(_me.Feet.X, 0, _me.Feet.Z), 150);
        }
        _afoot = on; _rig.OnFoot = on; _me.Visible = on;
        _hud.SetAfoot(on); _hud.SetButtons(_speed, _paused, _running);
    }

    /// <summary>The nearest spot out of doors and out of the water, or null.</summary>
    Point? Clear(Point p)
    {
        for (int i = 0; i < 160; i++)
        {
            double r = 0.7 * Math.Sqrt(i) * 1.6, a = i * 2.4;
            var q = new Point(p.X + r * Math.Cos(a), p.Y + r * Math.Sin(a));
            if (!Deep(q) && !_frame.Homes.Any(h => Map.Distance(h.Place.At, q) < 9) && !_frame.Works.Any(w => Map.Distance(w.Place.At, q) < (w.Plan == "well" ? 3 : 11)) && !_frame.Counters.Any(c => Map.Distance(c.At, q) < 2.1)) return q;
        }
        return null;
    }

    /// <summary>Water too deep to wade, unless there is a bridge over it here. A brook can be waded.</summary>
    bool Deep(Point p) => _realm.Land.KindAt(p) is Terrain.Sea or Terrain.River && !_frame.Crossings.Any(c => FromLine(p, c.A, c.B) < 2.4);
    static double FromLine(Point p, Point a, Point b)
    {
        double x = b.X - a.X, y = b.Y - a.Y, t = Math.Clamp(((p.X - a.X) * x + (p.Y - a.Y) * y) / Math.Max(1e-6, x * x + y * y), -0.05, 1.05);
        return Map.Distance(p, new Point(a.X + x * t, a.Y + y * t));
    }

    Vector3 Wish()
    {
        return Keys.Wish(_rig.Yaw, Keys.Lean(), ref _runOn);
    }
    /// <summary>Running on down a long road with no key held, and walking after the pointer while the button is held.</summary>
    bool _runOn, _walkHeld;
    /// <summary>Sends the feet to a spot the pointer is on: by the lanes if it is far or behind houses, and round whatever is in the way.</summary>
    void WalkTo(Vector3 spot)
    {
        var to = new Point(spot.X, -spot.Z); var turnings = new List<Vector3>();
        if (Map.Distance(MyPoint, to) > 9 && _me.Feet.Y < 0.3f) { var way = _realm.Way(MyPoint, to); for (int i = 1; i + 1 < way.Count; i++) if (Map.Distance(way[i], MyPoint) > 2.5 && Map.Distance(way[i], to) > 2.5) turnings.Add(Main.V(way[i])); }
        turnings.Add(spot); _me.SendBy(turnings);
    }
    /// <summary>With a weapon out the body is turned to the pointer, whatever way the feet go.</summary>
    float? Aim() => _arm != Arm.None && _page == "" && !_unattended ? Keys.Toward(_rig.Cam, GetViewport().GetMousePosition(), _me.Feet) : null;
    static readonly bool _unattended = OS.GetCmdlineUserArgs().Length > 0 && System.Linq.Enumerable.Any(OS.GetCmdlineUserArgs(), a => a.EndsWith("-shots"));

    /// <summary>Where a click sent the feet to use what is there, and whom it meant if it was on somebody.</summary>
    Vector3? _useThere; int _useWho = -1; float _useFor;
    /// <summary>How near the pointer has to be to somebody to mean them, how near the feet have to come, how long a press is still a click and not walking after the pointer, and when the errand is given up.</summary>
    const float ClickTakes = 1.7f, UseWithin = 2.2f, ATap = 0.35f, UseGivenUp = 40;
    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();
    /// <summary>A click on a person, a door, a stall or anything else with a use walks up to it and uses it, as F would there. Any key, a page or a weapon in hand calls it off.</summary>
    void UseOnArrival(float delta, Vector3 wish)
    {
        if (_useThere is not { } there) return; _useFor += delta;
        if (wish != Vector3.Zero || Rooted || _page != "" || _arm != Arm.None || _useFor > UseGivenUp || _walkHeld && _useFor > ATap) { _useThere = null; return; }
        if (_useWho >= 0)
        {
            int i = _crowd.SeenIds.IndexOf(_useWho); if (i < 0) { _useThere = null; return; } there = _crowd.SeenAt[i];
            if (Flat(there, _me.Feet) > UseWithin - 0.6f && (_me.Goal is not { } goal || Flat(goal, there) > 2.4f)) { WalkTo(there + (_me.Feet - there).Normalized() * 1.1f); _useThere = there; return; }
        }
        if (_me.Goal != null && Flat(there, _me.Feet) > (_useWho >= 0 ? UseWithin - 0.6f : 0.5f)) return;
        _useThere = null; if (Flat(there, _me.Feet) > UseWithin) return;
        Look(); if (_hand != Hand.Nothing && (_useWho < 0 || _hand == Hand.Person && _handId == _useWho)) { _me.Goal = null; Use(); }
    }

    /// <summary>Call every frame, before anyone is drawn.</summary>
    void Afoot(float delta)
    {
        _unseen.Clear(); _others.Clear(); Growing(delta); delta = Felt(delta);
        _dead.RemoveWhere(id => { for (int i = 0; i < _frame.Count; i++) if (_frame.Walkers[i].Id == id) return false; return true; });
        _unseen.UnionWith(_dead); DrawAlong(delta); DrawGear(); DrawChests(); DrawHome(); GoesWith();
        if (!_afoot) return;
        if (Rooted || _page != "") _runOn = false;
        var wish = Rooted ? Vector3.Zero : Wish(); if (Rooted) _me.Goal = null; var before = _me.Feet;
        if (_walkHeld) { if (!Input.IsMouseButtonPressed(MouseButton.Left) || _arm != Arm.None || Rooted || _page != "") _walkHeld = false; else if (Keys.Ground(_rig.Cam, GetViewport().GetMousePosition(), _me.Feet.Y) is { } on && on.DistanceTo(_me.Feet) is > 0.6f and < 400) WalkTo(on); }
        UseOnArrival(delta, wish);
        if (wish != Vector3.Zero || _me.Goal != null) { StopFelling(); StopSeeking(); StopTilling(); }
        InTheSaddle();
        StandInTheWay(); bool springs = Springs(ref wish);
        _me.Step(delta, wish, springs || Keys.Down(Keys.Run) || _runOn, springs ? null : Aim(), springs);
        if (Deep(MyPoint) && !Deep(new Point(before.X, -before.Z))) { _me.GlobalPosition = before; _me.Goal = null; }
        Felling(delta);
        Seeking(delta);
        Tilling(delta);
        Woken();
        Alarmed();
        Chased(delta);
        Wilding(delta);
        Fraying(delta);
        _rig.Goal = _me.Shown + new Vector3(0, 1.1f, 0) + Regards();
        _houses.SetPlayer(_me.Feet);
        if (_time >= _lookedAt + 0.2) { _lookedAt = _time; Look(); }
        if (_page != "" && _time >= _pagedAt + 1) ShowPage(wait: false);
        PointTheWay(); Feel(delta);
    }

    // ---- what is at hand ----

    void Look()
    {
        var at = MyPoint; var feet = _me.Feet;
        Ask(() =>
        {
            _hand = Hand.Nothing; _prompt = "";
            var mine = _realm.Tasks.Where(t => t.Who == _self && t.State == JobState.Open).ToList();
            if (_heading == null || !mine.Contains(_heading)) _heading = mine.FirstOrDefault();
            if (mine.FirstOrDefault(t => Map.Distance(t.Job.At, at) <= HireBoard.Near && Ready(t)) is { } job) { _hand = Hand.Job; _handJob = job; _prompt = "F  " + Doing(job.Job); return; }
            if (LookAtShop(at) || LookAtOwn(at)) return;
            var stall = _frame.Counters.Where(c => Map.Distance(c.At, at) < StallReach).OrderBy(c => Map.Distance(c.At, at)).Cast<Counter?>().FirstOrDefault();
            if (stall is { } s) { _hand = Hand.Stall; _handId = s.Family; _prompt = s.Family < 0 ? "F  see to your stall" : $"F  look over the stall ({Realm.Named(s.Sells)})"; return; }
            // A household's chest, from right beside it: before whoever is in the room, or nobody could look into it with the family at home.
            if (_frames.StoreAt(at) is >= 0 and var kept) { _hand = Hand.Store; _handId = kept; _prompt = $"F  look in the {_realm.NameOf(_realm.Families[kept])} family's chest"; return; }
            float near = PersonReach; int who = -1;
            for (int i = 0; i < _crowd.SeenIds.Count; i++) if (_realm.Souls[_crowd.SeenIds[i]].Clan < 0 && _crowd.SeenAt[i].DistanceTo(feet) is var d && d < near) { near = d; who = _crowd.SeenIds[i]; }
            foreach (var (id, there) in _crowd.Indoors) if (_realm.Souls[id].Clan < 0 && there.DistanceTo(feet) is var d && d < near && _frames.SameRoof(at, new Point(there.X, -there.Z))) { near = d; who = id; }
            if (who >= 0) { _hand = Hand.Person; _handId = who; _prompt = $"F  speak to {_realm.Souls[who].Name}"; return; }
            // Nobody to speak to, but a troll near enough to make out.
            near = TrollSeen; for (int i = 0; i < _crowd.SeenIds.Count; i++) if (_realm.Souls[_crowd.SeenIds[i]].Clan >= 0 && _crowd.SeenAt[i].DistanceTo(feet) is var d && d < near) { near = d; who = _crowd.SeenIds[i]; }
            if (who >= 0) { _hand = Hand.Person; _handId = who; _prompt = $"F  look at {_realm.Souls[who].Name}"; return; }
            for (int i = 0; i < _realm.Houses.Count; i++) if (_realm.Houses[i] is { Household: >= 0, Stage: House.Finished } h && Map.Distance(h.Pitch.Door, at) < DoorReach) { _hand = Hand.Door; _handId = i; _prompt = _self is { Bed: >= 0 } lodger && lodger.Bed == h.Household ? $"F  knock at the {_realm.NameOf(_realm.Families[h.Household])} family's door, where your bed is" : $"F  knock at the {_realm.NameOf(_realm.Families[h.Household])} family's door"; return; }
            // A household with no roof yet and nobody to lodge with is called on at its tent.
            if (_houses.Inside < 0) foreach (var f in _realm.Families) if (f is { Gone: false, Members.Count: > 0 } && !Realm.Roofed(f) && (f.LodgesWith < 0 || _realm.Families[f.LodgesWith].Gone) && Map.Distance(f.Tent.At, at) < DoorReach) { _hand = Hand.Door; _handId = -1 - f.Id; _prompt = $"F  call at the {_realm.NameOf(f)} family's tent"; return; }
            if (_houses.Inside >= 0) return;
            if (_frames.HerdAt(at, 3, _frame) is >= 0 and var beasts) { _hand = Hand.Beasts; _handId = beasts; _prompt = $"F  look over the {_realm.NameOf(_realm.Families[beasts])} family's animals"; return; }
            if (LookAtLand(at)) return;
            if (_realm.ByWater(at)) { _hand = Hand.Water; _prompt = Busy ? "" : "F  fish  ·  C  gather what grows"; return; }
            if (WoodHere(at) >= 12) { _hand = Hand.Tree; _prompt = Busy ? "" : "F  fell a tree  ·  H  hunt  ·  C  gather what grows" + (_self is { } me0 && me0.Has(Ware.Log) > 0 ? "  ·  U  split logs into planks" : ""); }
        }, wait: false);
        _hud.SetPrompt(_prompt == "" ? null : _prompt);
        _me.Hooded = _self is { Hooded: true };
        if (_self is { } me) _hud.SetPurse($"{me.Coins:N0} coins  ·  {me.Weight} of {me.Limit} kg{(me.DaysHungry > 0 ? $"  ·  hungry, {me.DaysHungry} {(me.DaysHungry == 1 ? "day" : "days")}" : "")}{(me.DaysDry > 0 ? me.DaysDry == 1 ? "  ·  thirsty" : $"  ·  parched, {me.DaysDry} days" : "")}{(me.Health < 100 ? $"  ·  {(me.Limps ? "badly hurt" : "hurt")}, {me.Health} of 100" : "")}{(me.Hooded ? "  ·  hood up" : "")}");
    }
    int WoodHere(Point p) => LivingWorld.Sim.Land.At(p) is >= 0 and var c && c < _frame.Trees.Length ? _frame.Trees[c] : 0;

    bool Ready(Undertaking t) => t.Job.Kind switch
    {
        TaskKind.Bring => _self!.Has(t.Job.What) > 0, TaskKind.Tend => _self!.Has(Ware.Herb) > 0,
        TaskKind.Clear => _realm.Clans[t.Job.Target].Lurk == null, _ => true,
    };
    string Doing(RealmJob j) => j.Kind switch
    {
        TaskKind.Bring => $"hand over the {Realm.Named(j.What)}", TaskKind.Build => "put in a day's building", TaskKind.Letter => "deliver the letter",
        TaskKind.Tend => "tend the sick", TaskKind.Field => _realm.FieldWork, TaskKind.Craft => $"work beside the {Callings.Of((Job)j.Target)!.Name}", _ => "say the road is clear",
    };

    void Use()
    {
        Look();
        switch (_hand)
        {
            case Hand.Job:
                JobStep step = default;
                Ask(() => step = _realm.Work(_handJob!, MyPoint), wait: true);
                _hud.Flash(step.Say); break;
            case Hand.Person: Open("person:" + _handId); break;
            case Hand.Store: Open("store:" + _handId); break;
            case Hand.Beasts: Open("beasts:" + _handId); break;
            case Hand.Stall: Open(_handId < 0 ? "stall" : "trade:" + _handId); break;
            case Hand.Door: int family = -1; Ask(() => family = _handId < 0 ? -1 - _handId : _realm.FamilyIn(_handId), wait: true); if (family >= 0) Open("trade:" + family); break;
            case Hand.Board: Open("jobs"); break;
            case Hand.Tree: if (!Busy) SetToTree(); break;
            case Hand.Water: Seek(Wild.Fish); break;
            case Hand.Ground: bool mine = false; Ask(() => mine = _realm.GroundAt(_self!, MyPoint).What == Footing.Yours, wait: true); if (mine) StartTilling(); else Open("land"); break;
            case Hand.Herd: StartTilling(); break;
            case Hand.Shop: StartAtBench(); break;
            case Hand.Site: Raise(); break;
            case Hand.Bed: LiesDown(); break;
        }
    }

    // ---- felling ----

    // How a tree is brought down, stroke by stroke, is in MainFelling.cs.

    // ---- fishing, hunting, gathering ----

    const float SeekSeconds = 7;
    float _seeking; Wild _sought;
    bool Busy => _raising > 0 || _cleaving > 0 || _felling > 0 || _seeking > 0 || _tilling > 0;
    /// <summary>Sets about looking for food. It takes a while, and walking off gives it up.</summary>
    void Seek(Wild what)
    {
        if (Busy || Rooted || _houses.Inside >= 0 || what == Wild.Game && Track()) return;
        _sought = what; _seeking = SeekSeconds; _me.Goal = null; _me.Held = what == Wild.Greens ? Tool.None : Tool.Spear;
        _hud.Flash(what switch { Wild.Fish => "You wait over the water.", Wild.Game => "You go quietly, and look for tracks.", _ => "You look through what grows here." });
    }
    void StopSeeking() { if (_seeking <= 0) return; _seeking = 0; _me.Rest(); _me.Held = ToolOf(_arm); }
    void Seeking(float delta)
    {
        if (_seeking <= 0) return;
        _seeking -= delta; float gone = SeekSeconds - _seeking;
        // Mostly still, with a quick stab now and then; a gatherer bends to it all the while.
        if (_sought == Wild.Greens) _me.Work(Clip.Fork, gone / 1.6f % 1); else if (gone % 3.2f > 2.4f) _me.Work(Clip.Thrust, (gone % 3.2f - 2.4f) / 0.8f % 1); else _me.Rest();
        if (_seeking > 0) return;
        _me.Rest(); _me.Held = ToolOf(_arm); Find found = default; Ask(() => found = _realm.Seek(_self!, _sought, MyPoint), wait: true); _hud.Flash(found.Say);
    }

    int _nightOf = -1; string _innSaid = "";
    /// <summary>How the night was, the morning after.</summary>
    void Woken()
    {
        if (_nightOf == _frame.Day || _self is not { } me) return; bool first = _nightOf < 0; _nightOf = _frame.Day; if (first) return;
        string say = (_realm.HoldingOf(me)?.Word is { Length: > 0 } word ? word + " " : "") + me.Slept switch { Night.Frozen => $"You slept out in the frost, and it has got into your bones. A bed, or {Realm.FireLogs} logs for a fire, would keep it off.", Night.Fire => "A fire kept the frost off you.", Night.Bed when me.SleptUnder >= 0 => me.NightWord, Night.Bed when me.Bed >= 0 => $"You slept in a bed. {me.BedCosts} coins.", Night.Home or Night.Cold => me.NightWord, _ => "" };
        // What a bar or beds of one's own did yesterday, said once: the same words are not said again morning after morning.
        string inn = string.Join(" ", _realm.Hostels.Where(h => h.Keeper == me && h.Word != "" && h.WordOn >= _realm.Day - 1).Select(h => h.Word)); if (inn == _innSaid) inn = ""; else _innSaid = inn;
        say = $"{say} {inn}".Trim(); if (say != "") _hud.Flash(say);
    }

    // ---- the guards ----

    readonly Dictionary<int, Vector3> _chase = new();
    /// <summary>The way round what stands between a guard and the player, for those who cannot run straight at them.</summary>
    readonly Dictionary<int, List<Point>> _round = new();

    static readonly double[] Alongside = { 0, 0.5, -0.5, 1, -1, 1.5, -1.5, 2, -2 };

    /// <summary>Guards who know the player for somebody they want leave their round and run after them.</summary>
    void Chased(float delta)
    {
        if (_time >= _guardsAt + 0.5)
        {
            _guardsAt = _time; var at = MyPoint;
            Ask(() =>
            {
                foreach (int id in _frames.GuardsWhoKnow(_self!, at, Part, _frame))
                    if (!_chase.ContainsKey(id) && _frames.Where(id, Part, _frame) is { } from) { if (_chase.Count == 0) _hud.Flash("A guard knows you, and is coming."); _chase[id] = Main.V(from.At); }
                _round.Clear();
                foreach (var (id, from) in _chase) { var a = new Point(from.X, -from.Z); if (!Free(a, at)) _round[id] = _realm.Way(a, at).Skip(1).ToList(); }
            }, wait: false);
        }
        if (_chase.Count == 0) return;
        foreach (int id in _chase.Keys.ToArray())
        {
            var to = _me.Feet - _chase[id]; to.Y = 0; float far = to.Length();
            if (far > LosesThemAt) { _chase.Remove(id); if (_chase.Count == 0) _hud.Flash("You have lost them, for now."); continue; }
            if (far < CatchesAt && Mathf.Abs(_me.Feet.Y) < 1.5f && Free(new Point(_chase[id].X, -_chase[id].Z), MyPoint)) { Taken(id); return; }
            // Straight at them if nothing stands between, and otherwise by the lanes, like anybody else.
            var on = new Point(_chase[id].X, -_chase[id].Z); var goal = MyPoint; double step = Math.Min(GuardSpeed * delta, far);
            if (_round.TryGetValue(id, out var way) && !Free(on, MyPoint)) { while (way.Count > 0 && Map.Distance(on, way[0]) < 0.6) way.RemoveAt(0); if (way.Count > 0) { goal = way[0]; step = Math.Min(step, Map.Distance(on, goal)); } }
            // Whatever the way says, never through a wall: along it, until there is room.
            double toward = Math.Atan2(goal.Y - on.Y, goal.X - on.X);
            foreach (double turn in Alongside)
            {
                double c = Math.Cos(toward + turn), n = Math.Sin(toward + turn); if (!Free(on, new(on.X + c * (step + 0.4), on.Y + n * (step + 0.4)))) continue;
                to = new Vector3((float)c, 0, (float)-n); _chase[id] += to * (float)step; _trail?.Add(new Point(_chase[id].X, -_chase[id].Z)); break;
            }
            _unseen.Add(id);
            _others.Add(new(id, Sim.Look.Guard, Job.Guard, _chase[id] with { Y = 0.02f }, Mathf.Atan2(-to.Z, to.X), Clip.Run, (float)(_time * GuardSpeed / Crowd.RunStride % 1)));
        }
    }

    /// <summary>Every step of a chase, while the play-through is looking.</summary>
    List<Point>? _trail;

    void Taken(int guard)
    {
        long paid = 0; int days = 0; string where = "";
        Ask(() => { var place = _realm.Places[_realm.Families[_realm.Souls[guard].Family].Place]; where = place.Name; (paid, days) = _realm.Arrest(_self!, place.Id); }, wait: true);
        _chase.Clear(); ClosePage(); _me.Goal = null;
        _hud.Flash($"The guards of {where} have you. You pay {paid:N0} coins{(days > 0 ? $" and sit {days} {(days == 1 ? "day" : "days")} in gaol for the rest" : "")}.");
        if (days > 0) StartSkip(24 * days);
    }

    void PointTheWay()
    {
        if (PointToTrail() || PointToProspect()) return;
        if (_heading is not { State: JobState.Open } job) { _hud.SetWay(null); PointToLand(); PointToFight(); return; }
        if (_toLand != null) { PointToLand(); return; }
        var to = Main.V(job.Job.At) - _me.Feet; to.Y = 0; float yaw = _rig.Yaw, far = to.Length();
        float right = to.X * Mathf.Cos(yaw) - to.Z * Mathf.Sin(yaw), ahead = -to.X * Mathf.Sin(yaw) - to.Z * Mathf.Cos(yaw);
        _hud.SetWay($"{(far < 1000 ? $"{far:0} m" : $"{far / 1000:0.0} km")}  ·  {(Ready2(job) ? Doing(job.Job) : $"needs {job.Job.Count - job.Did} {Realm.Named(job.Job.What)}")}", Mathf.Atan2(right, ahead));
    }
    bool Ready2(Undertaking t) => t.Job.Kind is not (TaskKind.Bring or TaskKind.Tend) || _self!.Has(t.Job.What) > 0;

    // ---- the page ----

    void Open(string page) { _hud.Aims(null, ""); if (page != _page) _swap.Clear(); _page = page; StopFelling(); _me.Goal = null; ShowPage(wait: true); }
    void ClosePage() { _page = ""; _swap.Clear(); _box = null; _hud.HideFolk(); }
    /// <summary>What lies in the trade box of the open page, and the box as it was last shown. One box for everybody: the same a server lays between two players.</summary>
    readonly Swap _swap = new(); LivingWorld.Net.Box? _box;

    void ShowPage(bool wait)
    {
        string title = "", note = ""; var rows = new List<TownRow>(); bool gone = false; LivingWorld.Net.Box? box = null;
        if (!Ask(() =>
        {
            _box = null;
            int id = _page.Contains(':') ? int.Parse(_page[(_page.IndexOf(':') + 1)..]) : -1;
            switch (_page.Split(':')[0])
            {
                case "trade": gone = !TradePage(id, rows, out title, out note); break;
                case "person": gone = !PersonPage(id, rows, out title, out note); break;
                case "beasts": gone = _frames.HerdAt(MyPoint, 6, _frame) != id; if (!gone) { title = $"The {_realm.NameOf(_realm.Families[id])} family's animals"; note = "Each one of them, the oldest first."; rows.Add(new(_realm.TellsHerd(_realm.Families[id].Animals, 20))); } break;
                case "store": gone = _frames.StoreAt(MyPoint, RealmFrames.StoreReach + 1) != id; if (!gone) { title = $"The {_realm.NameOf(_realm.Families[id])} family's chest"; note = "It is not yours."; rows.Add(new(_frames.Keeps(id), ($"folk:steal:{id}", "Take what you can carry", true))); rows.Add(new("[color=#998c75]It is theft, if anybody sees or hears it.[/color]")); } break;
                case "jobs": gone = !JobsPage(rows, out title, out note); break;
                case "beds": gone = !BedsPage(rows, out title, out note); break;
                case "stall": gone = !StallPage(rows, out title, out note); break;
                case "mine": MyPage(rows, out title, out note); LearntRow(rows); break;
                case "land": LandPage(rows, out title, out note); break;
                case "muster": gone = !MusterPage(rows, out title, out note); break;
                case "wanted": gone = !WantedPage(rows, out title, out note); break;
                case "guild": gone = !GuildPage(rows, out title, out note); break;
                case "shop": ShopPage(rows, out title, out note); break;
                case "horses": gone = !Asked("Horses in ", "", out title, out note); break;
                case "oxen": gone = !Asked("Oxen in ", "Those who share your field lend you theirs for a day.", out title, out note); break;
                case "benches": gone = !Asked("Workshops in ", "A bench is hired for the day. A kit is yours for good, and is set up where you stand.", out title, out note); break;
                case "hands": gone = !Asked("Who would work for you in ", "Whoever could do with the work, those who ask least first.", out title, out note); break;
                case "crafts": gone = !Asked("Craftsmen of ", "Whoever would put their own work down today to do yours, where you stand.", out title, out note); break;
                case "strip": gone = !Asked("Ground by ", "Somebody had an eye on this strip, and would let it go.", out title, out note); break;
                case "debts": gone = !Asked("What is owed in ", "Paid of your own accord, nobody need come after you for it.", out title, out note); break;
                case "lodge": gone = !Asked("A night under a roof by ", "Paid now, and for tonight only.", out title, out note); break;
                case "evening": gone = !Asked("A bar by ", "", out title, out note); break;
            }
            // What the whole village is spoken to about lies in the same box, one matter at a time.
            if (!gone && Topic(_page) is not Talk.All and var about && Here() is { } s) { var said = Said(s, about, MyPoint); _box = about == Talk.Work && said.Count == 0 ? null : LivingWorld.Net.Box.With(_realm, _self!, said, _swap); }
        }, wait)) return;
        _pagedAt = _time;
        box = _box; if (gone) ClosePage(); else _hud.SetFolk(title, note, rows, box);
    }

    static string Large(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    /// <summary>Whoever is shunned is still told what is held against them, so that it can be put right.</summary>
    void Owed(Family f, List<TownRow> rows)
    {
        var me = _self!; var s = _realm.Places[f.Place];
        if (_realm.FineOn(me, s.Id) is > 0 and var fine) rows.Add(new($"[color=#d08770]{s.Name} holds something against you: {fine:N0} coins.[/color] Paid of your own accord, no guard need fetch you for it, and doors here open to you again.", ("folk:debts", "Hear what it is and pay", true)));
        else if (_realm.Hindered(me, f.Id) is { Owed: >= 1 } h) rows.Add(new($"[color=#d08770]What you built stands in their way, and they reckon {h.Owed:N0} coins lost by it.[/color]", ("folk:debts", "Make it good", true)));
    }

    bool TradePage(int family, List<TownRow> rows, out string title, out string note)
    {
        title = note = "";
        if (family < 0 || family >= _realm.Families.Count || _realm.Families[family] is not { Gone: false } f) return false;
        title = $"The {_realm.NameOf(f)} family of {_realm.Places[f.Place].Name}"; var me = _self!;
        // At a door nobody answers unless one of them is in. Their stall, or one of them close by out of doors, is dealt with as ever.
        if (!_knockAnyHour && !_frame.Counters.Any(c => c.Family == family && Map.Distance(c.At, MyPoint) < StallReach + 1) && !f.Members.Any(i => _frames.Where(i, Part, _frame) is { Indoors: false } by && Map.Distance(by.At, MyPoint) < HireBoard.Near) && _frames.AtHome(f, Part, _frame) < 0)
        {
            note = "Nobody answers."; var abroad = _frames.OutOfDoors(f, MyPoint, Part, _frame);
            if (abroad is { } o) rows.Add(new($"{_realm.Souls[o.Who].Name} is out, {Map.Distance(o.At, MyPoint):N0} m from here. Whatever you would agree at this door can be agreed with any of them where they are.", ($"folk:find:{o.Who}", "Show me the way", true)));
            else rows.Add(new("None of them is to be seen out of doors either. Most households are in by dusk."));
            if (me.Bed == family) rows.Add(new($"Your bed is here, for {me.BedCosts} coins a night.", ("folk:sleep", "Go in and sleep till morning", true)));
            return true;
        }
        if (_realm.Shuns(f, me)) { note = "They want nothing to do with you."; Owed(f, rows); return true; }
        // Everything they deal in lies in the one box: goods and coins, and what else can be agreed to with them (work, a bed, an arm from their smith).
        var gear = f.Gear.Select(g => g.Ready ? $"They have {Callings.Of(g.Job)!.KitName}{(g.Worn >= 1 ? ", worn out" : g.Worn > 0.6 ? ", much worn" : "")}." : $"They are getting together {Callings.Of(g.Job)!.KitName}.").Distinct().ToList(); if (gear.Count > 0) note = "[color=#998c75]" + string.Join(" ", gear) + "[/color]";
        _box = LivingWorld.Net.Box.With(_realm, me, family, _swap, MyPoint);
        if (me.Bed == family) rows.Add(new($"Your bed is here, for {me.BedCosts} coins a night.{(Bedtime ? "" : " [color=#998c75]It is too early to sleep: come back after four in the afternoon.[/color]")}", ("folk:sleep", "Go in and sleep till morning", Bedtime)));
        rows.Add(new("", ("folk:jobs", "Ask what their neighbours want done", true)));
        return true;
    }

    /// <summary>How near a troll has to be to be told from another, in metres.</summary>
    const float TrollSeen = 14;
    bool PersonPage(int id, List<TownRow> rows, out string title, out string note)
    {
        title = note = "";
        // A troll is only looked at, from as far as one can tell them apart: what it is, and what it is doing about you.
        if (_realm.Souls[id] is { Alive: true, Clan: >= 0 }) { if (_frames.Where(id, Part, _frame) is not { Indoors: false } seen || Map.Distance(seen.At, MyPoint) > TrollSeen + 2) return false; var (who, what, known) = _frames.Describe(id); title = who; note = $"[color=#998c75]{what}[/color]\n" + string.Join("\n", known); return true; }
        if (_realm.Souls[id] is not { Alive: true, Family: >= 0 } p || _frames.Reach(id, Part, _frame) is not { } there || Map.Distance(there, MyPoint) > HireBoard.Near) return false;
        var (name, line, facts) = _frames.Describe(id); if (_realm.ThinksOf(_realm.Souls[id], _self) is { } thinks) facts = facts.Append(thinks).ToArray(); title = name; note = $"[color=#998c75]{line}[/color]\n" + string.Join("\n", facts);
        rows.Add(new("", ("folk:jobs", "Ask what people here want done", true), ("folk:beds", "Ask for a bed", true)));
        if (_realm.Shuns(_realm.Families[p.Family], _self!)) { note += "\nThey want nothing to do with you."; Owed(_realm.Families[p.Family], rows); } else if (_realm.TakesFrom(_self!, id)) _box = LivingWorld.Net.Box.With(_realm, _self!, p.Family, _swap, MyPoint);
        rows.Add(new("[color=#998c75]Against the law, if anybody sees and tells:[/color]", ($"folk:rob:{id}", "Demand their purse", true), ($"folk:kill:{id}", "Kill them", true)));
        return true;
    }

    /// <summary>The matter a page is about, if it is one the whole village is spoken to on. The same pages as on a server.</summary>
    static Talk Topic(string page) => page switch { "jobs" => Talk.Work, "beds" => Talk.Beds, "horses" => Talk.Horses, "oxen" => Talk.Oxen, "benches" => Talk.Benches, "hands" => Talk.Hands, "guild" => Talk.Guilds, "muster" => Talk.March, "crafts" => Talk.Crafts, "strip" => Talk.Land, "debts" => Talk.Debts, "lodge" => Talk.Lodging, "evening" => Talk.Cheer, _ => Talk.All };
    /// <summary>The village the player is in, or the one by which they stand: whoever fits a lock or ploughs beside somebody comes out that far. As on a server.</summary>
    Settlement? Here() => _realm.PlaceAt(MyPoint) ?? _realm.PlaceAt(MyPoint, 400);
    /// <summary>A page that is nothing but what the village has to say on one matter.</summary>
    bool Asked(string about, string says, out string title, out string note) { title = note = ""; if (Here() is not { } s) return false; title = about + s.Name; note = says; return true; }

    /// <summary>Late enough to lie down, and not yet morning. As for a bed of one's own.</summary>
    /// <summary>Set by the older unattended plays, which call at doors at any hour.</summary>
    bool _knockAnyHour = Unattended && !OS.GetCmdlineUserArgs().Contains("--home-shots");
    bool Bedtime => _frame.Hour >= 16 || _frame.Hour < 5;
    bool _toBed;

    /// <summary>What a village has to say on a matter to whoever asks about. Work that one household wants done is that household's to agree: it is only told of here.</summary>
    List<Term> Said(Settlement s, Talk about, Point at) { var all = _realm.Terms(_self!, s.Id, about, at); if (about == Talk.Work) all.RemoveAll(t => t.Job is { Client: >= 0 }); return all; }
    Point DoorOf(Family f) => _realm.CalledAt(f);

    bool JobsPage(List<TownRow> rows, out string title, out string note)
    {
        title = note = ""; if (_realm.PlaceAt(MyPoint) is not { } s) return false; var me = _self!;
        title = $"What is wanted in {s.Name}"; note = "What people here say their neighbours need and can pay for. Go to whoever wants it and agree it with them. What the village itself wants done can be taken on here.";
        foreach (var j in _realm.Board(s.Id).Where(j => j.Client >= 0 && !_realm.Families[j.Client].Gone).OrderByDescending(j => j.Pay).Take(10))
        {
            var f = _realm.Families[j.Client]; double far = Map.Distance(DoorOf(f), MyPoint); string no = _realm.WhyNot(me, j, listed: true) is { } why ? $" [color=#998c75]{why}[/color]" : "";
            rows.Add(new($"{j.Text} [color=#e3a857]{j.Pay:N0} coins[/color], within {j.Days} days.{no}", ($"folk:seek:{j.Client}:{(int)j.Kind}:{(int)j.What}:{j.Target}", far < 6 ? "Knock at their door" : $"Show me their door ({far:0} m)", true)));
        }
        if (_self!.Trophies > 0 && _realm.RewardIn(_self, s.Id) is > 0 and var reward) rows.Add(new($"You have brought down trolls who trouble {s.Name}. They would give [color=#e3a857]{reward:N0} coins[/color] for it.", ("folk:reward", "Take it", true)));
        if (_realm.WolfReward(_self, s.Id) is > 0 and var skins) rows.Add(new($"You have killed wolves that were at the beasts of {s.Name}. They would give [color=#e3a857]{skins:N0} coins[/color] for it.", ("folk:wolfpay", "Take it", true)));
        if (_realm.RaidOn(s.Id) is { } on) rows.Add(new($"[color=#e0744a]Trolls are coming for {s.Name} {Realm.ByWhen(on.Hour)}.[/color]", ("folk:muster", "Hear what people mean to do", true)));
        else if (_realm.Threats(s.Id).Count > 0) rows.Add(new("People talk of trolls near by.", ("folk:muster", "Hear what they say", true)));
        if (_realm.WantedIn(s.Id).Count > 0) rows.Add(new("People talk of somebody the village is looking for.", ("folk:wanted", "Hear what they say", true)));
        if (_realm.Guilds.Any(g => g.Market == s.Market.Id)) rows.Add(new("Some of the crafts here keep a guild.", ("folk:guild", "Ask about them", true)));
        if (_realm.FineOn(_self!, s.Id) > 0) rows.Add(new($"[color=#d08770]{s.Name} holds something against you.[/color] Paid of your own accord, no guard need fetch you for it.", ("folk:debts", "Hear what it is", true)));
        rows.Add(new("", ("folk:beds", "Ask who has a bed for the night", true)));
        return true;
    }

    bool BedsPage(List<TownRow> rows, out string title, out string note)
    {
        title = note = ""; if (_realm.PlaceAt(MyPoint) is not { } s) return false; var me = _self!;
        title = $"A bed in {s.Name}"; note = $"Paid each night, until you leave it. Wounds mend faster in a bed, and the frost stays out. Without one, a fire of {Realm.FireLogs} logs keeps you from freezing in winter.";
        if (me.Bed >= 0) rows.Add(new($"You have a bed with the {_realm.NameOf(_realm.Families[me.Bed])} family, for {me.BedCosts} a night. Go to their door of an evening to sleep till morning.", ("folk:sleep", Map.Distance(DoorOf(_realm.Families[me.Bed]), MyPoint) > 8 ? "Show me the way" : "Go in and sleep till morning", true), ("folk:leavebed", "Leave it", true)));
        return true;
    }

    void MyPage(List<TownRow> rows, out string title, out string note)
    {
        var me = _self!; title = "You"; var pack = Enum.GetValues<Ware>().Where(w => me.Has(w) > 0).Select(w => $"{me.Has(w)} {Realm.Named(w)}").ToList(); if (me.Has(Stuff.Block) > 0) pack.Add(Labour.Count(Stuff.Block, me.Has(Stuff.Block)));
        note = $"{me.Coins:N0} coins. In your pack: {(pack.Count == 0 ? "nothing" : string.Join(", ", pack))}.";
        WearRows(rows, me, true); ChestRows(rows, me); HomeRows(rows, me); StoneRows(rows);
        foreach (var t in _realm.Tasks.Where(t => t.Who == me && t.State == JobState.Open))
        {
            int n = _realm.Tasks.ToList().IndexOf(t);
            rows.Add(new($"{t.Job.Text}\n{t.Did} of {t.Job.Count} done  ·  {t.Held:N0} coins  ·  {Math.Max(0, t.Due - _realm.Day)} days left", ($"folk:head:{n}", "Point the way", _heading != t), ($"folk:drop:{n}", "Give it up", true)));
        }
        foreach (var s in _realm.Places) if (_realm.FineOn(me, s.Id) is > 0 and var fine) rows.Add(new($"The guards of {s.Name} have your name, and want {fine:N0} coins of you."));
        if (me.Bed >= 0) rows.Add(new($"You sleep with the {_realm.NameOf(_realm.Families[me.Bed])} family of {_realm.Places[_realm.Families[me.Bed].Place].Name}, for {me.BedCosts} coins a night. Go to their door of an evening to sleep till morning.", ("folk:sleep", Map.Distance(DoorOf(_realm.Families[me.Bed]), MyPoint) > 8 ? "Show me the way" : "Go in and sleep till morning", true), ("folk:leavebed", "Leave it", true)));
        rows.Add(new(_realm.HoldingOf(me) is { } hold ? $"You hold {(hold.Strips.Count == 1 ? "one strip" : $"{hold.Strips.Count} strips")} of land by {_realm.Places[hold.Place].Name}, with {hold.Beasts} beasts and {hold.Oxen} oxen." : "You have no land and no beasts.", ("folk:land", "Land and beasts", true)));
        rows.Add(new(_realm.Benches.Count(b => b.Keeper == me) is > 0 and var shops ? $"You have {(shops == 1 ? "a workshop" : $"{shops} workshops")}." : "You have no workshop.", ("folk:shop", "Your workshop (K)", true)));
        rows.Add(new("What you have in hand", Combat.Weapons.Where(x => me.Owns(x.Arm)).Select(x => ($"folk:arm:{(int)x.Arm}", x.Arm == Arm.None ? "Nothing" : Large(x.Name), _arm != x.Arm)).ToArray()));
        {
            var (named, told) = _realm.SoughtIn(me); string sought = named + told == 0 ? "" : named == 0 ? $" In {(told == 1 ? "one place" : $"{told} places")} the guards were told of somebody dressed as you are." : $" Guards have your name in {(named == 1 ? "one place" : $"{named} places")}{(told > 0 ? $", and in {(told == 1 ? "one more" : $"{told} more")} they were told of somebody dressed as you are" : "")}.";
            string wary = me.Hooded && _realm.PlaceAt(MyPoint, 400) is { } near && _realm.WaryIn(me, near) is { Wont: > 0 } w ? $"\n[color=#c9a227]With your face hidden {w.Wont} of the {w.Of} households of {near.Name} will not deal with you.[/color]" : "";
            rows.Add(new($"What you have on: {(me.HasHood ? me.Hooded ? "your hood is up" : "a hood, down" : "no hood")}.{sought}{wary}", me.HasHood ? ("folk:hood", me.Hooded ? "Put your hood down" : "Put your hood up", true) : ("folk:makehood", "Cut a hood out of a length of cloth", me.Has(Ware.Cloth) > 0), ("folk:coat", "Put on other clothes", me.Has(Ware.Clothes) > 0)));
        }
        if (_realm.PlaceAt(MyPoint) is { } here && here.Market.Seat == here.Id && MyStall(here.Id) == null) rows.Add(new($"{here.Name} has a market. A stall there takes {Realm.StallPlanks} planks to put up. The ground costs {Realm.RentAt(here)} coins a day, and somebody to mind it about {_realm.ClerkAsks(here)}.", ("folk:open", "Take a stall", _realm.FineOn(me, here.Id) == 0 && me.Has(Ware.Plank) >= Realm.StallPlanks)));
        foreach (var b in _realm.Booths.Where(b => b.Stands && b.Keeper == me)) rows.Add(new($"Your stall in {_realm.Places[b.Place].Name}: {b.Till:N0} coins in the till, {b.TookToday:N0} taken yesterday{(b.Clerk < 0 ? ", nobody minding it" : "")}.", ("folk:stall", "See to it", _realm.PlaceAt(MyPoint)?.Id == b.Place)));
    }

    Booth? MyStall(int place) => _realm.Booths.FirstOrDefault(b => b.Stands && b.Keeper == _self && b.Place == place);
    bool StallPage(List<TownRow> rows, out string title, out string note)
    {
        title = note = ""; if (_realm.PlaceAt(MyPoint) is not { } s || MyStall(s.Id) is not { } b) return false; var me = _self!;
        title = $"Your stall in {s.Name}"; note = $"{b.Till:N0} coins in the till. {(b.Clerk >= 0 ? $"{_realm.Souls[b.Clerk].Name} minds it for {b.Wage} a day." : $"Nobody minds it, so it is shut. A helper wants about {_realm.ClerkAsks(s)} a day out of the till.")}";
        rows.Add(new("", ("folk:hands", "Ask who would mind it", b.Clerk < 0), ("folk:till:100", "Put in 100", me.Coins >= 100), ($"folk:till:{-Math.Max(2, b.Till - _realm.StallCosts(s) * 3)}", b.Till <= _realm.StallCosts(s) * 3 + 1 ? "Take the takings" : $"Take {Math.Max(0, b.Till - _realm.StallCosts(s) * 3):N0}, leaving three days' pay", b.Till > _realm.StallCosts(s) * 3 + 1), ("folk:till:-1", "Empty the till", b.Till > 0), ("folk:shut", "Give up the stall", true)));
        foreach (var w in Enum.GetValues<Ware>())
        {
            if (Callings.Service(w) || b.Has(w) == 0 && me.Has(w) == 0) continue; int k = (int)w, ask = b.Ask(w), step = Math.Max(1, ask / 10);
            rows.Add(new($"{Large(Realm.Named(w))}  ·  {b.Has(w)} on the stall{(ask > 0 ? $" at [color=#e3a857]{ask}[/color]" : "")}, {me.Has(w)} in your pack. {(Realm.WouldGo(s.Market, w) < 0.2 ? "Hardly anybody here buys them." : $"For {_realm.GoesFor(s.Market, w)} about {Math.Max(1, Realm.WouldGo(s.Market, w)):0} a day would go.")}",
                _realm.ToSpare(me, w) is > 0 and var spare && spare < me.Has(w) ? ($"folk:shelve:{k}:{spare}", $"Put out {spare}, keep {me.Has(w) - spare}", true) : ($"folk:shelve:{k}", "Put out all", me.Has(w) > 0), ($"folk:back:{k}", "Take back", b.Has(w) > 0), ($"folk:ask:{k}:{_realm.GoesFor(s.Market, w)}", $"Ask {_realm.GoesFor(s.Market, w)}", ask != _realm.GoesFor(s.Market, w)), ($"folk:ask:{k}:{Math.Max(1, ask - step)}", "Cheaper", ask > 1), ($"folk:ask:{k}:{ask + step}", "Dearer", ask > 0)));
        }
        // What the stall buys: what is already dealt in, and what the market here sells most of.
        var deals = Enum.GetValues<Ware>().Where(w => !Callings.Service(w) && (b.Wanted(w) > 0 || b.Has(w) > 0)).Concat(Enum.GetValues<Ware>().Where(w => !Callings.Service(w)).OrderByDescending(w => s.Market.Sold[(int)w] * s.Market.Price[(int)w]).Take(8)).Distinct();
        foreach (var w in deals)
        {
            int k = (int)w, upTo = b.Wanted(w), bid = b.Bid(w), usual = Math.Max(1, (int)(s.Market.Price[k] * 0.9)), step = Math.Max(1, bid / 10);
            rows.Add(new(upTo > 0 ? $"Buys {Realm.Named(w)} until there are {upTo}, for up to [color=#e3a857]{bid}[/color] each" : $"{Large(Realm.Named(w))} could be bought in for about {usual}",
                upTo > 0 ? new[] { ($"folk:bid:{k}:{upTo + 10}:{bid}", "10 more", true), ($"folk:bid:{k}:{upTo}:{Math.Max(1, bid - step)}", "Give less", bid > 1), ($"folk:bid:{k}:{upTo}:{bid + step}", "Give more", true), ($"folk:bid:{k}:0:0", "Stop buying", true) } : new[] { ($"folk:bid:{k}:10:{usual}", "Buy up to 10", true) }));
        }
        return true;
    }

    /// <summary>
    /// What the trade box says back. The words and what is done with them are a server's own (DealingsSwap.cs SwapDo): the box is laid afresh,
    /// so whoever shakes hands does so on what lies there now, and the land's one rule says whether the household agrees.
    /// </summary>
    bool SwapDo(string what)
    {
        if (what.Split(':')[0] is not ("put" or "lift" or "want" or "coins" or "even" or "clear" or "shake")) return false;
        var parts = _page.Split(':'); var about = Topic(_page); int id = -1;
        if (!_afoot || _self is not { } me || _box == null || about == Talk.All && (parts.Length < 2 || parts[0] is not ("trade" or "person") || !int.TryParse(parts[1], out id))) return true;
        string say = ""; var at = MyPoint;
        Ask(() =>
        {
            if (about != Talk.All)
            {
                if (Here() is not { } s) return; var all = Said(s, about, at); var asked = LivingWorld.Net.Box.With(_realm, me, all, _swap);
                if (!what.StartsWith("shake:")) { LivingWorld.Net.Box.Lay(what, asked, _swap); return; } if (!asked.Can) return; if (what != $"shake:{asked.Stamp}") { say = "That has changed. Look at it once more."; return; }
                var picked = all.Where(t => _swap.Terms.Contains(t.Id)).ToList(); say = _realm.Trade(me, all, _swap) ?? Agreed(me, picked); _swap.Clear(); return;
            }
            int family = parts[0] == "person" ? _realm.Souls[id].Family : id; var box = LivingWorld.Net.Box.With(_realm, me, family, _swap, at);
            if (what.StartsWith("shake:"))
            {
                if (!box.Can) return; if (what != $"shake:{box.Stamp}") { say = "That has changed. Look at it once more."; return; }
                string gave = Listed(_swap.Gives, _swap.Coins), got = Listed(_swap.Gets, -_swap.Coins); var also = _realm.Terms(me, family, at).Where(t => _swap.Terms.Contains(t.Id)).ToList();
                if (_realm.Trade(me, family, _swap, at) is { } no) { say = no; return; }
                say = string.Join("\n", new[] { gave + got == "" ? "" : gave == "" ? $"You are given {got}." : got == "" ? $"You hand over {gave}." : $"You give {gave} for {got}.", Agreed(me, also) }.Where(x => x != "")); _swap.Clear(); return;
            }
            if (what == "even") { _swap.Coins += _realm.Weigh(me, family, _swap, at).Wanting; _swap.Coins = Math.Clamp(_swap.Coins, box.TheirPurse >= 0 ? -box.TheirPurse : _swap.Coins, me.Coins); return; }
            LivingWorld.Net.Box.Lay(what, box, _swap);
        }, wait: true);
        if (say != "") _hud.Flash(say);
        if (_page != "") ShowPage(wait: true);
        return true;
    }
    /// <summary>Agrees in the trade box to the first thing that fits, as a hand on the window would: opens the page, ticks the line, makes it even where the coins are free, and shakes. False if nothing fits. For the play-throughs.</summary>
    bool Agree(string page, Func<Term, bool> which)
    {
        Open(page); if (_self is not { } me) return false; var about = Topic(page); var at = MyPoint; var terms = new List<Term>();
        int theirs = -1; string theirId = ""; Ask(() => { terms = about != Talk.All ? Here() is { } s ? Said(s, about, at) : new() : _realm.Terms(me, page.StartsWith("person:") ? _realm.Souls[int.Parse(page[7..])].Family : int.Parse(page[6..]), at); if (about == Talk.Work && !terms.Any(which) && Here() is { } v && _realm.Terms(me, v.Id, about, at).FirstOrDefault(which) is { Job.Client: >= 0 } own) { theirs = own.Job!.Client; theirId = own.Id; } }, wait: true);
        // Work one household wants is agreed with that household.
        if (theirs >= 0) { ClosePage(); _me.Teleport(Main.V(DoorOf(_realm.Families[theirs]))); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); return Agree($"trade:{theirs}", t => t.Id == theirId); }
        if (_box == null || terms.FirstOrDefault(which) is not { } t) return false; FolkDo($"want:{t.Id}"); if (about == Talk.All) FolkDo("even"); FolkDo($"shake:{_box?.Stamp}"); return true;
    }
    /// <summary>Puts coin up for a march in the box: what it lacks first, then purses of 500 until that much lies there from this hand. Returns what lies ready.</summary>
    long PutUp(Muster m, int clan, int kind, long coins)
    {
        long was = m.Purse; string key = $".{clan}.{kind}"; Agree("muster", t => t.Id.StartsWith("lacks.") && t.Id.EndsWith(key));
        for (int i = 0; i < 80 && m.Purse - was < coins; i++) if (!Agree("muster", t => t.Id == "purse" + key)) break; ClosePage(); return m.Purse;
    }
    /// <summary>What is said of what was agreed to, in the land's own words for each, and what the arrow should point to now.</summary>
    string Agreed(Settler me, List<Term> terms)
    {
        if (terms.Exists(t => t.Job != null)) _heading = _realm.Tasks.LastOrDefault(t => t.Who == me && t.State == JobState.Open) ?? _heading;
        return string.Join("\n", terms.Select(t => t.Said).Distinct());
    }
    static string Listed(int[] goods, long coins)
    {
        var all = new List<string>(); for (int w = 0; w < goods.Length; w++) if (goods[w] > 0) all.Add(Realm.Counted(goods[w], (Ware)w)); if (coins > 0) all.Add($"{coins:N0} coins");
        return all.Count > 1 ? string.Join(", ", all.SkipLast(1)) + " and " + all[^1] : all.FirstOrDefault() ?? "";
    }

    /// <summary>What a button on the page does. False if the command is not one of these.</summary>
    bool FolkDo(string what)
    {
        if (what == "folk:morning") { if (_afoot) { StopTilling(); int hours = (30 - _frame.Hour) % 24; StartSkip(hours == 0 ? 24 : hours); } return true; }
        if (what == "walk") { Walk(!_afoot); return true; }
        if (SwapDo(what)) return true;
        if (!what.StartsWith("folk:")) return false;
        var w = what.Split(':'); if (w[1] == "close") { ClosePage(); return true; }
        if (!_afoot || _self is not { } me) return true;
        int N(int i) => int.Parse(w[i]); string say = "", next = _page; var at = MyPoint; Deed? deed = null; Arm? arm = null;
        Ask(() =>
        {
            var here = _realm.PlaceAt(at); var stall = here != null ? MyStall(here.Id) : null; var tasks = _realm.Tasks;
            switch (w[1])
            {
                case "trade": next = "trade:" + w[2]; break;
                case "find":
                    if (N(2) < _realm.Souls.Count && _realm.Souls[N(2)] is { Alive: true } sought && _frames.Where(N(2), Part, _frame) is { } there)
                    { say = $"The arrow leads to where {sought.Name} is now."; _doorTold = new("out", ProspectKind.Need, $"{sought.Name}, who was not at home", "", there.At, 0, 0, Map.Distance(there.At, at)); _aim = "out"; _toward = _doorTold; next = ""; }
                    break;
                case "seek":
                    if (here != null && N(2) < _realm.Families.Count && _realm.Families[N(2)] is { Gone: false } f2)
                    {
                        var door = DoorOf(f2); if (Map.Distance(door, at) < 6) { next = "trade:" + N(2); break; }
                        var job = _realm.Board(here.Id).FirstOrDefault(j => j.Client == N(2) && (int)j.Kind == N(3) && (int)j.What == N(4) && j.Target == N(5));
                        _doorTold = new($"job.{here.Id}.{N(3)}.{N(2)}.{N(4)}.{N(5)}", ProspectKind.Work, job != null ? job.Text.TrimEnd('.') : $"The {_realm.NameOf(f2)} family", "", door, job?.Pay ?? 0, 0, Map.Distance(door, at)); _aim = _doorTold.Id; _toward = _doorTold;
                        say = $"The arrow leads to the door of the {_realm.NameOf(f2)} family."; next = "";
                    }
                    break;
                case "jobs" or "stall" or "beds" or "land" or "shop" or "muster" or "guild" or "wanted" or "horses" or "oxen" or "benches" or "crafts" or "strip" or "debts" or "lodge" or "evening": next = w[1]; break;
                // "hands" alone asks who would mind a stall or keep a house. With a number and a wage it is the land page's call for field hands, further down.
                case "hands" when w.Length == 2: next = w[1]; break;
                case "leavebed": _realm.LeaveBed(me); say = "You give up the bed."; break;
                // The bed they pay for: in at the door of an evening, and out again in the morning.
                case "sleep":
                    if (me.Bed < 0 || _realm.Families[me.Bed] is not { Gone: false } host) say = "You have no bed.";
                    else if (Map.Distance(DoorOf(host), at) > 8) { say = $"Your bed is with the {_realm.NameOf(host)} family. The arrow leads to their door."; _doorTold = new("bed", ProspectKind.Need, $"Your bed with the {_realm.NameOf(host)} family", "", DoorOf(host), 0, 0, Map.Distance(DoorOf(host), at)); _aim = "bed"; _toward = _doorTold; next = ""; }
                    else if (!Bedtime) say = "It is too early to sleep. Come back after four in the afternoon.";
                    else { _toBed = true; next = ""; }
                    break;
                case "bid": if (stall != null) _realm.SetBid(stall, (Ware)N(2), N(3), N(4)); break;
                case "head": if (N(2) < tasks.Count) _heading = tasks[N(2)]; break;
                case "drop": if (N(2) < tasks.Count && tasks[N(2)].Who == me) _realm.GiveUp(tasks[N(2)]); break;
                case "wolfpay": if (here != null) say = $"{here.Name} gives you {_realm.ClaimWolves(me, here.Id):N0} coins."; break;
                case "reward": if (here != null) say = $"{here.Name} gives you {_realm.ClaimReward(me, here.Id):N0} coins."; break;
                case "arm": arm = (Arm)N(2); break;
                case "hood": say = _realm.Hood(me, !me.Hooded).Say; break;
                case "makehood": say = _realm.MakeHood(me).Say; break;
                case "coat": say = _realm.ChangeClothes(me).Say; break;
                case "open": if (here != null && _realm.OpenBooth(me, here.Id) != null) next = "stall"; else say = "There is no room for a stall of yours here."; break;
                case "till": if (stall != null) _realm.MoveCoins(stall, N(2) == -1 ? -stall.Till : N(2)); break;
                case "shelve": if (stall != null && _realm.Shelve(stall, (Ware)N(2), w.Length > 3 ? N(3) : me.Has((Ware)N(2))) == 0) say = "The stall will not hold any more."; break;
                case "back": if (stall != null) _realm.Unshelve(stall, (Ware)N(2), stall.Has((Ware)N(2))); break;
                case "ask": if (stall != null) _realm.SetAsk(stall, (Ware)N(2), N(3)); break;
                case "shut": if (stall != null) { _realm.CloseBooth(stall); next = ""; } break;
                case "rob": deed = _frames.Rob(me, N(2), at, Part, _frame); break;
                case "steal": deed = _frames.StealFrom(me, N(2), 5, at, Part, _frame); break;
                case "kill": deed = _frames.Kill(me, N(2), at, Part, _frame); if (deed is { Done: true }) { _dead.Add(N(2)); next = ""; } break;
                default: say = LandDo(w[1], N, at) ?? ShopDo(w[1], N, at) ?? MusterDo(w[1], N, at) ?? WantedDo(w[1], N, at) ?? GuildDo(w[1], N) ?? StoneDo(w[1], N, at) ?? ChestDo(w[1], N, at) ?? HomeDo(w[1], N, at) ?? ""; break;
            }
        }, wait: true);
        if (arm is { } a) TakeUp(a);
        if (_toBed) { _toBed = false; StopFelling(); int hours = (30 - _frame.Hour) % 24; _hud.Flash("You go in and lie down."); StartSkip(hours == 0 ? 24 : hours); }
        if (deed is { } d) say = (d.Coins > 0 ? $"{d.Coins:N0} coins. " : d.Goods > 0 ? $"You take {d.Goods}. " : "") + d.Say;
        if (say != "") _hud.Flash(say);
        if (next == "") ClosePage(); else Open(next);
        return true;
    }

    /// <summary>Keys and clicks while on foot. False leaves them to the view from above.</summary>
    bool FolkInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (key.Keycode == Key.Tab) { Walk(!_afoot); return true; }
            if (!_afoot) return false;
            switch (key.Keycode)
            {
                case Key.F: if (_page != "") ClosePage(); else Use(); return true;
                case Key.G: NextArm(); return true;
                case Key.H: Seek(Wild.Game); return true;
                case Key.C: Seek(Wild.Greens); return true;
                case Key.V: _runOn = false; StrikeAt(GetViewport().GetMousePosition()); return true;
                case Key.Quoteleft or Key.Numlock: _runOn = !_runOn && !Rooted; _me.Goal = null; return true;
                case Key.X: Mount(_self is { Riding: false }); return true;
                case Key.L: if (_page == "land") ClosePage(); else Open("land"); return true;
                case Key.K: if (_page == "shop") ClosePage(); else Open("shop"); return true;
                case Key.J: if (_page == "mine") ClosePage(); else Open("mine"); return true;
                case Key.Escape: ClosePage(); return true;
                case Key.T or Key.M or Key.R: return true;       // these move the view away from the player
            }
            return false;
        }
        if (!_afoot) return false;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
        {
            if (_arm != Arm.None) { _runOn = false; StrikeAt(click.Position); return true; }
            if (Keys.Ground(_rig.Cam, click.Position, _me.Feet.Y) is { } hit && hit.DistanceTo(_me.Feet) < 400)
            {
                WalkTo(hit); _walkHeld = true; _runOn = false; _useThere = hit; _useWho = -1; _useFor = 0;
                // The pointer on somebody means them, wherever they have walked to by the time the feet get there.
                float nearest = ClickTakes; for (int i = 0; i < _crowd.SeenIds.Count; i++) if (Flat(_crowd.SeenAt[i], hit) is var off && off < nearest) { nearest = off; _useWho = _crowd.SeenIds[i]; }
            }
            return true;
        }
        if (e is InputEventMouseMotion drag && (drag.ButtonMask & MouseButtonMask.Middle) != 0) { _rig.Yaw -= drag.Relative.X * 0.006f; return true; }
        return e is InputEventMouseButton { ButtonIndex: MouseButton.Right };
    }

    // ---- a walk through all of it, checked and pictured ----

    async void RunFolkShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir); int bad = 0;
        // Between pictures nothing is drawn, which makes a run without a graphics card several times quicker. It needs --fixed-fps.
        async Task Frames(int n) { for (int i = 0; i < n; i++) { Present(0.05f); _time += 0.05; await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); } }
        // A picture at once, for a page that will not wait: the box is laid in the three frames before it.
        async Task Quick(string picture) { RenderingServer.RenderLoopEnabled = true; await Frames(3); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{picture}.png"); }
        // Agrees to something in the trade box as Agree does, with a picture of the box once the line is ticked and before hands are shaken.
        async Task<bool> AgreeShown(string page, Func<Term, bool> which, string picture) { Open(page); if (_box == null || _self is not { } me) return false; var about = Topic(page); var at = MyPoint; var terms = new List<Term>(); Ask(() => terms = about != Talk.All ? Here() is { } s ? _realm.Terms(me, s.Id, about, at) : new() : _realm.Terms(me, page.StartsWith("person:") ? _realm.Souls[int.Parse(page[7..])].Family : int.Parse(page[6..]), at), wait: true); if (terms.FirstOrDefault(which) is not { } t) return false; FolkDo($"want:{t.Id}"); if (about == Talk.All) FolkDo("even"); await Quick(picture); FolkDo($"shake:{_box?.Stamp}"); return true; }
        async Task Snap(string name) { await Frames(12); RenderingServer.RenderLoopEnabled = true; await Frames(2); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        void Check(bool ok, string what) { GD.Print($"folk {(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        void To(Point p) { _me.Teleport(Main.V(Clear(p) ?? p)); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); }
        void Hour() { Take(_frames.Next()); _hourPart = 0.5; }
        // Coin put up against a camp, and going along with those who come for it.
        async Task PlayMuster()
        {
            foreach (var place in _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).ToList())
            {
                foreach (var (clan, road, trolls, _) in _realm.Threats(place.Id).Where(t => t.Trolls > 2).ToList())
                {
                    To(place.Centre); await Frames(3); int kind = road ? 1 : 0; if (_realm.MusterFor(place.Id, clan, road) == null) { Agree("muster", t => t.Id == $"call.{clan}.{kind}"); ClosePage(); } if (_realm.MusterFor(place.Id, clan, road) is not { Asks: >= 0, Out: < 0 } m) continue;
                    long purse = _self!.Coins; _realm.Bring(_self, m.Asks * 2 + 2500); PutUp(m, clan, kind, m.Asks * 2 + 2000); Agree("muster", t => t.Id == $"go.{clan}.{kind}"); Open("muster"); await Snap("00d-against-the-trolls"); ClosePage(); Check(m.With.Contains(_self) && m.Purse > 0, $"puts {m.Purse} up against {trolls} trolls near {place.Name}: {m.Willing} would come of {m.Wants}");
                    for (int h = 0; h < 24 * 6 && _realm.Musters.Contains(m) && !_realm.OnTheRoad(m); h++) Hour(); if (!_realm.Musters.Contains(m) || m.Out < 0) continue; Check(true, $"{m.Party.Count} set out, to be there at {m.Hour}");
                    var camp = road ? _realm.Clans[clan].Lurk!.At : _realm.Clans[clan].Camp; double off = Map.Distance(camp, place.Centre);
                    // On the day the arrow keeps the player in the village until the others leave, and whoever goes on ahead is told to keep off.
                    double leaves = _realm.LeavesAt(m); To(place.Centre); while (_frame.Hour < Math.Min(7, (int)leaves - 1)) Hour(); await Frames(6); string way = _hud.WayText; Check(leaves <= _frame.Hour + 0.5 || way.Contains("They set out from here about"), $"in {place.Name} at {_frame.Hour}:30 the arrow's line says \"{way}\"; they leave about {leaves:0.0}"); await Snap("00d2-they-set-out-from-here");
                    if (_frame.Hour + 0.5 < m.Hour - 0.3) { _hud.ClearFlash(); To(new Point(camp.X + 300 * (place.Centre.X - camp.X) / off, camp.Y + 300 * (place.Centre.Y - camp.Y) / off)); await Frames(6); string told = _hud.FlashText; Check(told.Contains("The others are not here yet"), $"300 m from the trolls at {_frame.Hour}:30: \"{told}\""); await Snap("00d3-keep-off-until-they-come"); To(place.Centre); await Frames(2); }
                    for (int h = 0; h < 24 && _frame.Hour < m.Hour - 1; h++) Hour(); way = ""; await Frames(4); way = _hud.WayText; Check(way.Contains("the trolls, at"), $"once they have left, at {_frame.Hour}:30: \"{way}\"");
                    To(new Point(camp.X + 9 * (place.Centre.X - camp.X) / off, camp.Y + 9 * (place.Centre.Y - camp.Y) / off)); await Frames(20); long had = _self.Coins; while (_frame.Hour < m.Hour) Hour(); await Frames(12); await Snap("00e-the-fight"); for (int h = 0; h < 2; h++) Hour(); Check(!_realm.Musters.Contains(m), $"it is over: {_realm.MarchesWon} won and {_realm.MarchesLost} lost in the land so far, {_self.Coins - had} coins for the player"); To(place.Centre); return;
                }
            }
            GD.Print("folk --   nobody would go against any trolls");
        }
        // Twenty say they will come against the trolls and stay away. The player keeps their word. The village's own stand before the camp, see who has come, and go home without a blow.
        async Task PlayAway()
        {
            foreach (var place in _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).ToList())
            {
                foreach (var (clan, _, trolls, _) in _realm.Threats(place.Id).Where(t => !t.Road && t.Trolls > 4).OrderByDescending(t => t.Trolls).ToList())
                {
                    To(place.Centre); await Frames(3); if (_realm.MusterFor(place.Id, clan, false) != null) continue; Agree("muster", t => t.Id == $"call.{clan}.0"); ClosePage(); if (_realm.MusterFor(place.Id, clan, false) is not { Asks: >= 0, Out: < 0 } m) continue;
                    var friends = Enumerable.Range(0, 20).Select(_ => _realm.Settle(0)).ToList(); foreach (var f in friends) { _realm.GoAlong(f, m, true); _realm.Stands(f, new Point(0, 0)); }
                    _realm.Bring(_self!, Math.Max(0, m.Asks) + 2500); long put = PutUp(m, clan, 0, Math.Max(0, m.Asks) + 2000); Agree("muster", t => t.Id == $"go.{clan}.0"); Open("muster"); await Snap("01-twenty-have-said-they-will-come"); ClosePage();
                    Check(m.With.Count == 21 && m.Purse == put, $"{m.With.Count} say they will go out from {place.Name} against {trolls} trolls, {m.Purse} coins lie ready, it wants about {m.Wants}");
                    for (int h = 0; h < 24 * 6 && _realm.Musters.Contains(m) && !(m.Out == _realm.Day - 1 && _frame.Hour >= m.Hour - 1); h++) Hour(); if (!_realm.Musters.Contains(m) || m.Out < 0 || m.Party.Count == 0) continue;
                    var party = m.Party.ToList(); int hour = m.Hour, turned = _realm.MarchesTurnedBack, lost = _realm.MarchesLost; Check(party.Count < m.Wants, $"{party.Count} of the village set out, counting on the twenty-one, to be there at {hour}");
                    var camp = _realm.Clans[clan].Camp; double off = Map.Distance(camp, place.Centre); Point Off(double far) => new(camp.X + far * (place.Centre.X - camp.X) / off, camp.Y + far * (place.Centre.Y - camp.Y) / off);
                    // The player waits within call of the camp, out of the trolls' reach, and steps up to the others when the hour comes.
                    To(Off(120)); await Frames(20); bool fought = false; while (_frame.Hour < hour) Hour(); fought |= _frame.Fights.Any(x => x.Defenders.Intersect(party).Any()); To(Off(9)); await Frames(4); await Snap("02-nobody-strikes-a-blow"); To(Off(120)); await Frames(4);
                    string tale = _realm.Events.LastOrDefault(e => e.Kind == "battle" && e.Text.Contains($"from {place.Name} go out"))?.Text ?? "";
                    Check(_realm.MarchesTurnedBack == turned + 1 && _realm.MarchesLost == lost && !fought && party.All(i => _realm.Souls[i].Alive) && _self!.Health > 50, $"at the camp nobody strikes a blow, all {party.Count} are alive and the player is whole ({_self!.Health:0} of 100): {tale}");
                    Check(_realm.Musters.Contains(m) && m.With.Count == 1 && m.With.Contains(_self!) && m.Purse == put && m.Out < 0, $"the call stands with the one who came, {m.Purse} coins still lie ready, and it now wants about {m.Wants} and {(m.Asks < 0 ? "more than would go" : $"{m.Asks} coins")}");
                    for (int h = 0; h < 3; h++) Hour(); To(place.Centre); await Frames(5); Open("muster"); await Snap("03-the-call-stands-without-them"); ClosePage();
                    Check(friends.All(f => _realm.WordBroken(place, f) == 1 && Math.Abs(_realm.WordCounts(place, f) - 1 / 3.0) < 1e-6) && _realm.WordKept(place, _self!) == 1 && _realm.WordCounts(place, _self) == 1, $"{place.Name} remembers: the twenty count for {_realm.WordCounts(place, friends[0]):P0} of a hand each from now on, the player in full");
                    // The player has said they will come and stands by it, the coin it lacks is put up, and once the others are on the road the player stays behind.
                    long lacks = Math.Max(0, m.Asks - m.Purse) + 2000; _realm.Bring(_self, lacks + 500); PutUp(m, clan, 0, lacks);
                    for (int h = 0; h < 24 * 6 && _realm.Musters.Contains(m) && !_realm.OnTheRoad(m); h++) Hour(); if (!_realm.Musters.Contains(m) || !_realm.OnTheRoad(m)) { Check(false, $"nobody set out a second time, though {m.Purse} coins lie ready and {m.Asks} are asked"); return; }
                    int second = m.Party.Count, wonBefore = _realm.MarchesWon; Open("muster"); await Snap("04-on-the-road-and-counting-on-the-player"); ClosePage(); FolkDo($"folk:goalong:{clan}:0"); for (int h = 0; h < 24 && _realm.Musters.Contains(m) && _realm.OnTheRoad(m); h++) Hour();
                    Check(second > party.Count && _realm.WordBroken(place, _self) == 1 && _realm.WordKept(place, _self) == 1 && _realm.WordCounts(place, _self) == 0.5, $"{second} go the second time ({party.Count} the first). The player stays behind once they are on the road: {place.Name} holds it against them and counts their word for {_realm.WordCounts(place, _self):P0}. {_realm.MarchesWon - wonBefore} won without the player");
                    To(place.Centre); await Frames(5); Open("muster"); await Snap("05-the-village-remembers"); ClosePage();
                    // Word of it goes round: those who marched tell it at home, and whoever walks in to market or drives a cart between two markets carries it on.
                    int Know() => _realm.Places.Count(p => p.Living && _realm.WordBroken(p, _self) == 1); int first = Know(), days = 0; Settlement? heard = null;
                    for (; days < 60 && heard == null; days++) { _frames.Skip(24); heard = _realm.Places.Where(p => p.Living && p != place && _realm.WordBroken(p, _self) == 1 && Map.Distance(p.Centre, place.Centre) > 1500).OrderByDescending(p => _realm.Threats(p.Id).Count() > 0).ThenByDescending(p => Map.Distance(p.Centre, place.Centre)).FirstOrDefault(); }
                    Hour(); Check(heard != null && _realm.Places.All(p => _realm.WordBroken(p, _self) <= 1), heard == null ? $"after 60 days only {Know()} villages know of it ({first} the day it happened)" : $"{days} days on {heard.Name}, {Map.Distance(heard.Centre, place.Centre) / 1000:0.0} km from {place.Name}, has heard of it and counts the player's word for {_realm.WordCounts(heard, _self):P0}; {Know()} of {_realm.Places.Count(p => p.Living)} villages know ({first} the day it happened), none counts it twice");
                    if (heard != null) { To(heard.Centre); await Frames(5); Open("muster"); await Snap("06-heard-of-in-another-village"); ClosePage(); }
                    return;
                }
            }
            GD.Print("folk --   nobody would go against any trolls");
        }
        // Rough stone into blocks, by their own hand and a neighbour's, and ground that is taken.
        async Task PlayStone()
        {
            var place = _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); To(place.Centre); await Frames(5); while (_self!.DayLeft(_realm.Day) < 0.9 || _frame.Hour != 11) Hour();
            _self.Take(Ware.Stone, 8); if (_self.Has(Ware.Tool) < 1) _self.Take(Ware.Tool, 1); _realm.Bring(_self, 2000); Open("mine"); await Snap("00i-rough-stone"); int had = _self.Has(Stuff.Block); FolkDo("folk:dress"); FolkDo("folk:dress"); int own = _self.Has(Stuff.Block) - had;
            long coins = _self.Coins; await AgreeShown("crafts", t => t.Id.StartsWith("dress."), "00i-a-neighbour-dresses-stone-in-the-box"); ClosePage(); int theirs = _self.Has(Stuff.Block) - had - own; Open("mine"); await Snap("00j-blocks"); ClosePage(); Check(own > 0 && theirs > 0, $"dresses {own} blocks in half a day, and a neighbour {theirs} for {coins - _self.Coins} coins");
            string? well = _realm.WhyNotBuild(_self, place.Centre), strip = _realm.Fields.FirstOrDefault(x => x.Family >= 0) is { } x ? _realm.WhyNotBuild(_self, x.At) : "no field"; Check(well != null && strip != null, $"may not build by the well ({well}) or on a strip ({strip})");
            // Ground rent: a patch of squares as near the middle as there is room, a day on, and the page that says what it costs.
            Point[]? patch = null; for (int i = 0; i < 600 && patch == null; i++) { var p = new Point(place.Centre.X + (10 + i * 0.2) * Math.Cos(i * 2.4), place.Centre.Y + (10 + i * 0.2) * Math.Sin(i * 2.4)); var all = Enumerable.Range(0, 16).Select(k => new Point(Math.Round(p.X / 2) * 2 + 1 + 2 * (k % 4), Math.Round(p.Y / 2) * 2 + 1 + 2 * (k / 4))).ToArray(); if (all.All(c => _realm.WhyNotBuild(_self, c) == null && _realm.GroundRent(c) > 0)) patch = all; }
            Check(patch != null, "there is room to build inside the village"); if (patch == null) return; To(patch[0]); await Frames(5); long purse = _self.Coins; _realm.SetBuilt(_self, patch); for (int h = 0; h < 72; h++) Hour(); var stead = _realm.SteadOf(_self);
            Check(stead is { Rent: > 0 } && _self.Coins < purse, $"16 squares {Map.Distance(patch[0], place.Centre):0} m from the well of {place.Name} cost {stead?.Rent:0.00} a day, {purse - _self.Coins} paid in three days"); Open("mine"); await Snap("00k-ground-rent"); ClosePage(); _realm.SetBuilt(_self, Array.Empty<Point>());
            // The land names the household in words, so one whose name no neighbour shares: two Hale families in one village cannot be told apart by that.
            // A ring of posts round somebody's house. First with a square left open on the far side: a way round, and a longer one.
            List<Point> Ring(Point home, int far) { var all = new List<Point>(); double cx = Math.Floor(home.X / 2) * 2 + 1, cy = Math.Floor(home.Y / 2) * 2 + 1; for (int y = -far; y <= far; y++) for (int x = -far; x <= far; x++) if (Math.Max(Math.Abs(x), Math.Abs(y)) == far && new Point(cx + 2 * x, cy + 2 * y) is var p && _realm.WhyNotBuild(_self, p) == null) all.Add(p); return all; }
            // What a wall would do, asked of this same land run on by itself: what the land says today may not hold tomorrow, when a neighbour gives ground up and the way round is short again.
            (Hindrance? H, int Down) Ahead(Family f, Point[] wall, Func<Hindrance?, int, bool> enough, int days = 1)
            {
                var kept = Keeping.Read(Keeping.Write(new Kept { Land = _frames, You = _self })); var a = kept.Land.Realm; a.SetBuilt(kept.You!, wall); Hindrance? h = null;
                for (int d = 0; d < days; d++) { kept.Land.Skip(24); h = a.Hindered(kept.You!, f.Id); if (enough(h, d)) break; }
                return (h, a.PulledDown(kept.You!).Count);
            }
            Family? fam = null; List<Point> posts = new(); Point gap = default; int asked = 0;
            foreach (var s in _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People))
            {
                foreach (int i in s.Families)
                {
                    var g = _realm.Families[i]; if (g.Gone || g.Members.Count == 0 || s.Families.Count(j => _realm.NameOf(_realm.Families[j]) == _realm.NameOf(g)) > 1) continue;
                    foreach (int far in new[] { 3, 4, 5, 6, 7, 8 })
                    {
                        var ring = Ring(_realm.HomeOf(g), far); if (ring.Count < 4 || asked > 24 || _realm.WouldBeInTheWay(_self, ring.ToArray()) is not { } said || !said.Contains("shut") || !said.Contains(_realm.NameOf(g))) continue;
                        // All round: they pull some of it down the same day and tell the village.
                        asked++; if (Ahead(g, ring.ToArray(), (_, _) => true) is not ({ Told: true, Owed: > 0 }, > 0)) continue;
                        // One square left open on the far side: a longer way, which they bear for some days and then tell the village of.
                        int open1 = 0; foreach (var q in ring.OrderByDescending(p => Map.Distance(p, s.Centre)))
                        {
                            var wall = ring.Where(p => p != q).ToArray(); if (asked > 24 || open1 >= 3 || _realm.WouldBeInTheWay(_self, wall) is not { } w || !w.Contains("further") || !w.Contains(_realm.NameOf(g))) continue;
                            bool asks = false; asked++; open1++; var (h, _) = Ahead(g, wall, (x, d) => { if (d == 0) asks = x is { Told: false, Shut: false, ADay: > 0 }; return !asks || x is not { Told: false }; }, 13);
                            if (asks && h is { Told: true }) { fam = g; posts = ring; gap = q; break; }
                        }
                        if (fam != null) break;
                    }
                    if (fam != null) break;
                }
                if (fam != null) break;
            }
            if (fam == null) { GD.Print($"folk --   no household that a ring of posts would shut in, and that stays to see it ({asked} walls asked about)"); return; }
            Check(true, $"there is a household a ring of posts would shut in ({asked} walls asked about)"); var town = _realm.Places[fam.Place]; var home = _realm.HomeOf(fam);
            var open = posts.Where(p => p != gap).ToArray(); string? warn = _realm.WouldBeInTheWay(_self, open); _realm.SetBuilt(_self, open); int up = open.Length;
            _self.Take(Ware.Bread, 12); To(new Point(home.X + 5, home.Y + 4)); await Frames(5); await Snap("00l-round-a-house"); Check(up == posts.Count - 1 && _realm.SteadOf(_self)?.Cells.Count == up, $"{up} squares built on round the {_realm.NameOf(fam)} family's house in {town.Name}, one left open. Beforehand: {warn}");
            _frames.Skip(23); Hour(); var hind = _realm.Hindered(_self, fam.Id); Open("mine"); await Snap("00m-in-their-way"); ClosePage();
            Check(hind is { Told: false, Shut: false, ADay: > 0 } && fam.GoesRound > 0 && !_realm.Shuns(fam, _self), $"a day on they walk {hind?.Extra:0} m further, lose {fam.GoesRound:P1} of their day, reckon it at {hind?.ADay:0.0} a day and ask");
            for (int d = 0; d < 12 && _realm.Hindered(_self, fam.Id) is { Told: false }; d++) { _frames.Skip(23); Hour(); } hind = _realm.Hindered(_self, fam.Id); Open("mine"); await Snap("00n-told-the-village"); ClosePage();
            string? more = _realm.WhyNotBuild(_self, gap); Check(hind is { Told: true } && _realm.Shuns(fam, _self) && more != null, $"unpaid for {_realm.Day - (hind?.Since ?? 0)} days they have told the village and will not deal; owed {hind?.Owed:0}. More building: {more}");
            // Paid, and the posts taken away again. Then the ring all round.
            long had2 = _self.Coins; await AgreeShown("debts", t => t.Id.StartsWith($"good.{fam.Id}."), "00p-making-good-in-the-box"); ClosePage(); Check(_self.Coins < had2 && _realm.Hindered(_self, fam.Id) is { Owed: < 1 }, $"pays them {had2 - _self.Coins}"); _realm.SetBuilt(_self, Array.Empty<Point>()); _frames.Skip(23); Hour();
            Check(_realm.Hindered(_self, fam.Id) == null && !_realm.Shuns(fam, _self) && fam.GoesRound == 0, "paid and the posts gone, nothing is held against them");
            up = posts.Count; _realm.SetBuilt(_self, posts.ToArray()); _frames.Skip(23); Hour(); hind = _realm.Hindered(_self, fam.Id); var pulled = _realm.PulledDown(_self).ToArray(); int down = pulled.Length, left = _realm.SteadOf(_self)?.Cells.Count ?? 0;
            To(new Point(home.X + 5, home.Y + 4)); await Frames(5); Open("mine"); await Snap("00o-pulled-down"); ClosePage();
            // By now the screen has cleared away what lay there. While that household is owed, nobody in the village will see more go up.
            string? again = pulled.Select(p => _realm.WhyNotBuild(_self, p)).FirstOrDefault(w => w != null); bool barred = down > 0 && pulled.All(p => _realm.WhyNotBuild(_self, p) != null);
            Check(up == posts.Count && down > 0 && left == up - down && hind is { Told: true, Owed: > 0 } && barred, $"all {up} squares built on shuts them in: the same day they pull down {down} and leave {left}, hold {hind?.Owed:0} against the builder{(hind is { Told: true } ? "" : " (the village has not been told)")}, and nothing may go up there again: {again}");
            _realm.MakeGood(_self, fam.Id); _realm.SetBuilt(_self, Array.Empty<Point>()); _realm.ClearedAway(_self);
        }
        // A chest on a floor of one's own: made, filled, locked, kept through being killed, and come for by a hungry neighbour.
        async Task PlayChest()
        {
            var place = _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); To(place.Centre); await Frames(5); while (_self!.DayLeft(_realm.Day) < 0.9 || _frame.Hour != 11) Hour();
            Point[] Nine(Point p) => Enumerable.Range(0, 9).Select(k => new Point(Math.Floor(p.X / 2) * 2 + 1 + 2 * (k % 3 - 1), Math.Floor(p.Y / 2) * 2 + 1 + 2 * (k / 3 - 1))).ToArray();
            Point[]? patch = null; for (int i = 0; i < 900 && patch == null; i++) { var p = new Point(place.Centre.X + (10 + i * 0.2) * Math.Cos(i * 2.4), place.Centre.Y + (10 + i * 0.2) * Math.Sin(i * 2.4)); var all = Nine(p); if (all.All(c => _realm.WhyNotBuild(_self, c) == null) && _realm.WouldBeInTheWay(_self, all) == null) { To(all[4]); await Frames(5); all = Nine(MyPoint); if (all.All(c => _realm.WhyNotBuild(_self, c) == null) && _realm.WouldBeInTheWay(_self, all) == null) patch = all; } }
            Check(patch != null, "there is room for nine squares in the village"); if (patch == null) return; var mid = patch[4]; string? before = _realm.WhyNoChest(_self, MyPoint); _realm.SetBuilt(_self, patch);
            _self.Take(Ware.Plank, Realm.PlanksForAChest); if (_self.Has(Ware.Tool) < 1) _self.Take(Ware.Tool, 1); _self.Take(Ware.Bread, 20); _realm.Bring(_self, 3000);
            Open("mine"); await Snap("00p-a-floor-of-your-own"); FolkDo("folk:chestmake"); var chest = _realm.ChestOf(_self, MyPoint); Check(chest != null && _self.Has(Ware.Plank) == 0 && before != null, $"makes a chest of {Realm.PlanksForAChest} planks in the middle of nine squares {Map.Distance(mid, place.Centre):0} m from the well of {place.Name}. Before the floor was there: {before}"); if (chest == null) return;
            long coins = _self.Coins; FolkDo("folk:chestcoins:1"); FolkDo($"folk:chestin:{(int)Ware.Bread}"); Check(chest.Coins == coins && _self.Coins == 0 && chest.Has(Ware.Bread) == 20 && _self.Has(Ware.Bread) == 0 && _realm.Within(chest) == 1, $"puts {chest.Coins} coins and {chest.Has(Ware.Bread)} bread in it: {chest.Weight:0} kg, {_realm.Within(chest):P0} walled round, {_realm.Hard(chest):P0} of tries by night would fail");
            Open("mine"); await Snap("00q-in-the-chest"); FolkDo("folk:chestcoins:-1"); var offer = _realm.LockOffer(_self, MyPoint); double open = _realm.Hard(chest); await AgreeShown("crafts", t => t.Id.StartsWith("chestlock."), "00r-a-lock-agreed-with-the-smith"); Open("mine"); FolkDo("folk:chestcoins:1");
            Check(offer == null || chest.Locked && _realm.Hard(chest) > open, offer == null ? "no smith here has iron to spare for a lock" : $"{_realm.Souls[offer.Value.Who].Name} the smith fits a lock for {offer.Value.Price}: {_realm.Hard(chest):P0} of tries would fail now"); Open("mine"); await Snap("00r-locked");
            // Killed beside it: everything on them falls, nothing in it.
            _self.Take(Ware.Meat, 3); _realm.Bring(_self, 40); long kept = chest.Coins; var spill = _realm.Fall(_self, MyPoint, Falls.Everything, true);
            Check(spill != null && _self.Coins == 0 && _self.Has(Ware.Meat) == 0 && chest.Coins == kept && chest.Has(Ware.Bread) == 20, $"struck down they drop {spill?.Coins} coins and {spill?.Has(Ware.Meat)} meat; the chest still holds {chest.Coins} coins and {chest.Has(Ware.Bread)} bread"); Open("mine"); await Snap("00s-struck-down-chest-kept");
            ClosePage(); FolkDo("folk:chestcoins:-1"); _frames.Skip(24 * 6); Hour(); Check(chest.Has(Ware.Bread) < 20, $"six days on {chest.Has(Ware.Bread)} of the 20 bread are still good");
            // The walls taken away and the keeper gone: the chest stands in the open with bread in it until somebody wants it enough.
            _realm.SetBuilt(_self, new[] { mid }); int near = place.Families.Select(i => _realm.Families[i]).Count(f => !f.Gone && f.Members.Count > 0 && Map.Distance(_realm.HomeOf(f), mid) < 80); _realm.Bring(_self, 2000);
            Check(_realm.Within(chest) == 0 && near > 0, $"with the other squares gone it stands in the open; {near} households live within 80 m. {_realm.Hard(chest):P0} of tries would fail"); int tried = _realm.ChestsRifled + _realm.ChestsSmashed, days = 0;
            for (; days < 3 * World.DaysPerYear && _realm.ChestsRifled + _realm.ChestsSmashed == tried; days += 2) { if (chest.Has(Ware.Bread) < 20) { _self.Take(Ware.Bread, 30); _realm.PutIn(_self, mid, Ware.Bread, 30); } _self.Take(Ware.Bread, 4 - Math.Min(4, _self.Has(Ware.Bread))); _frames.Skip(48); }
            Hour(); To(mid); await Frames(5); Open("mine"); await Snap("00t-somebody-came-for-it"); ClosePage();
            // Only somebody hungry who knows of it goes for a chest. In a village that eats well it can stand a year.
            if (_realm.ChestsRifled + _realm.ChestsSmashed == tried) GD.Print($"folk --   after {days} days in the open nobody near was hungry enough to go for it");
            else Check(chest.Word != "", $"after {days} days in the open: {chest.Word}");
        }
        // A hut of real pieces, and the land told where its walls are: a floor is walked over, walls are gone round, a doorway is gone through.
        async Task PlayWalls()
        {
            var place = _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var c = place.Centre; Point? found = null;
            for (int i = 1; i < 900 && found == null; i++) { var p = new Point(c.X + Math.Cos(i * 0.7) * (24 + i * 0.4), c.Y + Math.Sin(i * 0.7) * (24 + i * 0.4)); var q = new Point(Math.Round(p.X / 2) * 2, Math.Round(p.Y / 2) * 2); if (!_houses.OnPlot(q, 12) && !_realm.ByWater(q) && place.Streets.Knows(q) && Enumerable.Range(0, 100).All(k => place.Streets.Knows(new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) && _realm.WhyNotBuild(_self!, new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) == null)) found = q; }
            Check(found != null, "there is open ground by the village for a hut"); if (found == null) return; var spot = found.Value; var at = Main.V(spot); To(new Point(spot.X - 1, spot.Y - 6)); await Frames(5);
            Point a = new(spot.X + 1, spot.Y - 5), b = new(spot.X + 1, spot.Y + 5); double Across() => TownPlan.Length(place.Streets.Way(a, b)); double open = Across();
            var (up, refused) = Hut(at.X, at.Z); TellBuilt(); await Frames(5); var st = _realm.SteadOf(_self!); var cells = st?.Cells.ToArray() ?? Array.Empty<Point>();
            var floor = new[] { new Point(spot.X - 1, spot.Y - 1), new Point(spot.X + 1, spot.Y - 1), new Point(spot.X - 1, spot.Y + 1), new Point(spot.X + 1, spot.Y + 1) }; Point door = floor[0], step = new(spot.X - 1, spot.Y - 3);
            Check(up > 20 && st is { Said: true } && floor.All(cells.Contains), $"a hut of {up} pieces goes up ({refused} refused) on {cells.Length} squares {Map.Distance(spot, c):0} m from the well of {place.Name}, and the land is told where its walls stand"); if (st == null) return; double told = Across();
            var all = floor.SelectMany(f => new[] { new Point(f.X + 2, f.Y), new Point(f.X - 2, f.Y), new Point(f.X, f.Y + 2), new Point(f.X, f.Y - 2) }.Where(q => !floor.Contains(q)).Select(q => (f, q))).ToArray(); var byHand = all.Where(e => e != (door, step)).ToArray();
            // Where the walls stand is worked out from the pieces themselves, as the game will tell it.
            var walls = Lots.Shut(_built.Lots.All); Check(walls.Length == byHand.Length && walls.All(e => byHand.Contains(e) || byHand.Contains((e.B, e.A))), $"worked out from its pieces the hut has {walls.Length} walls at ground level, and the doorway is not one of them");
            // Told nothing of walls, every square counts as one; told there are none, it is only floor to walk over.
            _realm.SetBuilt(_self!, cells); double solid = Across(); _realm.SetBuilt(_self!, cells, Array.Empty<(Point, Point)>()); double floors = Across(); _realm.SetBuilt(_self!, cells, walls); double walled = Across();
            Check(Math.Abs(open - 10) < 0.5 && Math.Abs(floors - open) < 0.5 && walled > floors + 0.5 && solid >= walled && Math.Abs(told - walled) < 0.05, $"10 m across where the hut stands: {open:0.0} m before; {told:0.0} m as the game tells it; {solid:0.0} m round it while every square counts as a wall; {floors:0.0} m told it is floor only; {walled:0.0} m with its {walls.Length} walls and a doorway told");
            double inside = TownPlan.Length(place.Streets.Way(a, new Point(spot.X + 1, spot.Y + 1))); Check(inside < 14, $"and {inside:0.0} m from outside to the far corner inside, by the doorway");
            // A chest in it: walled in by how much of the way round its room is wall.
            _self!.Take(Ware.Plank, Realm.PlanksForAChest); if (_self.Has(Ware.Tool) < 1) _self.Take(Ware.Tool, 1); _realm.Bring(_self, 800); _me.Teleport(Main.V(floor[3])); await Frames(5); var chest = _realm.MakeChest(_self, floor[3]); if (chest != null) _realm.MoveCoins(_self, floor[3], 800);
            double within = chest == null ? -1 : _realm.Within(chest); Check(chest != null && within is > 0.8 and < 1, $"a chest in the far corner: {within:P0} of the way round its room is wall, {(chest == null ? 0 : _realm.Hard(chest)):P0} of night visits would fail");
            Open("mine"); await Snap("00u-walls-and-a-doorway"); ClosePage(); To(new Point(spot.X - 1, spot.Y - 7)); await Frames(5); await Snap("00v-the-hut");
            _realm.SetBuilt(_self, cells, all); double shut = chest == null ? -1 : _realm.Within(chest); _realm.SetBuilt(_self, cells, Array.Empty<(Point, Point)>()); double bare = chest == null ? -1 : _realm.Within(chest); _realm.SetBuilt(_self, cells, walls);
            Check(shut == 1 && bare == 0, $"with the doorway walled up too {shut:P0}; told it is floor only {bare:P0}");
        }
        // A bar in a hut of one's own: three days of building, ale laid by in a chest, and the village coming for an evening's cheer.
        async Task PlayBar()
        {
            var place = _realm.Places.Where(p => p.Living && p.Market.Seat == p.Id).OrderByDescending(p => p.People).First(); var c = place.Centre; Point? found = null;
            for (int i = 1; i < 900 && found == null; i++) { var p = new Point(c.X + Math.Cos(i * 0.7) * (24 + i * 0.4), c.Y + Math.Sin(i * 0.7) * (24 + i * 0.4)); var q = new Point(Math.Round(p.X / 2) * 2, Math.Round(p.Y / 2) * 2); if (!_houses.OnPlot(q, 12) && !_realm.ByWater(q) && place.Streets.Knows(q) && Enumerable.Range(0, 100).All(k => place.Streets.Knows(new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) && _realm.WhyNotBuild(_self!, new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) == null)) found = q; }
            Check(found != null, "there is open ground by the market village for a hut"); if (found == null) return; var spot = found.Value; var at = Main.V(spot); To(new Point(spot.X - 1, spot.Y - 6)); await Frames(5); var me = _self!;
            var (up, _) = Hut(at.X, at.Z); TellBuilt(); await Frames(5); var floor = new[] { new Point(spot.X - 1, spot.Y - 1), new Point(spot.X + 1, spot.Y - 1), new Point(spot.X - 1, spot.Y + 1), new Point(spot.X + 1, spot.Y + 1) }; void Stand(Point p) { _me.Teleport(Main.V(p)); _realm.Drink(me, p); }
            void Day(Point p) { if (me.Has(Ware.Bread) < 6) me.Take(Ware.Bread, 12); Stand(p); _frames.Skip(24); }
            // The bar: planks, pots and a tool, and days of work.
            Stand(floor[0]); await Frames(5); while (me.DayLeft(_realm.Day) < 0.9 || _frame.Hour != 11) Hour(); Stand(floor[0]); Open("mine"); string? before = _realm.WhyNoBar(me, MyPoint); await Snap("01f-a-floor-for-a-bar");
            me.Take(Ware.Plank, Realm.PlanksForABar + Realm.PlanksForAChest); me.Take(Ware.Pot, Realm.PotsForABar); if (me.Has(Ware.Tool) < 1) me.Take(Ware.Tool, 1); FolkDo("folk:barmake"); var bar = _realm.BarOf(me, MyPoint);
            Check(up > 20 && bar != null && before != null && me.Has(Ware.Pot) == 0 && !bar.Ready && bar.Done > 0, $"a bar laid out in a hut at {place.Name}: {bar?.Done:0.##} of {Realm.BarDays:0} days done the first day. Before there were planks and pots: {before}"); if (bar == null) return;
            FolkDo("folk:barserve:1"); bool early = bar.Serves; int days = 1; for (; days < 8 && !bar.Ready; days++) { Day(floor[0]); Hour(); Stand(floor[0]); Open("mine"); FolkDo("folk:barwork"); }
            Check(!early && bar.Ready, $"nothing is served over it unfinished; it is finished on day {days}");
            // A chest of ale by it, and cheer at what it goes for there.
            Day(floor[0]); Hour(); Stand(floor[3]); Open("mine"); FolkDo("folk:chestmake"); me.Take(Ware.Ale, 60); int put = _realm.PutIn(me, MyPoint, Ware.Ale, 60); Stand(floor[0]); Open("mine"); FolkDo("folk:barserve:1"); var h = _realm.HostelAt(me, MyPoint);
            Check(put == 60 && _realm.AleBy(bar) == 60 && bar.Serves && h != null && h.CheerAsks == _realm.CheerGoesFor(place), $"60 ale in a chest two steps from the bar; cheer served at {h?.CheerAsks} an evening, what it goes for at {place.Name}"); if (h == null) return;
            for (int d = 0; d < 60 && h.Served < 5; d++) Day(floor[0]);
            Check(h.Served >= 5 && h.Till > 0 && _realm.AleBy(bar) == 60 - h.AleDrawn && h.AleDrawn >= 3, $"{h.Served:0.#} evenings' cheer served by day {_realm.Day}, {h.AleDrawn} ale drawn, {h.Till} coins in the box. {h.Word}");
            Hour(); Stand(floor[0]); await Frames(5); Open("mine"); await Snap("01g-cheer-is-served"); ClosePage();
            // Far too dear: nobody comes, and the keeper is told what anybody there could tell them.
            int usual = h.CheerAsks; _realm.SetCheerPrice(me, MyPoint, usual * 10); Day(floor[0]); Day(floor[0]); Hour(); Stand(floor[0]); await Frames(5); Open("mine"); await Snap("01h-nobody-came");
            Check(h.Word.StartsWith("Nobody came to your bar."), $"at {usual * 10} an evening: {h.Word}"); _realm.SetCheerPrice(me, MyPoint, usual); ClosePage();
            // The ale taken away: nothing more is served.
            Stand(floor[3]); int took = _realm.TakeOut(me, MyPoint, Ware.Ale, 10_000); Day(floor[0]); double served = h.Served; for (int d = 0; d < 6; d++) Day(floor[0]); Check(took > 0 && _realm.AleBy(bar) == 0 && h.Served == served, $"with the {took} ale taken out of the chest nothing was served for six days");
        }
        // An evening's cheer at somebody else's bar, and at a village innkeeper's. A second settler stands in as the keeper of the hut.
        async Task PlayCheer()
        {
            var place = _realm.Places.Where(p => p.Living && p.Market.Seat == p.Id).OrderByDescending(p => p.People).First(); var c = place.Centre; Point? found = null;
            for (int i = 1; i < 900 && found == null; i++) { var p = new Point(c.X + Math.Cos(i * 0.7) * (24 + i * 0.4), c.Y + Math.Sin(i * 0.7) * (24 + i * 0.4)); var q = new Point(Math.Round(p.X / 2) * 2, Math.Round(p.Y / 2) * 2); if (!_houses.OnPlot(q, 12) && !_realm.ByWater(q) && place.Streets.Knows(q) && Enumerable.Range(0, 100).All(k => place.Streets.Knows(new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) && _realm.WhyNotBuild(_self!, new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) == null)) found = q; }
            Check(found != null, "there is open ground by the market village for a hut"); if (found == null) return; var spot = found.Value; var at = Main.V(spot); To(new Point(spot.X - 1, spot.Y - 6)); await Frames(5); var me = _self!;
            var (up, _) = Hut(at.X, at.Z); TellBuilt(); await Frames(5); var cells = _realm.SteadOf(me)?.Cells.ToArray() ?? Array.Empty<Point>(); var walls = Lots.Shut(_built.Lots.All);
            var floor = new[] { new Point(spot.X - 1, spot.Y - 1), new Point(spot.X + 1, spot.Y - 1), new Point(spot.X - 1, spot.Y + 1), new Point(spot.X + 1, spot.Y + 1) }; void Stand(Point p) { _me.Teleport(Main.V(p)); _realm.Drink(me, p); }
            // The hut becomes the keeper's, with a bar in it, ale in a chest, and cheer served at what it goes for there.
            int came = _realm.Day; var keeper = _realm.Settle(1000); _realm.SetBuilt(me, Array.Empty<Point>()); _realm.SetBuilt(keeper, cells, walls); keeper.Take(Ware.Plank, Realm.PlanksForABar + Realm.PlanksForAChest); keeper.Take(Ware.Pot, Realm.PotsForABar); if (keeper.Has(Ware.Tool) < 1) keeper.Take(Ware.Tool, 1);
            void Day(Point p) { if (me.Has(Ware.Bread) < 6) me.Take(Ware.Bread, 12); if (keeper.Has(Ware.Bread) < 6) keeper.Take(Ware.Bread, 12); Stand(p); _realm.Drink(keeper, floor[3]); _frames.Skip(24); }
            _realm.Bring(me, 1000); Day(floor[1]); _realm.Drink(keeper, floor[3]); var bar = _realm.MakeBar(keeper, floor[0]); for (int d = 0; d < 8 && bar is { Ready: false }; d++) { Day(floor[1]); _realm.WorkOnBar(keeper, floor[0]); }
            Day(floor[1]); bool chest = _realm.MakeChest(keeper, floor[3]) != null; keeper.Take(Ware.Ale, 40); int put = _realm.PutIn(keeper, floor[3], Ware.Ale, 40); bool serves = _realm.ServeCheer(keeper, floor[0], true); var h = _realm.HostelAt(keeper, floor[0]);
            Check(up > 20 && bar is { Ready: true } && chest && put == 40 && serves && h != null, $"somebody else keeps a hut at {place.Name} with a bar, {put} ale laid by, and cheer at {h?.CheerAsks} an evening"); if (h == null || bar == null) return;
            // Days without company: the want of it grows as a villager's does, and past one the work goes heavier.
            double early = me.CheerDue; for (int d = 0; d < 20 && me.CheerDue <= 1.05; d++) Day(floor[1]);
            Check(early > 0 && early < 1 && me.CheerDue > 1 && Realm.Heart(me) < 1, $"after {_realm.Day - came} days here the newcomer's want of an evening's cheer has grown from {early:0.00} to {me.CheerDue:0.00}; their work goes {(1 - Realm.Heart(me)) * 100:0.0}% heavier");
            // At the bar: the offer, refused at another price, paid into the box less the village's dues, and the want is one less. One evening a day.
            Hour(); Stand(floor[0]); _realm.Drink(keeper, floor[3]); await Frames(5); Open("mine"); var o = _realm.CheerAt(me, MyPoint); await Snap("01l-an-evening-to-be-had"); long coins = me.Coins, till = h.Till, box = place.Treasury; int price = h.CheerAsks; long dues = (long)(price * place.Dues); double due = me.CheerDue;
            Open("evening"); FolkDo($"want:cheer.{price + 1}"); FolkDo($"shake:{_box?.Stamp}"); bool refused = me.Coins == coins; Agree("evening", t => t.Id == $"cheer.{price}"); ClosePage(); var after = _realm.CheerAt(me, MyPoint);
            Check(o is { Free: true, Bar: not null } && refused && me.Coins == coins - price && h.Till == till + price - dues && place.Treasury == box + dues && System.Math.Abs(me.CheerDue - (due - 1)) < 1e-6 && after is { Free: false }, $"refused at {price + 1}; at {price} the guest pays {coins - me.Coins}, {h.Till - till} into the box and {place.Treasury - box} to {place.Name}; the want falls from {due:0.00} to {me.CheerDue:0.00}. {o?.Why} Asked again: {after?.Why}");
            Open("mine"); await Snap("01m-had-for-today"); ClosePage();
            // The day after the keeper reads of it.
            double served = h.Served; Day(floor[1]); Check(h.Served >= served + 1 && h.Word.Contains("Your bar served"), $"the keeper reads: {h.Word}");
            // At a village innkeeper's, if any in the land has ale to serve.
            int inns = 0, dry = 0; Family? inn = null; foreach (var s in _realm.Places.Where(p => p.Living)) foreach (int i in s.Families) { var f = _realm.Families[i]; if (f.Gone || !f.Members.Exists(k => _realm.Souls[k].Calling == Job.Innkeeper)) continue; inns++; if (_realm.CheerAt(me, _realm.HomeOf(f)) is { Bar: null, Free: true } x && x.Family == f.Id) inn ??= f; else dry++; }
            if (inn == null) { Check(inns > 0, $"of {inns} village innkeepers in the land none has ale to serve an evening's cheer today"); return; }
            var home = _realm.HomeOf(inn); Hour(); Stand(home); await Frames(20); Open("mine"); var v = _realm.CheerAt(me, MyPoint); await Snap("01n-at-a-village-inn"); coins = me.Coins; long had = inn.Coins; float ale = inn.Stock[(int)Ware.Ale]; if (v is { }) { Agree($"trade:{inn.Id}", t => t.Id == "evening"); await Quick("01o-an-evening-agreed-with-the-innkeeper"); }
            Check(v is { Free: true } && me.Coins == coins - v.Value.Price && inn.Coins > had && inn.Stock[(int)Ware.Ale] < ale, $"of {inns} village innkeepers {inns - dry} have ale to serve; at the {_realm.NameOf(inn)} family's the guest pays {coins - me.Coins}, they get {inn.Coins - had}, and {ale - inn.Stock[(int)Ware.Ale]:0.00} of their ale is drunk");
            ClosePage();
        }
        // A door in the doorway of the hut: it shuts the room, takes a lock, is forced, broken in and mended.
        async Task PlayDoor()
        {
            var place = _realm.Places.Where(p => p.Living && p.Market.Seat == p.Id).OrderByDescending(p => p.People).First(); var c = place.Centre; Point? found = null;
            for (int i = 1; i < 900 && found == null; i++) { var p = new Point(c.X + Math.Cos(i * 0.7) * (24 + i * 0.4), c.Y + Math.Sin(i * 0.7) * (24 + i * 0.4)); var q = new Point(Math.Round(p.X / 2) * 2, Math.Round(p.Y / 2) * 2); if (!_houses.OnPlot(q, 12) && !_realm.ByWater(q) && place.Streets.Knows(q) && Enumerable.Range(0, 100).All(k => place.Streets.Knows(new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) && _realm.WhyNotBuild(_self!, new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) == null)) found = q; }
            Check(found != null, "there is open ground by the market village for a hut"); if (found == null) return; var spot = found.Value; var at = Main.V(spot); To(new Point(spot.X - 1, spot.Y - 6)); await Frames(5); var me = _self!;
            var (up, _) = Hut(at.X, at.Z); TellBuilt(); await Frames(5); var cells = _realm.SteadOf(me)?.Cells.ToArray() ?? Array.Empty<Point>(); var walls = Lots.Shut(_built.Lots.All); var doors = Realm.DoorsIn(_built.Lots.All);
            var floor = new[] { new Point(spot.X - 1, spot.Y - 1), new Point(spot.X + 1, spot.Y - 1), new Point(spot.X - 1, spot.Y + 1), new Point(spot.X + 1, spot.Y + 1) }; void Stand(Point p) { _me.Teleport(Main.V(p)); _realm.Drink(me, p); }
            // The doorway as the land knew it until now: open ground. Then with the door piece that stands in it.
            _realm.SetBuilt(me, cells, walls); double gap = _realm.Walled(me, floor[0]); _realm.SetBuilt(me, cells, walls, doors); double shut = _realm.Walled(me, floor[0]);
            Check(up > 20 && doors.Length == 1 && gap < 0.99 && shut > 0.99 && !walls.Any(w => w == doors[0] || w == (doors[0].B, doors[0].A)), $"the hut of {up} pieces has {doors.Length} door at ground level; with it counted the room is walled {shut:P0}, as open ground {gap:P0}"); if (doors.Length == 0) return;
            var mid = new Point((doors[0].A.X + doors[0].B.X) / 2, (doors[0].A.Y + doors[0].B.Y) / 2); var inside = floor.OrderBy(p => Map.Distance(p, mid)).First(); var chestAt = floor.OrderByDescending(p => Map.Distance(p, mid)).First();
            // A chest in the far corner with coins in it, and a lock on the door.
            Stand(chestAt); await Frames(5); while (me.DayLeft(_realm.Day) < 0.9 || _frame.Hour != 11) Hour(); Stand(chestAt); me.Take(Ware.Plank, Realm.PlanksForAChest); if (me.Has(Ware.Tool) < 1) me.Take(Ware.Tool, 1); me.Take(Ware.Bread, 12); _realm.Bring(me, 3000);
            var chest = _realm.MakeChest(me, chestAt); Check(chest != null, "a chest in the far corner"); if (chest == null) return; _realm.MoveCoins(me, chestAt, 300); double open = _realm.Hard(chest);
            Stand(mid); await Frames(20); Open("mine"); await Snap("01h-a-door-of-your-own"); var door = _realm.DoorOf(me, MyPoint); var offer = _realm.DoorLockOffer(me, MyPoint); long had = me.Coins; Agree("crafts", t => t.Id.StartsWith("doorlock.")); Open("mine");
            Check(door != null && (offer == null || door.Locked && me.Coins == had - offer.Value.Price && _realm.LockedIn(me, chestAt) && _realm.Hard(chest) > open), offer == null ? "no smith here has iron to spare for a lock on the door" : $"{_realm.Souls[offer.Value.Who].Name} the smith fits a lock to the door for {offer.Value.Price}; the chest behind it is {_realm.Hard(chest):P0} safe from a night visit, {open:P0} before"); if (door == null) return;
            Open("mine"); await Snap("01i-a-lock-on-the-door"); ClosePage();
            // A bed let behind the locked door: while the keeper is about the house is open, and whoever comes is let in. Kept for oneself again, it is shut to them.
            if (door.Locked)
            {
                me.Take(Ware.Plank, Realm.PlanksForABed); me.Take(Ware.Cloth, Realm.ClothForABed); Stand(inside); bool bed = _realm.MakeBed(me, inside) != null && _realm.LetBed(me, inside, true); var caller = _realm.Settle(0);
                bool isOpen = _realm.OpenHouse(door) && _realm.OpensTo(door, caller) && !_realm.LockedOut(caller, me, chestAt); Stand(mid); await Frames(10); Open("mine"); await Snap("01i-b-an-open-house"); ClosePage();
                bool isShut = _realm.LetBed(me, inside, false) && !_realm.OpenHouse(door) && !_realm.OpensTo(door, caller) && _realm.OpensTo(door, me) && _realm.LockedOut(caller, me, chestAt);
                Check(bed && isOpen && isShut, $"with a bed let behind the locked door and the keeper about the house is open and a caller is let in ({isOpen}); the bed kept for oneself again, the door is shut to them ({isShut})");
            }
            // Somebody else comes for the chest: nothing without a tool; with one the lock is forced and the chest emptied.
            var thief = _realm.Settle(0); thief.Take(Ware.Bread, 12); thief.Lodges = false; _realm.Drink(thief, mid); var none = _realm.Rifle(thief, chestAt); bool held = !door.Locked || none.What == "" && chest.Coins == 300;
            thief.Take(Ware.Tool, 1); var got = _realm.Rifle(thief, chestAt); Check(held && got.Value == 300 && !door.Locked && !door.Broken, $"a stranger without a tool gets nothing from behind the locked door; with one they force it and take {got.What}. The keeper reads: {door.Word}");
            // The door broken in: the doorway is open ground again until it is mended.
            bool broke = _realm.BreakDoor(thief, mid); double broken = _realm.Walled(me, floor[0]); Stand(mid); await Frames(20); Open("mine"); await Snap("01j-the-door-broken-in");
            me.Spend(Ware.Plank, me.Has(Ware.Plank)); string? noPlank = _realm.WhyNotMend(me, MyPoint); me.Take(Ware.Plank, Realm.PlanksToMendADoor); FolkDo("folk:doormend");
            Check(broke && System.Math.Abs(broken - gap) < 0.001 && noPlank != null && !door.Broken && me.Has(Ware.Plank) == 0 && _realm.Walled(me, floor[0]) > 0.99, $"broken in, the room is walled {broken:P0} again; without a plank: {noPlank} With one it is mended and shuts ({_realm.Walled(me, floor[0]):P0})");
            Open("mine"); await Snap("01k-mended"); ClosePage();
        }
        // A night in somebody else's let bed. There is nobody else playing here, so a second settler stands in as the keeper of the hut.
        async Task PlayGuest()
        {
            var place = _realm.Places.Where(p => p.Living && p.Market.Seat == p.Id).OrderByDescending(p => p.People).First(); var c = place.Centre; Point? found = null;
            for (int i = 1; i < 900 && found == null; i++) { var p = new Point(c.X + Math.Cos(i * 0.7) * (24 + i * 0.4), c.Y + Math.Sin(i * 0.7) * (24 + i * 0.4)); var q = new Point(Math.Round(p.X / 2) * 2, Math.Round(p.Y / 2) * 2); if (!_houses.OnPlot(q, 12) && !_realm.ByWater(q) && place.Streets.Knows(q) && Enumerable.Range(0, 100).All(k => place.Streets.Knows(new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) && _realm.WhyNotBuild(_self!, new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) == null)) found = q; }
            Check(found != null, "there is open ground by the market village for a hut"); if (found == null) return; var spot = found.Value; var at = Main.V(spot); To(new Point(spot.X - 1, spot.Y - 6)); await Frames(5); var me = _self!;
            var (up, _) = Hut(at.X, at.Z); TellBuilt(); await Frames(5); var cells = _realm.SteadOf(me)?.Cells.ToArray() ?? Array.Empty<Point>(); var walls = Lots.Shut(_built.Lots.All);
            var floor = new[] { new Point(spot.X - 1, spot.Y - 1), new Point(spot.X + 1, spot.Y - 1), new Point(spot.X - 1, spot.Y + 1), new Point(spot.X + 1, spot.Y + 1) }; void Stand(Point p) { _me.Teleport(Main.V(p)); _realm.Drink(me, p); }
            // The hut becomes the keeper's, with two beds let at what a bed goes for there.
            var keeper = _realm.Settle(1000); _realm.SetBuilt(me, Array.Empty<Point>()); _realm.SetBuilt(keeper, cells, walls); keeper.Take(Ware.Plank, 2 * Realm.PlanksForABed); keeper.Take(Ware.Cloth, 2); if (keeper.Has(Ware.Tool) < 1) keeper.Take(Ware.Tool, 1); keeper.Take(Ware.Bread, 12);
            _realm.Drink(keeper, floor[3]); bool made = _realm.MakeBed(keeper, floor[0]) != null && _realm.MakeBed(keeper, floor[2]) != null && _realm.LetBed(keeper, floor[0], true) && _realm.LetBed(keeper, floor[2], true); var h = _realm.HostelAt(keeper, floor[0]);
            Check(up > 20 && made && h != null, $"somebody else keeps a hut at {place.Name} with two beds let at {h?.Asks} a night"); if (h == null) return;
            // Standing at one of them: the offer, the price paid into their box less the village's dues, and the bed is the guest's for tonight.
            Stand(floor[0]); await Frames(5); Open("mine"); var o = _realm.LetBedAt(me, MyPoint); await Snap("01c-a-bed-to-be-had"); long coins = me.Coins, till = h.Till, chest = place.Treasury; int price = h.Asks; long dues = (long)(price * place.Dues);
            Open("lodge"); FolkDo($"want:guestbed.{price + 1}"); FolkDo($"shake:{_box?.Stamp}"); bool refused = me.Coins == coins; Agree("lodge", t => t.Id == $"guestbed.{price}"); ClosePage(); var mine = _realm.LetBedAt(me, MyPoint);
            Check(o is { Free: true } && refused && me.Coins == coins - price && h.Till == till + price - dues && place.Treasury == chest + dues && mine is { Free: false }, $"refused at {price + 1}; at {price} the guest pays {coins - me.Coins}, {h.Till - till} into the box and {place.Treasury - chest} to {place.Name}. {mine?.Why}");
            Open("mine"); await Snap("01d-yours-for-tonight"); ClosePage();
            // The night, with the keeper at home.
            me.Take(Ware.Bread, 6); me.Restore(60); int before = h.Guests; Stand(floor[0]); _realm.Drink(keeper, floor[3]); _frames.Skip(24); Hour();
            Check(me.Slept == Night.Bed && me.SleptUnder == h.Id && me.Health == 85 && h.Guests > before, $"the guest slept there and mended {me.Health - 60}: {me.NightWord} The keeper reads: {h.Word}");
            Stand(floor[0]); await Frames(5); await Snap("01e-the-morning");
            // Paid for again, and the keeper takes the bed back before night: the coin comes back whole.
            _realm.Drink(keeper, floor[3]); coins = me.Coins; var again = _realm.LetBedAt(me, MyPoint); bool took = again is { Free: true } && _realm.TakeLetBed(me, MyPoint, again.Value.Price); long paid = coins - me.Coins; bool back = _realm.LetBed(keeper, floor[0], false);
            Check(took ? back && me.Coins == coins && paid > 0 : again is { Free: false }, took ? $"paid {paid} again; the keeper took the bed back and the guest has {me.Coins} coins as before" : $"the bed could not be had the second day: {again?.Why}");
        }
        // Beds let to travellers from a hut of one's own: guests, the box, and somebody hired to keep the house.
        async Task PlayGuests()
        {
            // Whoever means to live by letting beds goes where travellers ask for one and find none, not where there are more inns than guests.
            var place = _realm.Places.Where(p => p.Living && p.Market.Seat == p.Id).OrderByDescending(p => p.Market.Unmet[(int)Ware.Lodging]).ThenByDescending(p => p.People).First(); var c = place.Centre; Point? found = null;
            for (int i = 1; i < 900 && found == null; i++) { var p = new Point(c.X + Math.Cos(i * 0.7) * (24 + i * 0.4), c.Y + Math.Sin(i * 0.7) * (24 + i * 0.4)); var q = new Point(Math.Round(p.X / 2) * 2, Math.Round(p.Y / 2) * 2); if (!_houses.OnPlot(q, 12) && !_realm.ByWater(q) && place.Streets.Knows(q) && Enumerable.Range(0, 100).All(k => place.Streets.Knows(new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) && _realm.WhyNotBuild(_self!, new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) == null)) found = q; }
            Check(found != null, "there is open ground by the market village for a hut"); if (found == null) return; var spot = found.Value; var at = Main.V(spot); To(new Point(spot.X - 1, spot.Y - 6)); await Frames(5); var me = _self!;
            var (up, _) = Hut(at.X, at.Z); TellBuilt(); await Frames(5); var floor = new[] { new Point(spot.X - 1, spot.Y - 1), new Point(spot.X + 1, spot.Y - 1), new Point(spot.X - 1, spot.Y + 1), new Point(spot.X + 1, spot.Y + 1) }; void Stand(Point p) { _me.Teleport(Main.V(p)); _realm.Drink(me, p); }
            // Three beds: one kept, two let at what a bed goes for there.
            Stand(floor[3]); await Frames(5); while (me.DayLeft(_realm.Day) < 0.9 || _frame.Hour != 11) Hour(); me.Take(Ware.Plank, 3 * Realm.PlanksForABed); me.Take(Ware.Cloth, 3); if (me.Has(Ware.Tool) < 1) me.Take(Ware.Tool, 1);
            foreach (int k in new[] { 3, 0, 2 }) { Stand(floor[k]); Open("mine"); FolkDo("folk:bedmake"); } Stand(floor[0]); await Frames(3); Open("mine"); await Snap("00z-a-bed-of-your-own"); string? far = _realm.WhyNotLet(me, new Point(spot.X + 40, spot.Y)); FolkDo("folk:bedlet:1"); Stand(floor[2]); Open("mine"); FolkDo("folk:bedlet:1");
            var h = _realm.HostelAt(me, MyPoint); Check(up > 20 && _realm.OwnBeds.Count == 3 && h != null && _realm.BedsLet(h) == 2 && far != null, $"three beds in a hut at {place.Name} ({place.People} people), two let at {h?.Asks} a night, what a bed goes for there"); if (h == null) return;
            // At home: travellers come, and their coin lies in the box.
            for (int d = 0; d < 90 && h.Guests < 2; d++) { if (me.Has(Ware.Bread) < 6) me.Take(Ware.Bread, 12); Stand(floor[3]); _frames.Skip(24); }
            Check(h.Guests >= 2 && h.Till > 0 && me.Slept == Night.Home && _realm.SleepsAt(me)?.Let == false, $"{h.Guests} travellers by day {_realm.Day}, {h.Till} coins in the box; the keeper sleeps in the bed they kept. {h.Word}");
            Hour(); Stand(floor[0]); await Frames(5); Open("mine"); await Snap("01a-a-bed-let"); long till = h.Till, purse = me.Coins; FolkDo("folk:bedbox:-1"); Check(me.Coins == purse + till && h.Till == 0, $"the box emptied: {till} coins");
            // What the bed is like counts: under the hut's roof nearly a whole night's lodging each, with the roof gone a good deal less, and travellers pay for as much.
            {
                var st = _realm.SteadOf(me); var cells = st?.Cells.ToArray() ?? Array.Empty<Point>(); var walls = Lots.Shut(_built.Lots.All); var doors = Realm.DoorsIn(_built.Lots.All); var roofs = Realm.RoofsIn(_built.Lots.All); var let = _realm.OwnBeds.Where(b => b.Let).ToList();
                double under = let.Sum(_realm.Shelters); Stand(floor[3]); _frames.Skip(24); double put = h.Lodging; _realm.SetBuilt(me, cells, walls, doors, Array.Empty<Point>()); double bare = let.Sum(_realm.Shelters); Stand(floor[3]); _frames.Skip(24); double less = h.Lodging;
                Check(let.Count == 2 && under > 1.6 && Math.Abs(put - under) < 0.01 && bare < under - 0.3 && Math.Abs(less - bare) < 0.01, $"two let beds under the hut's roof are {under:0.00} nights' lodging; with the roof gone the same beds are {bare:0.00}, and that is all the market is offered");
                Hour(); Stand(floor[0]); await Frames(5); Open("mine"); await Snap("01t-a-bed-under-open-sky"); ClosePage(); _realm.SetBuilt(me, cells, walls, doors, roofs);
            }
            // Away, the door stays shut. Somebody hired keeps the house out of the box.
            var off = new Point(spot.X + 600, spot.Y); int came = h.Guests; for (int d = 0; d < 3; d++) { if (me.Has(Ware.Bread) < 6) me.Take(Ware.Bread, 12); Stand(off); _frames.Skip(24); } came = h.Guests; bool shut = !_realm.DoorKept(h);
            for (int d = 0; d < 20; d++) { if (me.Has(Ware.Bread) < 6) me.Take(Ware.Bread, 12); Stand(off); _frames.Skip(24); } Check(shut && h.Guests == came, "twenty days away with nobody at the door: no guests");
            Stand(floor[0]); Open("mine"); int asks = _realm.HostAsks(h); long had = me.Coins, was = h.Till; FolkDo("folk:bedbox:1"); Agree("hands", t => t.Id.StartsWith($"host.{h.Id}.")); Open("mine"); for (int i = 0; i < 7; i++) FolkDo("folk:bedbox:1"); Check(h.Host >= 0 && h.Till - was == Math.Min(800, had) && me.Coins == had - (h.Till - was), $"{(h.Host >= 0 ? _realm.Souls[h.Host].Name : "nobody")} keeps the house for {h.Wage} a day (asked about {asks}); {h.Till} coins put in the box for it");
            // (Where a village has more inns than guests one comes in a month, not in a week: a friend with a purse stands the host's pay until then.)
            Settler? backer = null;
            for (int d = 0; d < 60 && h.Guests <= came; d++) { if (me.Has(Ware.Bread) < 6) me.Take(Ware.Bread, 12); Stand(off); _frames.Skip(24); if (h.Host >= 0 && h.Till < 3 * h.Wage) { Stand(floor[0]); if (me.Coins < 500) { backer ??= _realm.Settle(3000); _realm.Drink(backer, floor[0]); _realm.GiveCoins(backer, me, 500 - me.Coins); } _realm.MoveTakings(me, floor[0], Math.Min(me.Coins, 500)); } }
            Check(h.Guests > came && h.Host >= 0, $"with the keeper 600 m off, travellers were let in on {h.Guests - came} more night(s), at {h.Asks} a night against {h.Wage} a day for the host. {h.Word}"); Hour(); Stand(floor[0]); await Frames(5); Open("mine"); await Snap("01b-somebody-keeps-the-house"); ClosePage();
        }
        // A bed and a hearth in a hut of one's own: nights at home through a winter, with and without a fire.
        async Task PlayBed()
        {
            var place = _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var c = place.Centre; Point? found = null;
            for (int i = 1; i < 900 && found == null; i++) { var p = new Point(c.X + Math.Cos(i * 0.7) * (24 + i * 0.4), c.Y + Math.Sin(i * 0.7) * (24 + i * 0.4)); var q = new Point(Math.Round(p.X / 2) * 2, Math.Round(p.Y / 2) * 2); if (!_houses.OnPlot(q, 12) && !_realm.ByWater(q) && place.Streets.Knows(q) && Enumerable.Range(0, 100).All(k => place.Streets.Knows(new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) && _realm.WhyNotBuild(_self!, new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) == null)) found = q; }
            Check(found != null, "there is open ground by the village for a hut"); if (found == null) return; var spot = found.Value; var at = Main.V(spot); To(new Point(spot.X - 1, spot.Y - 6)); await Frames(5); var me = _self!;
            var (up, _) = Hut(at.X, at.Z); TellBuilt(); await Frames(5); var cells = _realm.SteadOf(me)?.Cells.ToArray() ?? Array.Empty<Point>(); var walls = Lots.Shut(_built.Lots.All); _realm.SetBuilt(me, cells, walls);
            var floor = new[] { new Point(spot.X - 1, spot.Y - 1), new Point(spot.X + 1, spot.Y - 1), new Point(spot.X - 1, spot.Y + 1), new Point(spot.X + 1, spot.Y + 1) }; void Stand(Point p) { _me.Teleport(Main.V(p)); _realm.Drink(me, p); }
            // The bed: planks, cloth, a tool and a quarter of the day.
            Stand(floor[3]); await Frames(5); while (me.DayLeft(_realm.Day) < 0.9 || _frame.Hour != 11) Hour(); Stand(floor[3]); string? before = _realm.WhyNoBed(me, MyPoint); me.Take(Ware.Plank, Realm.PlanksForABed + Realm.PlanksForAHearth); me.Take(Ware.Cloth, Realm.ClothForABed); if (me.Has(Ware.Tool) < 1) me.Take(Ware.Tool, 1);
            Open("mine"); await Snap("00w-a-floor-for-a-bed"); FolkDo("folk:bedmake"); var bed = _realm.BedOf(me, MyPoint); Check(up > 20 && bed != null && before != null && me.Has(Ware.Cloth) == 0, $"a bed made in a hut of {up} pieces with {walls.Length} walls. Before there were planks and cloth: {before}"); if (bed == null) return;
            double walled = _realm.Walled(me, bed.At); int open = _realm.LogsANight(bed); Check(walled is > 0.8 and < 1 && open == 2, $"{walled:P0} of the way round the room is wall; a winter night would take {open} logs on an open fire, {Realm.FireLogs} out of doors");
            // A summer night at home: nobody paid, a wound mended.
            me.Restore(60); long coins = me.Coins; Stand(floor[3]); _frames.Skip(24); Check(me.Slept == Night.Home && me.Health > 60 && me.Coins == coins, $"a night at home mends {me.Health - 60} of a wound and costs nothing: {me.NightWord}");
            // Winter. First without a fire, then with logs, then with a hearth in the room.
            me.Take(Ware.Bread, 40); for (int d = 0; d < 2 * World.DaysPerYear && _realm.Season != 3; d++) { if (me.Has(Ware.Bread) < 6) me.Take(Ware.Bread, 12); Stand(floor[3]); _frames.Skip(24); }
            me.Spend(Ware.Log, me.Has(Ware.Log)); me.Restore(90); Stand(floor[3]); _frames.Skip(24); int cold = 90 - me.Health; string coldWord = me.NightWord; Check(_realm.Season == 3 && me.Slept == Night.Cold && cold is > 0 and < 8, $"winter, no logs: the cold takes {cold} (8 out of doors). {coldWord}");
            me.Take(Ware.Log, 6); Stand(floor[3]); _frames.Skip(24); int burnt = 6 - me.Has(Ware.Log); Check(me.Slept == Night.Home && burnt == open, $"with logs in the pack {burnt} are burnt. {me.NightWord}");
            me.Take(Stuff.Block, Realm.BlocksForAHearth); Stand(floor[1]); while (me.DayLeft(_realm.Day) < 0.5) Hour(); Stand(floor[1]); Open("mine"); FolkDo("folk:hearthmake"); var hearth = _realm.HearthOf(me, MyPoint); int by = _realm.LogsANight(bed); int had = me.Has(Ware.Log);
            while (_frame.Hour != 20) Hour(); int put = hearth == null ? 0 : _realm.FeedHearth(me, hearth, 20, 2);        // a hearth burns the logs put in it and nothing else
            Stand(floor[3]); _frames.Skip(24); Check(hearth != null && put == 2 && had - me.Has(Ware.Log) == 2 && me.Slept == Night.Home && hearth.LitOn >= _realm.Day - 1, $"a hearth of {Realm.BlocksForAHearth} blocks in the room burns the {put} logs put in it at eight and no others. {me.NightWord}");
            Hour(); Stand(floor[3]); await Frames(5); Open("mine"); await Snap("00x-bed-and-hearth"); ClosePage(); Stand(floor[1]); await Frames(5); Open("mine"); await Snap("00y-the-hearth"); ClosePage();
            // The roof. Read off the hut's pieces and told to the land, the room is shut above as well; said to be gone, the same walls spare less and the cold bites deeper.
            var roofs = Realm.RoofsIn(_built.Lots.All); _realm.SetBuilt(me, cells, walls, null, roofs); double under = _realm.Walled(me, bed.At); int underLogs = _realm.LogsANight(bed); double? over = _realm.RoofOver(me, bed.At);
            Stand(floor[3]); await Frames(5); Open("mine"); await Snap("01o-under-a-roof"); ClosePage();
            _realm.SetBuilt(me, cells, walls, null, Array.Empty<Point>()); double bare = _realm.Walled(me, bed.At); int bareLogs = _realm.LogsANight(bed);
            Check(roofs.Length >= 4 && over > 0.99 && under > walled && bare < walled && bareLogs > underLogs, $"{roofs.Length} squares of the hut have a roof or a floor over them. Under it the room is {under:P0} shut and a winter night takes {underLogs} log(s) on the hearth; with no roof the same walls make {bare:P0} and {bareLogs} logs");
            int kept = me.Has(Ware.Log); me.Spend(Ware.Log, kept); me.Restore(90); Stand(floor[3]); _frames.Skip(24); int sky = 90 - me.Health; Check(_realm.Season != 3 || me.Slept == Night.Cold && sky > cold, $"winter, no logs, no roof: the cold takes {sky}, against {cold} under the roof. {me.NightWord}");
            Hour(); Stand(floor[3]); await Frames(5); Open("mine"); await Snap("01p-open-to-the-sky"); ClosePage(); _realm.SetBuilt(me, cells, walls, null, roofs); me.Take(Ware.Log, kept);
            // A night away from home in the same winter: a fire in the open takes them all.
            int logs = me.Has(Ware.Log); me.Take(Ware.Log, 3 - Math.Min(3, logs)); logs = me.Has(Ware.Log); Stand(new Point(spot.X + 300, spot.Y)); _frames.Skip(24); Check(me.Slept == Night.Fire && logs - me.Has(Ware.Log) == Realm.FireLogs, $"a winter night 300 m from home burns {logs - me.Has(Ware.Log)} logs in the open");
        }
        // What is built by hand weathers: years on its timber wants planks and the roof lets the weather in, until somebody sees to it.
        async Task PlayWear()
        {
            var place = _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var c = place.Centre; Point? found = null;
            for (int i = 1; i < 900 && found == null; i++) { var p = new Point(c.X + Math.Cos(i * 0.7) * (24 + i * 0.4), c.Y + Math.Sin(i * 0.7) * (24 + i * 0.4)); var q = new Point(Math.Round(p.X / 2) * 2, Math.Round(p.Y / 2) * 2); if (!_houses.OnPlot(q, 12) && !_realm.ByWater(q) && place.Streets.Knows(q) && Enumerable.Range(0, 100).All(k => place.Streets.Knows(new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) && _realm.WhyNotBuild(_self!, new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) == null)) found = q; }
            Check(found != null, "there is open ground by the village for a hut"); if (found == null) return; var spot = found.Value; var at = Main.V(spot); To(new Point(spot.X - 1, spot.Y - 6)); await Frames(5); var me = _self!;
            var (up, _) = Hut(at.X, at.Z); TellBuilt(); await Frames(5); var cells = _realm.SteadOf(me)?.Cells.ToArray() ?? Array.Empty<Point>(); var walls = Lots.Shut(_built.Lots.All); var roofs = Realm.RoofsIn(_built.Lots.All); int timber = Realm.TimberIn(_built.Lots.All);
            _realm.SetBuilt(me, cells, walls, null, roofs, timber); var st = _realm.SteadOf(me); var home = new Point(spot.X + 1, spot.Y + 1); void Stand(Point p) { _me.Teleport(Main.V(p)); _realm.Drink(me, p); }
            Stand(home); await Frames(5); double tight = _realm.Walled(me, home); Check(up > 20 && st is { Timber: > 50, Worn: 0 } && _realm.Leaks(me) == 0, $"a hut of {up} pieces has {timber} planks in it; new, its room is {tight:P0} shut"); if (st == null) return;
            // Four years with nobody seeing to it. Whoever plays is away and looks after themselves.
            me.Lodges = true; _frames.Skip(24 * World.DaysPerYear * 4); me.Lodges = false; Stand(home); do Hour(); while (_frame.Hour != 11); Stand(home); await Frames(5);
            double leaks = _realm.Leaks(me), slack = _realm.Walled(me, home), worn = st.Worn; Check(worn > timber * 0.15 && leaks > 0.3 && slack < tight, $"four years on, {worn:0.#} of its {timber} planks are spoiled; the roof lets in {leaks:P0} of the weather and the room is {slack:P0} shut");
            me.Spend(Ware.Plank, me.Has(Ware.Plank)); string? none = _realm.WhyNotPatch(me, MyPoint); me.Take(Ware.Plank, (int)worn + 2); if (me.Has(Ware.Tool) < 1) me.Take(Ware.Tool, 1); Open("mine"); await Snap("01q-the-roof-lets-the-weather-in");
            // Somebody from the village does part of it for their day's asking, with the keeper's planks.
            var offer = _realm.PatchOffer(me, MyPoint); long purse = me.Coins; double wornThen = st.Worn; int hired = 0; if (offer is { } o) { Agree("crafts", t => t.Id.StartsWith("patch.")); ClosePage(); hired = o.Planks; }
            Check(offer != null && hired > 0 && Math.Abs(st.Worn - (wornThen - hired)) < 1e-6 && me.Coins == purse - (offer?.Price ?? 0), offer is { } got ? $"{_realm.Souls[got.Who].Name} leaves other work for the day and sets {got.Planks} of the planks for {got.Price} coins" : "nobody in the village would come");
            await Frames(5); Open("mine"); await Snap("01r-somebody-from-the-village");
            // Seeing to it: planks, a tool and days of work.
            int had = me.Has(Ware.Plank), first = 0, days = 0; for (; days < 30 && st.Worn >= 1; days++) { if (me.Has(Ware.Bread) < 6) me.Take(Ware.Bread, 12); Stand(home); Open("mine"); for (int k = 0; k < 4; k++) { double w = st.Worn; FolkDo("folk:patch"); if (days == 0 && k == 0) first = (int)Math.Round(w - st.Worn); } if (days == 0) { await Frames(5); Open("mine"); await Snap("01s-planks-set"); } _frames.Skip(24); }
            Stand(home); Hour(); Stand(home); await Frames(5); int set = had - me.Has(Ware.Plank);
            Check(none != null && first is > 0 and < 4 && st.Worn < 2 && set + hired >= (int)worn - 1 && _realm.Leaks(me) == 0 && _realm.Walled(me, home) > tight - 0.001, $"without planks: {none} With them a spell sets {first}; in {days} days {set} more planks are set by their own hand, the roof is tight and the room {_realm.Walled(me, home):P0} shut again");
            ClosePage();
        }
        // A hut nobody sets a plank in: seven years on it is all but gone, and half a year later it falls in.
        async Task PlayRuin()
        {
            var place = _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var c = place.Centre; Point? found = null;
            for (int i = 1; i < 900 && found == null; i++) { var p = new Point(c.X + Math.Cos(i * 0.7) * (24 + i * 0.4), c.Y + Math.Sin(i * 0.7) * (24 + i * 0.4)); var q = new Point(Math.Round(p.X / 2) * 2, Math.Round(p.Y / 2) * 2); if (!_houses.OnPlot(q, 12) && !_realm.ByWater(q) && place.Streets.Knows(q) && Enumerable.Range(0, 100).All(k => place.Streets.Knows(new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) && _realm.WhyNotBuild(_self!, new Point(q.X - 9 + 2 * (k % 10), q.Y - 9 + 2 * (k / 10))) == null)) found = q; }
            Check(found != null, "there is open ground by the village for a hut"); if (found == null) return; var spot = found.Value; var at = Main.V(spot); To(new Point(spot.X - 1, spot.Y - 6)); await Frames(5); var me = _self!;
            var (up, _) = Hut(at.X, at.Z); TellBuilt(); await Frames(5); var st = _realm.SteadOf(me); var home = new Point(spot.X + 1, spot.Y + 1); void Stand(Point p) { _me.Teleport(Main.V(p)); _realm.Drink(me, p); }
            int timber = st?.Timber ?? 0, pieces = _built.Lots.All.Sum(l => l.Pieces.Count); double first = _realm.DaysToFallIn(me) ?? 0; Check(up > 20 && timber > 50 && Math.Abs(first - 7.5 * World.DaysPerYear) < 1, $"a new hut of {pieces} pieces with {timber} planks in it has {first / World.DaysPerYear:0.#} years before it if nobody sets a plank"); if (st == null) return;
            // What stands in it: a chest with coins, a bed, a hearth, and a bar where a market is held.
            var cells = st.Cells.OrderBy(p => Map.Distance(p, home)).Take(4).ToArray(); void Morning() { do Hour(); while (_frame.Hour != 8); Stand(home); }
            Morning(); me.Take(Ware.Tool, 1); me.Take(Ware.Plank, Realm.PlanksForAChest + Realm.PlanksForABed); me.Take(Ware.Cloth, Realm.ClothForABed); Stand(cells[0]); var chest = _realm.MakeChest(me, cells[0]); long put = _realm.MoveCoins(me, cells[0], 200); me.Take(Ware.Plank, 6); _realm.PutIn(me, cells[0], Ware.Plank, 6); Stand(cells[1]); bool bed = _realm.MakeBed(me, cells[1]) != null;
            Morning(); me.Take(Ware.Plank, Realm.PlanksForAHearth + Realm.PlanksForABar); me.Take(Stuff.Block, Realm.BlocksForAHearth); me.Take(Ware.Pot, Realm.PotsForABar); Stand(cells[2]); bool hearth = _realm.MakeHearth(me, cells[2]) != null; Stand(cells[3]); string? noBar = _realm.WhyNoBar(me, cells[3]); bool bar = _realm.MakeBar(me, cells[3]) != null;
            Check(chest != null && put == 200 && bed && hearth && bar, $"in it stand a chest with {put} coins, a bed, a hearth and a bar{(bar ? "" : $" (no bar: {noBar})")}"); Stand(home); await Frames(5); await Snap("01w-what-stands-inside");
            // Seven years away.
            me.Lodges = true; _frames.Skip(24 * World.DaysPerYear * 7); me.Lodges = false; Stand(home); do Hour(); while (_frame.Hour != 11); Stand(home); await Frames(5);
            double left = _realm.DaysToFallIn(me) ?? -1, leaks = _realm.Leaks(me); Check(left is > 0 and < 70 && leaks > 0.75 && _built.Lots.All.Sum(l => l.Pieces.Count) == pieces, $"seven years on it still stands: {st.Worn:0.#} planks spoiled, the roof lets in {leaks:P0} of the weather, {left:0} days are left");
            Open("mine"); await Snap("01u-about-to-fall-in"); ClosePage();
            // Seventy days more, and it comes down.
            me.Lodges = true; _frames.Skip(24 * 70); me.Lodges = false; Stand(home); do Hour(); while (_frame.Hour != 11); Stand(home); await Frames(10);
            int standing = _built.Lots.All.Sum(l => l.Pieces.Count); Check(me.HomeFellOn >= 0 && standing == 0 && _realm.PulledDown(me).Count == 0 && (_realm.SteadOf(me)?.Cells.Count ?? 0) == 0, $"on day {me.HomeFellOn} it fell in: {pieces - standing} pieces are off the ground, and nothing of it is left to the land");
            Check(_realm.Events.Any(e => e.Text.Contains("has fallen in")), _realm.Events.LastOrDefault(e => e.Text.Contains("has fallen in"))?.Text ?? "the land was not told");
            Open("mine"); await Snap("01v-fallen-in"); ClosePage();
            // What stood in it: bed, hearth and bar are down and lie there; the chest stands in the open.
            var lies = cells.Skip(1).Select(p => _realm.SpillAt(p, 1)).ToArray(); bool chestStands = chest != null && _realm.ChestOf(me, cells[0]) == chest;
            Check(_realm.BedOf(me, cells[1]) == null && _realm.HearthOf(me, cells[2]) == null && _realm.BarOf(me, cells[3]) == null && me.BrokeWithHome == 3 && me.BrokeOn >= me.HomeFellOn, $"{me.BrokeWithHome} things came down with it on day {me.BrokeOn}; {lies.Count(x => x != null)} heaps of what they were made of lie there{(lies[0] is { } l ? $" (where the bed stood: {l.Has(Ware.Plank)} planks, {l.Has(Ware.Cloth)} cloth)" : " (somebody has found them already)")}");
            Check(chestStands && _realm.Hard(chest!) < 0.01, chestStands ? $"the chest stands in the open with {chest!.Coins} of the 200 coins in it, {_realm.Hard(chest):P0} safe from a night visit" : "the chest is gone");
            Stand(cells[1]); await Frames(10); Open("mine"); await Snap("01x-what-is-left"); int had = me.Has(Ware.Plank); FolkDo("folk:takeup"); ClosePage();
            Check(me.Has(Ware.Plank) - had == Realm.PlanksForABed - 1 && me.Has(Ware.Cloth) == Realm.ClothForABed, $"standing where the bed stood they take up {me.Has(Ware.Plank) - had} planks and {me.Has(Ware.Cloth)} cloth");
            // The ground is nobody's now. Whoever takes it into use finds the chest in their way, waits, and then breaks it up.
            if (chest == null) return; for (int d = 0; d < 60 && chest.InWayOf < 0; d++) { me.Lodges = true; _frames.Skip(24); me.Lodges = false; }
            Stand(cells[0]); do Hour(); while (_frame.Hour != 11); Stand(cells[0]); await Frames(10); int inWay = chest.InWayOf, wait = _realm.DaysToClear(chest) ?? -1;
            Check(inWay >= 0 && wait > 30, inWay >= 0 ? $"the {_realm.NameOf(_realm.Families[inWay])} family use the ground the chest stands on since day {chest.InWaySince}: they leave it be for {wait} days more ({chest.Has(Ware.Plank)} planks in it)" : "nobody took the ground into use in sixty days"); if (inWay < 0) return;
            Open("mine"); await Snap("01y-chest-in-their-way"); ClosePage(); var fam = _realm.Families[inWay]; float theirs = fam.Stock[(int)Ware.Plank]; int inIt = chest.Has(Ware.Plank);
            me.Lodges = true; _frames.Skip(24 * (wait + 1)); me.Lodges = false; Stand(cells[0]); do Hour(); while (_frame.Hour != 11); Stand(cells[0]); await Frames(10);
            Check(_realm.ChestOf(me, cells[0]) == null && me.ChestLostOn >= 0, me.ChestLostOn >= 0 ? $"on day {me.ChestLostOn}: {me.ChestLost} ({inIt} planks were in it)" : "the chest still stands");
            Open("mine"); await Snap("01z-chest-broken-up"); ClosePage();
        }
        // A villager's house that stands empty weathers, and after years with nobody in it falls into ruin.
        async Task PlayEmpty()
        {
            var me = _self!; House? ruin = null; Settlement? where = null; int years = 0;
            // A household still without a roof takes a finished house that stands empty rather than go on building.
            {
                House? took = null, begun = null; Family? who = null; int from = -1, days = 0; do Hour(); while (_frame.Hour != 11);
                for (; days < 720 && took == null; days++)
                {
                    var roofless = _realm.Families.Where(f => !f.Gone && !Realm.Roofed(f)).ToDictionary(f => f.Id, f => (f.Home, f.Place)); int was = _realm.GaveUpBuilding + _realm.MovedForAHouse;
                    me.Lodges = true; _frames.Skip(23); me.Lodges = false; Hour();
                    if (_realm.GaveUpBuilding + _realm.MovedForAHouse > was) foreach (var f in _realm.Families) if (!f.Gone && roofless.TryGetValue(f.Id, out var b) && f.Home is { Complete: true } h && h != b.Home) { took = h; begun = b.Home; who = f; from = b.Place; }
                }
                Check(took != null, took != null ? $"after {days} days the {_realm.NameOf(who!)} family, {who!.Members.Count} of them without a roof{(from != who.Place ? $" at {_realm.Places[from].Name}" : "")}, moved into a finished house that stood empty at {_realm.Places[who.Place].Name}{(begun != null ? $" and left the one they had begun, of which {begun.StandingShare:P0} stood" : "")}; in the land {_realm.GaveUpBuilding} households have left a begun house for an empty one and {_realm.MovedForAHouse} have gone to another village for one" : "no household took an empty house in two years");
                if (took != null)
                {
                    void Stand(Point p) { _me.Teleport(Main.V(new Point(p.X, p.Y - 7))); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); }
                    _rig.Zoom(1.7f); Stand(took.Pitch.Place.At); await Frames(20); await Snap("01a-moved-into-an-empty-house");
                    if (begun != null) { Stand(begun.Pitch.Place.At); await Frames(20); await Snap("01b-what-they-had-begun-stays"); }
                    _rig.Zoom(1 / 1.7f); Check(_realm.Events.Any(e => e.Day >= _realm.Day - 2 && (e.Kind == "moving" || e.Text.Contains("had begun"))), $"the land hears of it: \"{_realm.Events.LastOrDefault(e => e.Kind == "moving" || e.Text.Contains("had begun"))?.Text}\"");
                }
            }
            for (int i = 0; i < 100 && ruin == null; i++)
            {
                me.Lodges = true; _frames.Skip(24 * 60); me.Lodges = false; years = i + 1;
                foreach (var p in _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People)) if (p.Vacant.Where(h => h.FellOn >= 0).OrderByDescending(h => h.FellOn).FirstOrDefault() is { } h) { ruin = h; where = p; break; }
            }
            Check(ruin != null, ruin != null ? $"after {years * 60} days more a house at {where!.Name} has fallen into ruin (on day {ruin.FellOn}): {ruin.Standing().Count} pieces of it still stand, {ruin.Standing().Count(x => Lots.PartOf(x.Piece)?.Role is Role.Roof or Role.Ridge)} of them roof; {_realm.HousesFallen} have fallen in the land and {_realm.RuinsTaken} ruins were built up again" : "no house fell into ruin in sixteen years"); if (ruin == null) return;
            var at = ruin.Pitch.Place.At; void Before(Point p) { _me.Teleport(Main.V(new Point(p.X, p.Y - 7))); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); } _rig.Zoom(1.7f); Before(at); do Hour(); while (_frame.Hour != 11); Before(at); await Frames(20); await Snap("02a-fallen-into-ruin");
            { int n = _realm.Houses.IndexOf(ruin); var seen = n < _frame.Homes.Length ? _frame.Homes[n].Standing : null; Check(seen != null && seen.Length == ruin.Standing().Count, $"the screen is told the {seen?.Length} pieces that stand (house {n} at {at.X:0},{at.Y:0}, facing {ruin.Pitch.Place.Facing:0.00}; {_realm.Houses.Count(h => h != ruin && Map.Distance(h.Pitch.Place.At, at) < 12)} other houses within 12 m)"); }
            var empty = _realm.Places.Where(p => p.Living).SelectMany(p => p.Vacant).Where(h => h.Complete && h.Timber > 0).OrderByDescending(h => h.Worn / h.Timber).FirstOrDefault();
            Check(empty != null, empty != null ? $"another stands empty with {empty.Worn:0.#} of its {empty.Timber} planks spoiled ({empty.Worn / empty.Timber:P0}); whoever moves in has that to make good" : "no house stands empty just now"); if (empty == null) return;
            var by = empty.Pitch.Place.At; Before(by); await Frames(20); await Snap("02b-standing-empty");
            // A ruin nobody makes a home of: neighbours short of planks take it apart, and in the end the ground is free.
            var stood = new Dictionary<int, int>(); House? taken = null; Settlement? whose = null; int more = 0;
            for (int i = 0; i < 480 && taken == null; i++)
            {
                foreach (var p in _realm.Places.Where(p => p.Living)) foreach (var h in p.Vacant.Where(h => h.FellOn >= 0)) { int n = h.Standing().Count; if (stood.TryGetValue(h.Id, out int was) && n < was && n > 0) { taken = h; whose = p; } stood[h.Id] = n; }
                if (taken == null) { me.Lodges = true; _frames.Skip(24 * 5); me.Lodges = false; more += 5; }
            }
            Check(taken != null, taken != null ? $"after {more} days more a ruin at {whose!.Name} (fallen on day {taken.FellOn}) is being taken apart by its neighbours: {taken.Standing().Count} pieces still stand; {_realm.TimberTaken} planks of old timber have been carried off in the land and {_realm.RuinsGone} ruins are gone altogether" : $"nobody took timber from a ruin in {more} days");
            if (taken != null) { var spot = taken.Pitch.Place.At; Before(spot); do Hour(); while (_frame.Hour != 11); Before(spot); await Frames(20); await Snap("02c-being-taken-apart"); }
            // Somebody played does as the neighbours do: a spell at a ruin with a tool, planks into the pack, the village paid by the plank.
            if (_realm.Places.Where(p => p.Living).SelectMany(p => p.Vacant).Where(h => h.FellOn >= 0 && _realm.DaysUntilTimber(h) == 0).OrderByDescending(h => h == taken).ThenByDescending(h => h.Standing().Count).FirstOrDefault() is { } mine)
            {
                var front = mine.Pitch.Place.At; var from = new Point(front.X, front.Y - 7); var mid = mine.Pitch.Middle; var stand = mid;
                for (int k = 0; k <= 20; k++) { var p = new Point(from.X + (mid.X - from.X) * k / 20, from.Y + (mid.Y - from.Y) * k / 20); if (_realm.RuinBy(p) == mine) { stand = p; break; } }
                void At() { _me.Teleport(Main.V(stand)); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); }
                me.Spend(Ware.Plank, me.Has(Ware.Plank)); me.Spend(Ware.Tool, me.Has(Ware.Tool)); if (me.Coins < 2000) _realm.Bring(me, 2000 - me.Coins); if (me.Has(Ware.Bread) < 6) me.Take(Ware.Bread, 12);
                At(); do Hour(); while (_frame.Hour != 9); At(); await Frames(10); string? none = _realm.WhyNotTakeTimber(me, MyPoint); me.Take(Ware.Tool, 1);
                int was = mine.Standing().Count, asks = _realm.OldTimberAsks(mine); long coins = me.Coins; var village = _realm.Places.First(p => p.Vacant.Contains(mine)); long chest = village.Treasury; Open("mine"); await Snap("02e-a-ruin-with-timber-to-take");
                int spells = 0; for (; spells < 4 && _realm.WhyNotTakeTimber(me, MyPoint) == null; spells++) FolkDo("folk:taketimber");
                int got = me.Has(Ware.Plank); Open("mine"); await Frames(5); await Snap("02f-planks-in-the-pack"); ClosePage(); At(); await Frames(20); await Snap("02g-less-of-it-stands");
                Check(none != null && none.Contains("tool"), $"without a tool: \"{none}\"");
                Check(got > 0 && coins - me.Coins == (long)got * asks && village.Treasury - chest == (long)got * asks && mine.Standing().Count < was, $"in {spells} spells at a ruin at {village.Name} (fallen on day {mine.FellOn}) {was - mine.Standing().Count} of its {was} pieces came down, {got} sound planks went into the pack and {village.Name} was paid {coins - me.Coins} ({asks} a plank; a new plank costs {village.Market.Price[(int)Ware.Plank]:0.#} at its market)");
                { int n = _realm.Houses.IndexOf(mine); var seen = n < _frame.Homes.Length ? _frame.Homes[n].Standing : null; Check(seen != null && seen.Length == mine.Standing().Count, $"the screen is told at once the {seen?.Length} pieces that still stand, in the same hour"); }
                Check(_realm.WhyNotTakeTimber(me, MyPoint) is { } why, $"then: \"{_realm.WhyNotTakeTimber(me, MyPoint)}\"");
            }
            if (_realm.Houses.LastOrDefault(h => h.Gone) is { } gone)
            {
                var place = _realm.Places.OrderBy(p => Map.Distance(p.Centre, gone.Pitch.Middle)).First(); var spot = gone.Pitch.Place.At; Before(spot); await Frames(20); await Snap("02d-ground-free-again");
                Check(gone.Standing().Count == 0 && !place.Streets.Built.Contains(gone.Pitch), $"nothing stands of a house at {place.Name} that fell on day {gone.FellOn}, and its ground is free");
            }
            _rig.Zoom(1 / 1.7f);
        }
        // A hood and other clothes: things one has to have, and what hiding one's face costs.
        // More of them than the house has beds for: with ten days' living laid by, in coin or in the larder, they add to it with their own hands.
        // In at a walled village's gate on foot: the gate that stands most askew to the squares people walk on, from outside it to the middle of the village.
        async Task PlayGate()
        {
            static bool Crosses(Point a, Point b, Point c, Point d) { double S(Point p, Point q, Point r) => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X); return S(a, b, c) * S(a, b, d) < -1e-9 && S(c, d, a) * S(c, d, b) < -1e-9; }
            Point? Middle(Settlement s) { for (int k = 0; k < 400; k++) { var q = new Point(s.Centre.X + Math.Cos(k * 0.7) * k * 0.05, s.Centre.Y + Math.Sin(k * 0.7) * k * 0.05); if (s.Streets.Open(q)) return q; } return null; }
            Gate? found = null; Settlement? where = null; double askew = -1; int gates = 0;
            for (int year = 0; year < 8 && found == null; year++)
            {
                foreach (var s in _realm.Places.Where(s => s.Living && s.Wall is { Whole: true })) foreach (var g in s.Wall!.Gates)
                {
                    gates++; var from = new Point(g.At.X + 12 * Math.Cos(g.Facing), g.At.Y + 12 * Math.Sin(g.Facing)); if (!s.Streets.Open(from) || Middle(s) is not { } mid) continue;
                    // Not a gate the village has grown houses across the way in from: there people go round by another.
                    if (TownPlan.Length(s.Streets.Way(from, mid)) > 2 * Map.Distance(from, mid) + 10) continue;
                    double a = Math.Abs(Math.Sin(2 * g.Facing)); if (a > askew) { askew = a; found = g; where = s; }
                }
                if (found == null) _frames.Skip(24 * World.DaysPerYear);
            }
            Check(found != null, $"a walled village with a gate to walk in at ({gates} gates in the land)"); if (found == null || where == null) return;
            do Hour(); while (_frame.Hour != 11);
            var gate = found.Value; var place = where; var wall = place.Wall!; var beyond = new Point(gate.At.X + 12 * Math.Cos(gate.Facing), gate.At.Y + 12 * Math.Sin(gate.Facing)); var middle = Middle(place)!.Value;
            var way = place.Streets.Way(beyond, middle); var steps = new List<Point>(); int through = 0, off = 0; double nearest = double.MaxValue; int at = 0;
            for (int i = 1; i < way.Count; i++)
            {
                foreach (var (a, b) in wall.Runs) if (Crosses(way[i - 1], way[i], a, b)) through++;
                double d = Map.Distance(way[i - 1], way[i]);
                for (double t = 0; t < d; t += 0.5) { var q = Map.Between(way[i - 1], way[i], t / d); if (t >= 0.5 && t < d - 0.5 && !place.Streets.Open(q)) off++; if (Map.Distance(q, gate.At) < nearest) { nearest = Map.Distance(q, gate.At); at = steps.Count; } steps.Add(q); }
            }
            double degrees = Math.Abs(Math.Asin(Math.Sin(2 * gate.Facing))) * 90 / Math.PI;
            Check(through == 0 && off == 0 && nearest < Rampart.Wide / 2, $"in at the gate of {place.Name} ({place.People} people) that stands {degrees:0} degrees askew: {TownPlan.Length(way):0} m to the middle of the village, {through} steps through the wall, {off} off open ground, {nearest:0.0} m from the middle of the gateway at the nearest");
            // Walked, with a look from outside, in the gateway and inside.
            _rig.Zoom(1.7f); _me.Teleport(Main.V(beyond)); _realm.Drink(_self!, beyond); await Frames(20); await Snap("01-outside-the-gate");
            for (int i = 0; i < steps.Count; i++) { _me.Teleport(Main.V(steps[i])); if (i % 4 == 0) await Frames(1); if (i == at) { _realm.Drink(_self!, steps[i]); await Frames(10); await Snap("02-in-the-gateway"); } }
            _realm.Drink(_self!, middle); await Frames(10); await Snap("03-in-the-middle-of-the-village");
            // Every gate in the land leads on in: nobody has built across the way from one, and none was put where houses already stood across it.
            int fair = 0, looked = 0; string round = ""; Gate? crowded = null; Settlement? crowdedAt = null; int most = -1;
            foreach (var s in _realm.Places.Where(s => s.Living && s.Wall != null)) foreach (var g in s.Wall!.Gates)
            {
                var from = new Point(g.At.X + 12 * Math.Cos(g.Facing), g.At.Y + 12 * Math.Sin(g.Facing)); if (!s.Streets.Open(from) || Middle(s) is not { } mid) continue; looked++;
                double walk = TownPlan.Length(s.Streets.Way(from, mid)); if (walk > 2 * Map.Distance(from, mid) + 10) { round += $" {s.Name} {walk:0} m for {Map.Distance(from, mid):0} m;"; continue; }
                fair++; var within = new Point(g.At.X - 16 * Math.Cos(g.Facing), g.At.Y - 16 * Math.Sin(g.Facing)); int houses = s.Streets.Built.Count(b => Map.Distance(b.Middle, within) < 24);
                if (houses > most) { most = houses; crowded = g; crowdedAt = s; }
            }
            Check(looked >= 6 && fair * 100 >= looked * 95, $"{fair} of {looked} gates in the land have a way in that is not twice as far as it looks{(round == "" ? "" : ":" + round)}");
            if (crowded is { } cg && crowdedAt is { } cs && Middle(cs) is { } cm)
            {
                var from = new Point(cg.At.X + 12 * Math.Cos(cg.Facing), cg.At.Y + 12 * Math.Sin(cg.Facing)); var within = new Point(cg.At.X - 16 * Math.Cos(cg.Facing), cg.At.Y - 16 * Math.Sin(cg.Facing));
                var walk = cs.Streets.Way(from, cm); Point stand = from; double best = double.MaxValue;
                for (int i = 1; i < walk.Count; i++) { double d = Map.Distance(walk[i - 1], walk[i]); for (double t = 0; t < d; t += 0.5) { var q = Map.Between(walk[i - 1], walk[i], t / d); if (Map.Distance(q, within) < best) { best = Map.Distance(q, within); stand = q; } } }
                Check(cs.Streets.Open(stand), $"the gate with most built round it is {cs.Name}'s ({cs.People} people): {most} plots within 24 m of the way in, and the way is {TownPlan.Length(walk):0} m for {Map.Distance(from, cm):0} m");
                _me.Teleport(Main.V(stand)); _realm.Drink(_self!, stand); await Frames(20); await Snap("04-the-way-in-between-the-houses");
                _rig.Zoom(1 / 1.7f); await Frames(10); await Snap("05-the-same-from-close-by"); _rig.Zoom(1.7f);
            }
            _rig.Zoom(1 / 1.7f);
        }
        // Somebody a village is looking for, heard of at the well, struck down and handed over.
        // Corn on trust in spring: a household with ground to sow and an empty larder is given corn by a neighbour, and makes it good from the harvest.
        async Task PlayRaid()
        {
            var me = _self!; do Hour(); while (_frame.Hour != 11);
            void Days(int n) { me.Lodges = true; _frames.Skip(24 * n - 1); me.Lodges = false; Hour(); }
            // From year five on, until trolls come to a place where those who turn out are no match for them.
            int from = Math.Max(5 * World.DaysPerYear, _realm.Day); if (_realm.Day < from) Days(from - _realm.Day); int killed0 = _realm.Killed, raids0 = _realm.Fights.Count; Fight? raid = null;
            bool Raid(Fight x) => !x.CalledOff && Map.Distance(x.At, _realm.Places[x.Place].Centre) < 1500;
            for (int d = 0; d < 3 * World.DaysPerYear && raid == null; d++) { Days(1); raid = _realm.Fights.LastOrDefault(x => x.Day == _realm.Day - 1 && Raid(x) && x.Defenders.Count == 0 && _realm.Places[x.Place].People < 40); }
            Check(raid != null, raid == null ? "in three years no raid came that nobody stood against" : "found");
            if (raid == null) return;
            var s = _realm.Places[raid.Place]; int people = s.People; string Barns() => string.Join(", ", s.Families.Select(i => _realm.Families[i]).Where(f => !f.Gone).Select(f => $"{_realm.NameOf(f)} {f.Stock[(int)Ware.Grain]:0}")); string grain = Barns(); double off = Map.Distance(raid.At, s.Centre);
            Point Off(double far) => new(raid.At.X + far * (s.Centre.X - raid.At.X) / off, raid.At.Y + far * (s.Centre.Y - raid.At.Y) / off);
            // The player waits out of the trolls' reach and steps nearer at the hour they come.
            me.Lodges = true; To(Off(off + 120)); while (_frame.Hour < raid.Hour) Hour(); me.Lodges = false; await Frames(2);
            var seen = raid.Trolls.Select(i => _frames.Where(i, Part, _frame)).FirstOrDefault(w => w is { Indoors: false }); Point by = seen is { } at ? at.At : raid.At; double far = Math.Max(1, Map.Distance(by, s.Centre));
            GD.Print($"folk ok   (the band is {Map.Distance(by, s.Centre):0} m from the middle of {s.Name} at {_frame.Hour}:30{(seen == null ? "; none of them is shown" : "")})");
            To(new Point(by.X + 7 * (s.Centre.X - by.X) / far, by.Y + 7 * (s.Centre.Y - by.Y) / far)); await Frames(6); await Snap("01-trolls-come-and-nobody-stands"); To(Off(off + 120)); await Frames(2);
            me.Lodges = true; Hour(); Hour(); me.Lodges = false;
            string tale = _realm.Events.LastOrDefault(e => e.Kind == "raid" && e.Text.Contains($"fall on {s.Name}"))?.Text ?? "nothing was told of it"; string left = Barns(); string fled = _realm.Events.LastOrDefault(e => e.Kind == "leaving" && e.Day >= raid.Day && e.Text.Contains(s.Name))?.Text ?? "";
            Check(tale.Contains("Nobody stands") && raid.TrollsWon && raid.Fallen.All(i => _realm.Souls[i].Clan >= 0) && _realm.Killed == killed0 && (left != "" || fled != ""),
                $"year {_realm.Day / World.DaysPerYear + 1}, day {_realm.Day % World.DaysPerYear + 1}, {s.Name} ({people} people): \"{tale}\" Nobody was killed. Corn in their barns before: {grain}. {(left != "" ? "After: " + left : fled)}");
            To(s.Centre); await Frames(8); await Snap("02-the-village-after-they-have-gone");
            // The same three years: every raid in this land.
            var all = _realm.Fights.Skip(raids0).Where(x => Raid(x) && x.Day <= _realm.Day - 1).ToList(); var fought = all.Where(x => x.Defenders.Count > 0).ToList();
            Check(_realm.CountCoins() == _realm.CoinsBrought, $"since year five in this land: {all.Count} raids, {all.Count - fought.Count} that nobody stood against, {fought.Count} that a village stood against and {fought.Count(x => !x.TrollsWon)} of those driven off; {_realm.Killed - killed0} people killed by trolls; no coin made or lost");
        }
        // Trolls come for a village that would keep out of their way. The player says they will stand with it, and it stands.
        async Task PlayStand()
        {
            var me = _self!; do Hour(); while (_frame.Hour != 9);
            void Days(int n) { me.Lodges = true; _frames.Skip(24 * n - 1); me.Lodges = false; Hour(); }
            int from = Math.Max(4 * World.DaysPerYear, _realm.Day); if (_realm.Day < from) Days(from - _realm.Day); Settlement? s = null; Realm.Onset? on = null; int no = 0, would = 0; string refused = "";
            for (int d = 0; d < 6 * World.DaysPerYear && s == null; d++)
            {
                Days(1);
                foreach (var x in _realm.Places)
                {
                    if (_realm.RaidOn(x.Id) is not { Stand: 0 } o) continue; would = _realm.WouldStandWith(me, x.Id); if (would > 0) { s = x; on = o; break; }
                    if (no++ == 0) refused = _realm.Terms(me, x.Id, Talk.March, x.Centre).FirstOrDefault(t => t.Id == $"stand.{x.Id}")?.No is { } why ? $"{x.Name}, {x.People} people, {o.TurnedOut} turned out against {o.Trolls} trolls: \"{why}\"" : "";
                }
            }
            Check(refused != "", refused == "" ? "no place was asked that said no" : $"a place that would not stand even with the player says so. {refused}");
            Check(s != null, s == null ? $"in six years no raid came that the player's word would have turned ({no} that it would not)" : $"year {_realm.Day / World.DaysPerYear + 1}, day {_realm.Day % World.DaysPerYear + 1}: {on!.Trolls} trolls are coming for {s.Name} ({s.People} people). {on.TurnedOut} turned out and nobody stands; with the player {would} would ({no} raids before this where even so they would not)");
            if (s == null || on == null) return;
            // The player walks into the village in the morning and hears the bell.
            To(new Point(s.Centre.X + 6, s.Centre.Y + 4)); await Frames(50); await Snap("01-the-bell-rings");
            Open("jobs"); await Frames(4); await Snap("02-trolls-are-coming-on-the-village-page"); ClosePage();
            bool agreed = await AgreeShown("muster", t => t.Id == $"stand.{s.Id}", "03-your-word-that-you-will-stand"); int stand = _realm.RaidOn(s.Id)?.Stand ?? 0;
            Check(agreed && _realm.StandsWith(me, s.Id) && stand == would, $"the word is given in the trade box: {stand} of {s.Name} now stand, where {on.TurnedOut} had turned out and none stood");
            Open("muster"); await Frames(4); await Snap("04-they-stand-now"); ClosePage(); await Frames(50); await Snap("05-the-bell-again");
            // At the hour they are where the trolls come in, and the player a little behind them.
            var raid = _realm.Fights.Last(x => x.Place == s.Id && x.Day == _realm.Day - 1); double off = Math.Max(1, Map.Distance(raid.At, s.Centre)); Point Off(double far) => new(raid.At.X + far * (s.Centre.X - raid.At.X) / off, raid.At.Y + far * (s.Centre.Y - raid.At.Y) / off);
            To(Off(30)); await Frames(110); me.Lodges = true; while (_frame.Hour < raid.Hour) Hour(); me.Lodges = false; await Frames(3);
            int there = 0; for (int i = 0; i < _frame.Count; i++) if (_frame.Walkers[i].Fights && raid.Defenders.Contains(_frame.Walkers[i].Id)) there++;
            Check(there > 0 && raid.Defenders.Count == stand, $"at {raid.Hour}:00 {there} of the {raid.Defenders.Count} who stand are in the line where the trolls come in");
            To(Off(6)); await Frames(8); await Snap("06-the-village-stands-and-the-player-with-it"); To(Off(30)); await Frames(30);
            me.Lodges = true; Hour(); Hour(); me.Lodges = false;
            string tale = _realm.Events.LastOrDefault(e => e.Kind == "raid" && e.Text.Contains($"fall on {s.Name}"))?.Text ?? "nothing was told of it";
            Check(tale.Contains("a stranger with them") && _realm.WordKept(s, me) == 1 && _realm.WordBroken(s, me) == 0, $"\"{tale}\" {s.Name} remembers that the player came: word kept {_realm.WordKept(s, me)}, broken {_realm.WordBroken(s, me)}");
            To(s.Centre); await Frames(8); await Snap("07-after");
        }
        // Every dealing with a villager is in the one trade box, the same as between two players: buying for coin, goods for goods, and work agreed to.
        async Task PlayBox()
        {
            var me = _self!; do Hour(); while (_frame.Hour != 11);
            bool Whole() => _realm.CountCoins() == _realm.CoinsBrought;
            // Knocks at a household's door, as a player does, or speaks to them where they camp if they have no house yet.
            async Task Knock(Family f) { var house = _realm.Houses.FirstOrDefault(h => h.Household == f.Id && h.Complete); To(house?.Pitch.Door ?? _realm.HomeOf(f)); await Frames(4); Look(); if (house != null && _hand == Hand.Door) Use(); else Open($"trade:{f.Id}"); await Frames(2); }
            // Somebody out of doors whose household has something to sell.
            int who = -1; Point where = default; Family? theirs = null; Bargain buy = default;
            for (int h = 0; h < 12 && who < 0; h++)
            {
                foreach (var f in _realm.Families) { if (f.Gone || _realm.Shuns(f, me)) continue; var sells = _realm.Trading(me, f.Id).Where(b => b.Sells && b.Count > 0 && b.Price <= me.Coins / 4 && me.RoomFor(b.What) > 0).OrderBy(b => b.Price).ToList(); if (sells.Count == 0) continue;
                    foreach (int i in f.Members) if (_realm.Souls[i].Years(_realm.Day) >= 16 && _realm.TakesFrom(me, i) && _frames.Where(i, Part, _frame) is { Indoors: false } w) { who = i; where = w.At; theirs = f; buy = sells.Any(b => b.Price >= 20) ? sells.First(b => b.Price >= 20) : sells[0]; break; } if (who >= 0) break; }
                if (who < 0) Hour();
            }
            Check(who >= 0, who < 0 ? "nobody out of doors had anything to sell in twelve hours" : "found"); if (who < 0) return;
            To(where); await Frames(4); Open($"person:{who}"); await Frames(2);
            Check(_page != "" && _box is { Take: true } && _box.Theirs.Any(g => g.What == buy.What), $"{_realm.Souls[who].Name} of the {_realm.NameOf(theirs!)} family, {_realm.Places[theirs!.Place].Name}: the page is the trade box. They would part with {string.Join(", ", _box?.Theirs.Select(g => $"{g.Have} {Realm.Named(g.What)} at {g.Worth}") ?? Array.Empty<string>())}; {_box?.Pledges.Length ?? 0} other things can be agreed to; they have {_box?.TheirPurse:N0} coins");
            await Quick("01-a-villager-and-the-trade-box");
            // Taking it up without paying is not agreed to. Coins make it even, and then both sides shake on it.
            long coins = me.Coins, purse = theirs.Coins; int had = me.Has(buy.What); FolkDo($"lift:{(int)buy.What}:1"); string wants = _box?.Says ?? ""; bool can = _box?.Can ?? true; FolkDo($"shake:{_box?.Stamp}");
            Check(!can && me.Has(buy.What) == had && me.Coins == coins, $"one of their {Realm.Named(buy.What)} taken up and nothing put down: \"{wants}\" Shaking on it does nothing");
            FolkDo("even"); long put = _swap.Coins; string says = _box?.Says ?? ""; await Quick("02-coins-make-it-even"); FolkDo($"shake:{_box?.Stamp}");
            Check(put > 0 && me.Has(buy.What) == had + 1 && me.Coins == coins - put && theirs.Coins > purse && Whole() && _swap.Empty, $"made even with {put} coins: \"{says}\" Then it is done: {me.Has(buy.What)} {Realm.Named(buy.What)} in the pack, {coins - me.Coins} coins paid, {theirs.Coins - purse} of them to the household{(coins - me.Coins > theirs.Coins - purse ? " and the rest the market's dues" : "")}");
            ClosePage();
            // Goods for goods at a door: something one household wants, bought from another that has it over, for something the first can spare.
            Family? other = null, from = null; Bargain give = default, get = default, source = default;
            foreach (var f in _realm.Families)
            {
                if (f.Gone || _realm.Shuns(f, me)) continue; var all = _realm.Trading(me, f.Id); var sells = all.Where(b => b.Sells && b.Count > 0 && me.RoomFor(b.What) > 0).OrderBy(b => b.Price).ToList(); if (sells.Count == 0) continue;
                foreach (var want in all.Where(b => !b.Sells && b.Count > 0).OrderByDescending(b => b.Price))
                {
                    foreach (var g in _realm.Families) { if (g == f || g.Gone || _realm.Shuns(g, me)) continue; var has = _realm.Trading(me, g.Id).FirstOrDefault(b => b.Sells && b.What == want.What && b.Count > 0 && b.Price <= me.Coins / 4); if (has.Count > 0) { from = g; source = has; break; } }
                    if (from != null) { other = f; give = want; get = sells.First(b => b.What != want.What); break; }
                }
                if (other != null) break;
            }
            Check(other != null, other == null ? "no household wants something that another has over" : "found");
            if (other != null)
            {
                int bring = Math.Min(Math.Min(give.Count, source.Count), Math.Max(1, (int)Math.Ceiling(get.Price / (double)Math.Max(1, give.Price))));
                await Knock(from!); int before = me.Has(give.What); FolkDo($"lift:{(int)give.What}:{bring}"); FolkDo("even"); FolkDo($"shake:{_box?.Stamp}"); bring = me.Has(give.What) - before; ClosePage();
                Check(bring > 0 && Whole(), $"{bring} {Realm.Named(give.What)} bought of the {_realm.NameOf(from!)} family at their door, because the {_realm.NameOf(other)} family want it");
                await Knock(other); coins = me.Coins; purse = other.Coins; int gave0 = me.Has(give.What), got0 = me.Has(get.What);
                FolkDo($"put:{(int)give.What}:{bring}"); FolkDo($"lift:{(int)get.What}:1"); string first = _box?.Says ?? ""; FolkDo("even"); says = _box?.Says ?? ""; long over = _swap.Coins; await Quick("03-goods-for-goods-at-a-door"); FolkDo($"shake:{_box?.Stamp}");
                Check(me.Has(give.What) == gave0 - bring && me.Has(get.What) == got0 + 1 && me.Coins == coins - over && Whole(), $"the {_realm.NameOf(other)} family{(purse == 0 ? ", who have no coins at all" : "")}: {bring} {Realm.Named(give.What)} put down for one {Realm.Named(get.What)}: \"{first}\" Made even with {(over >= 0 ? $"{over} coins from the player" : $"{-over} coins from them")}: \"{says}\" Done");
                ClosePage();
            }
            // Work is agreed to in the same box.
            Family? boss = null; Term? job = null; foreach (var f in _realm.Families) { if (f.Gone || _realm.Shuns(f, me)) continue; if (_realm.Terms(me, f.Id).FirstOrDefault(t => t.Job != null && t.No == null) is { } t) { boss = f; job = t; break; } }
            if (boss == null) GD.Print("folk --   no household has work to give today");
            else
            {
                await Knock(boss); int tasks = _realm.Tasks.Count(t => t.Who == me);
                FolkDo($"want:{job!.Id}"); says = _box?.Says ?? ""; await Quick("04-work-agreed-to-in-the-box"); FolkDo($"shake:{_box?.Stamp}");
                Check(_realm.Tasks.Count(t => t.Who == me) == tasks + 1 && _heading != null && Whole(), $"the {_realm.NameOf(boss)} family: \"{job.Name}\" ({job.Worth}), agreed to in the box: \"{says}\" The work is the player's and the arrow shows the way");
                ClosePage();
            }
            // The whole village is spoken to in the same box, one matter at a time: its work, its beds, its horses.
            var town = _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); To(town.Centre); await Frames(4);
            // A newcomer can see to one piece of work at a time, so the one just taken is given up first, as on the player's own page.
            if (_realm.Tasks.ToList().FindIndex(t => t.Who == me && t.State == JobState.Open) is >= 0 and var held) { Open("mine"); FolkDo($"folk:drop:{held}"); ClosePage(); }
            Open("jobs"); var work = _realm.Terms(me, town.Id, Talk.Work, MyPoint); int mine = _realm.Tasks.Count(t => t.Who == me && t.State == JobState.Open); var pick = work.FirstOrDefault(t => t.No == null);
            if (pick != null) FolkDo($"want:{pick.Id}"); await Quick("05-the-village-work-in-the-box"); if (pick != null) FolkDo($"shake:{_box?.Stamp}");
            Check(_box is { Named: true } && (pick == null || _realm.Tasks.Count(t => t.Who == me && t.State == JobState.Open) == mine + 1) && Whole(), $"{town.Name} ({town.People} people): {work.Count} pieces of work lie in the box, {work.Count(t => t.No != null)} of them not for this hand{(pick == null ? "" : $". \"{pick.Name}\" ({pick.Worth}) is ticked and shaken on, and is the player's")}");
            ClosePage(); Open("beds"); var beds = _realm.Terms(me, town.Id, Talk.Beds, MyPoint); var bed = beds.FirstOrDefault(t => t.No == null); if (bed != null) FolkDo($"want:{bed.Id}"); await Quick("06-a-bed-in-the-box"); if (bed != null) FolkDo($"shake:{_box?.Stamp}");
            Check(bed == null || me.Bed >= 0, bed == null ? $"{beds.Count} beds in the box, none to be had by this purse" : $"{beds.Count} beds in the box. \"{bed.Name}\" ({bed.Worth}): the player sleeps with the {_realm.NameOf(_realm.Families[me.Bed])} family from tonight"); ClosePage();
            foreach (var p in _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People))
            {
                if (_realm.Terms(me, p.Id, Talk.Horses, p.Centre).FirstOrDefault(t => t.Id.StartsWith("horse.")) is not { } nag) continue; To(p.Centre); await Frames(4); if (nag.Price > me.Coins) _realm.Bring(me, nag.Price - me.Coins);
                long coins2 = me.Coins; Open("horses"); FolkDo($"want:{nag.Id}"); string asks = _box?.Says ?? ""; await Quick("07-a-horse-in-the-box"); FolkDo($"shake:{_box?.Stamp}");
                Check(me.HasHorse && me.Coins == coins2 - nag.Price && Whole(), $"{p.Name}: \"{nag.Name}\" ({nag.Worth}) ticked: \"{asks}\" Shaken on: the horse is the player's for {coins2 - me.Coins} coins"); ClosePage(); break;
            }
            // A wrong done in the open, and made good of one's own accord: the fine is paid at the well, in the box, before a guard comes for it.
            // A village has a name for it only if somebody who saw it knows the player, so the player first deals with that household six times, in the box.
            int victim = -1; Bargain small = default; for (int h = 0; h < 40 && victim < 0; h++) { Hour(); if (_frame.Hour is < 9 or > 16) continue; for (int i = 0; i < _frame.Count; i++) if (_realm.Souls[_frame.Walkers[i].Id] is { Clan: < 0, Alive: true, Calling: not Job.Guard } p && p.Grown(_realm.Day) && p.Family != me.Bed && _realm.Families[p.Family].Place == town.Id && _realm.Families[p.Family].Coins > 200 && _realm.TakesFrom(me, p.Id) && _frames.Where(p.Id, Part, _frame) is { Indoors: false } w && Map.Distance(w.At, town.Centre) < town.Streets.Reach && _realm.Trading(me, p.Family).Where(x => x.Sells && x.Count >= Justice.KnowsWell && x.Price * Justice.KnowsWell <= me.Coins && me.RoomFor(x.What) >= Justice.KnowsWell).OrderBy(x => x.Price).FirstOrDefault() is { Count: > 0 } cheap) { victim = p.Id; small = cheap; break; } }
            if (victim < 0) { GD.Print("folk --   nobody with a purse and something to sell was about"); return; }
            var harmed = _realm.Families[_realm.Souls[victim].Family]; To(_frames.Where(victim, Part, _frame)!.Value.At); await Frames(3); Open("person:" + victim);
            for (int k = 0; k < Justice.KnowsWell; k++) { FolkDo($"lift:{(int)small.What}:1"); FolkDo("even"); FolkDo($"shake:{_box?.Stamp}"); }
            long mine0 = me.Coins; int wrongs = _realm.Wrongs.Count; FolkDo("folk:rob:" + victim); ClosePage(); long took = me.Coins - mine0;
            if (_realm.Wrongs.Count == wrongs || took <= 0) { GD.Print("folk --   the robbery came to nothing"); return; }
            // Out of the guards' way until the village has the name, then straight to the well.
            var away = new Point(town.Centre.X + town.Streets.Reach + 500, town.Centre.Y); for (int h = 0; h < 72 && _realm.FineOn(me, town.Id) <= 0; h++) { To(away); Hour(); } if (_realm.FineOn(me, town.Id) > 0) while (_frame.Hour != 10) { To(away); Hour(); }
            long fine = _realm.FineOn(me, town.Id); if (fine <= 0) { GD.Print($"folk --   robbed {_realm.Souls[victim].Name} of {took} after {me.DealingsWith(harmed.Id)} dealings with them, and after three days {town.Name} still has no name for it"); return; }
            if (me.Coins < fine) _realm.Bring(me, fine - me.Coins); To(town.Centre); Open("jobs"); await Quick("09-the-village-holds-something-against-you"); Open("debts"); long theirs0 = harmed.Coins, chest0 = town.Treasury, purse0 = me.Coins; FolkDo($"want:fine.{fine}"); string owes = _box?.Says ?? ""; await Quick("10-a-fine-paid-at-the-well"); FolkDo($"shake:{_box?.Stamp}");
            Check(_realm.FineOn(me, town.Id) == 0 && !_realm.LookedFor(me, town.Id) && me.Coins == purse0 - fine && harmed.Coins > theirs0 && Whole(), $"after six dealings in the box with the {_realm.NameOf(harmed)} family ({Realm.Named(small.What)}) the player robs {_realm.Souls[victim].Name} of {took} in {town.Name}; they know who it was, the village has the name and holds {fine} against the player. Paid at the well in the box: \"{owes}\" The {_realm.NameOf(harmed)} family have {harmed.Coins - theirs0} back, {town.Name} keeps {town.Treasury - chest0}, and no guard looks for the player any more");
            ClosePage();
        }

        // The market on its busy day: stalls stand in rows and clusters, side by side, across the way from each other and back to back.
        async Task PlayStalls()
        {
            var me = _self!; var m = _realm.Markets.OrderByDescending(x => x.Stalls.Count).First(); var s = _realm.Places[m.Seat];
            List<Counter> Here() => _frame.Counters.Where(c => Map.Distance(c.At, s.Centre) < 120).ToList();
            bool Beside(Counter c, List<Counter> all) => all.Any(o => o.Family != c.Family && Map.Distance(o.At, c.At) is var d && (d < 2 * RealmFrames.StallApart + 0.6 || d < RealmFrames.StallAcross + 0.8 && Math.Cos(o.Facing - c.Facing) < -0.7));
            me.Lodges = true; for (int h = 0; h < 24 * 9 && (_frame.Hour != 11 || _realm.Day % 7 != Realm.MarketDay(m) || Here().Count < 4); h++) Hour(); me.Lodges = false;
            var all = Here(); int joined = all.Count(c => Beside(c, all)); double closest = all.Count < 2 ? 0 : all.Min(c => all.Where(o => o.Family != c.Family).Min(o => Map.Distance(o.At, c.At)));
            var mid = new Point(all.Average(c => c.At.X), all.Average(c => c.At.Y)); To(mid); _rig.Zoom(1.5f); await Frames(30); await Snap("01-the-market-from-further-off");
            Check(all.Count >= 4 && joined >= all.Count - Math.Max(1, all.Count / 4) && closest >= 2.4, $"market day at {s.Name}: {all.Count} stalls, {joined} of them beside, behind or across from another, the closest two {closest:0.0} m apart");
            _rig.Zoom(1 / 1.5f); _rig.Zoom(0.6f); await Frames(30); await Snap("02-among-the-stalls"); _rig.Zoom(1 / 0.6f);
            // The day after: whoever comes again stands where they stood.
            var was = all.ToDictionary(c => c.Family, c => c.At); me.Lodges = true; _frames.Skip(23); Hour(); while (_frame.Hour != 11) Hour(); me.Lodges = false;
            var next = Here(); int again = next.Count(c => was.ContainsKey(c.Family)), same = next.Count(c => was.TryGetValue(c.Family, out var p) && Map.Distance(p, c.At) < 0.01);
            To(mid); _rig.Zoom(1.5f); await Frames(30); await Snap("03-the-day-after"); _rig.Zoom(1 / 1.5f);
            Check(again > 0 && same * 3 >= again * 2, $"the day after {next.Count} stalls stand, {again} of them from yesterday, and {same} of those in the same place");
        }
        async Task PlayClan()
        {
            var me = _self!; do Hour(); while (_frame.Hour != 11);
            void Days(int n) { me.Lodges = true; _frames.Skip(24 * n - 1); me.Lodges = false; Hour(); }
            // From year five on, until some clan's pot is short: young ones grown thin, and grown ones still on their feet.
            bool Young(int i) => _realm.Souls[i].Years(_realm.Day) < 14; bool Thin(int i) => _realm.Souls[i].Health < 0.7; bool Fit(int i) => _realm.Souls[i].Health > 0.6;
            int from = Math.Max(5 * World.DaysPerYear, _realm.Day); if (_realm.Day < from) Days(from - _realm.Day); Clan? clan = null; int whelps = 0, whelpsShort = 0; var known = new HashSet<int>(_realm.Clans.SelectMany(c => c.Members));
            for (int d = 0; d < 9 * World.DaysPerYear && clan == null; d++)
            {
                Days(1); foreach (var c in _realm.Clans) foreach (int i in c.Members) if (known.Add(i) && _realm.Souls[i].Years(_realm.Day) < 1) { whelps++; if (!c.Thrives) whelpsShort++; }
                clan = _realm.Clans.FirstOrDefault(c => c.Living && c.Food <= 0 && c.Members.Count(i => Young(i) && Thin(i)) >= 3 && c.Members.Count(i => !Young(i) && Fit(i)) >= 4);
            }
            Check(clan != null, clan == null ? "in nine years no clan's pot ran short" : "found");
            if (clan == null) return;
            string Tally(Clan c) { int n = c.Members.Count, grown = c.Members.Count(i => !Young(i)); return $"{n} mouths, {grown} grown of whom {c.Members.Count(i => !Young(i) && Fit(i))} are fit, {n - grown} young of whom {c.Members.Count(i => Young(i) && Thin(i))} have grown thin"; }
            var near = _realm.Places.Where(p => p.Living).OrderBy(p => Map.Distance(p.Centre, clan.Camp)).First(); double off = Map.Distance(clan.Camp, near.Centre); Point Off(double far) => new(clan.Camp.X + far * (near.Centre.X - clan.Camp.X) / off, clan.Camp.Y + far * (near.Centre.Y - clan.Camp.Y) / off);
            int mouths = clan.Members.Count, year = _realm.Day / World.DaysPerYear + 1;
            Check(clan.Members.Where(i => !Young(i)).All(i => _realm.Souls[i].Health >= clan.Members.Where(Young).Select(j => _realm.Souls[j].Health).DefaultIfEmpty(1).Min() - 1e-9) && whelpsShort == 0,
                $"year {year}, day {_realm.Day % World.DaysPerYear + 1}: the store at {clan.Name}'s camp, {off:0} m from {near.Name}, is empty. {Tally(clan)}. Since year five {whelps} whelps were born in this land, none to a clan that had less a mouth than a month before");
            // The player waits out of their reach, and steps up to look at one of the thin young ones, and at one of the grown.
            async Task Look(Func<int, bool> which, string picture, string says)
            {
                me.Lodges = true; To(Off(150)); me.Lodges = false; int id = -1; Point at = default;
                for (int h = 0; h < 30 && id < 0; h++) { foreach (int i in clan.Members) if (which(i) && _frames.Where(i, Part, _frame) is { Indoors: false } w) { id = i; at = w.At; break; } if (id < 0) { me.Lodges = true; Hour(); me.Lodges = false; } }
                Check(id >= 0, id < 0 ? $"none of them was to be seen out of doors in thirty hours ({picture})" : "seen"); if (id < 0) return;
                // Six metres off, on the side where no other troll stands.
                var others = clan.Members.Where(i => i != id).Select(i => _frames.Where(i, Part, _frame)).Where(w => w is { Indoors: false }).Select(w => w!.Value.At).ToList(); Point stand = at; double clear = -1;
                for (int k = 0; k < 8; k++) { var q = new Point(at.X + 6 * Math.Cos(k * Math.PI / 4), at.Y + 6 * Math.Sin(k * Math.PI / 4)); double d = others.Count == 0 ? 99 : others.Min(o => Map.Distance(o, q)); if (d > clear) { clear = d; stand = q; } }
                To(stand); await Frames(5);
                // A young troll makes for its hut when a stranger comes, and its page shuts when it is in: the picture is taken at once.
                Open($"person:{id}"); await Frames(3); bool open = _page != ""; var (who, what, facts) = _frames.Describe(id);
                Check(open && facts.Any(f => f.Contains(says)), $"{who}, {what.ToLowerInvariant()}, strength {_realm.Souls[id].Health * 100:0} of 100{(open ? "" : ", and its page would not stay open")}: \"{string.Join(". ", facts.Take(2))}\"");
                RenderingServer.RenderLoopEnabled = true; await Frames(1); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{picture}.png"); if (_page == "") GD.Print($"folk --   (the page had closed by the time of the picture {picture})"); ClosePage(); me.Lodges = true; To(Off(150)); me.Lodges = false; await Frames(2);
            }
            Open("mine"); await Frames(3); ClosePage(); await Frames(2);
            await Look(i => Young(i) && Thin(i), "01-a-thin-young-troll-at-a-hungry-camp", "the youngest eat last");
            await Look(i => !Young(i) && Fit(i), "02-a-grown-troll-of-the-same-camp", "Those who bring the food in eat first");
            // Two months on the clan is smaller and still on its feet.
            int clans = _realm.Clans.Count; Days(60); var now = _realm.Clans.Where(c => c.Living && (c == clan || c.Id >= clans)).ToList();
            Check(clan.Members.Count == 0 || clan.Members.Any(i => !Young(i) && Fit(i)), $"sixty days on: {(clan.Living ? Tally(clan) : $"{clan.Name}'s camp is empty")}{(now.Count > 1 ? $"; {now.Count - 1} new camp since" : "")}. They were {mouths} mouths. No coin made or lost: {_realm.CountCoins() == _realm.CoinsBrought}");
        }

        async Task PlayService()
        {
            var me = _self!; do Hour(); while (_frame.Hour != 11);
            void Days(int n) { me.Lodges = true; _frames.Skip(24 * n - 1); me.Lodges = false; Hour(); }
            // From year five on, until a household without ground cannot feed its children and one of them goes to a neighbour.
            int from = Math.Max(5 * World.DaysPerYear, _realm.Day); if (_realm.Day < from) Days(from - _realm.Day); int out0 = _realm.PutOut; Soul? child = null;
            for (int d = 0; d < 2 * World.DaysPerYear && child == null; d++) { Days(1); child = _realm.Souls.Where(p => p.Alive && p.Service >= 0 && p.Service == p.Family && p.ServiceDay >= from && !p.Grown(_realm.Day) && p.ServiceFrom >= 0 && !_realm.Families[p.ServiceFrom].Gone).OrderByDescending(p => p.ServiceDay).FirstOrDefault(); }
            Check(child != null, child == null ? "in two years nobody was put out to a neighbour" : "found");
            if (child == null) return;
            var host = _realm.Families[child.Family]; var own = _realm.Families[child.ServiceFrom]; var s = _realm.Places[host.Place]; var keeps = _realm.Head(host)!;
            string told = _realm.Events.LastOrDefault(e => e.Kind == "service" && e.Text.Contains(child.Name))?.Text ?? "nothing was told of it";
            // A day hour by hour, so that everybody is where they are; the page is opened at the first hour the child is out of doors.
            me.Lodges = true; do Hour(); while (_frame.Hour != 23); do Hour(); while (_frame.Hour != 7); me.Lodges = false; await Frames(2);
            string says = _frames.Describe(child.Id).Facts.FirstOrDefault(x => x.StartsWith("Has lived with")) ?? "the page does not say so";
            Check(says.Contains("could not feed them") && host.Place == own.Place && _realm.Fields.Any(x => x.Family == host.Id) && !_realm.Fields.Any(x => x.Family == own.Id) && host.Members.Count <= host.Home!.Design.Beds * 2,
                $"year {_realm.Day / World.DaysPerYear + 1}, day {_realm.Day % World.DaysPerYear + 1}, at {s.Name}: \"{told}\" {child.Name}'s page: \"{says}\". {keeps.Name}'s household: {host.Members.Count} people, {host.Home!.Design.Beds * 2} places to sleep, {_realm.Fields.Where(x => x.Family == host.Id).Sum(x => x.Size):0.00} strips, {host.Stock[(int)Ware.Grain]:0} measures of corn. The household the child came from: {own.Members.Count} people left, no ground, {own.Coins} coins, {own.Stock[(int)Ware.Grain]:0} measures");
            bool shown = false;
            for (int h = 0; h < 13 && !shown; h++)
            {
                if (_frames.Where(child.Id, Part, _frame) is { Indoors: false } at) { To(at.At); await Frames(5); Open("person:" + child.Id); await Frames(5); await Snap("01-a-child-put-out-to-a-neighbour"); ClosePage(); shown = true; }
                else { me.Lodges = true; Hour(); me.Lodges = false; await Frames(2); }
            }
            if (!shown) GD.Print("folk ok   (the child stayed indoors all day; no picture of them)");
            if (_frames.Where(keeps.Id, Part, _frame) is { Indoors: false } kat) { To(kat.At); await Frames(5); Open("person:" + keeps.Id); await Frames(5); await Snap("02-the-household-that-took-them-in"); ClosePage(); }
            if (_realm.Head(own) is { } parent && _frames.Where(parent.Id, Part, _frame) is { Indoors: false } pat) { To(pat.At); await Frames(5); Open("person:" + parent.Id); await Frames(5); await Snap("03-the-household-they-came-from"); ClosePage(); }
            Check(_realm.CountCoins() == _realm.CoinsBrought, $"since year five in this land {_realm.PutOut - out0} went to live with a neighbour because their own could not feed them, {_realm.TakenIn} households ended that way since the start, and no coin was made or lost");
        }
        async Task PlayTrust()
        {
            var me = _self!; do Hour(); while (_frame.Hour != 11);
            void Days(int n) { me.Lodges = true; _frames.Skip(24 * n - 1); me.Lodges = false; Hour(); }
            async Task ADay() { me.Lodges = true; do Hour(); while (_frame.Hour != 23); do Hour(); while (_frame.Hour != 11); me.Lodges = false; await Frames(2); }
            // To the first spring after year five.
            int spring = (Math.Max(5, _realm.Day / World.DaysPerYear + 1)) * World.DaysPerYear; if (_realm.Day < spring) Days(spring - _realm.Day);
            double lent0 = _realm.SeedLent, good0 = _realm.SeedMadeGood; SeedDebt? debt = null; int waited = 0;
            for (; waited < 28 && debt == null; waited++) { Days(1); debt = _realm.SeedDebts.Where(d => d.Day >= spring && !_realm.Families[d.Who].Gone && _realm.Fields.Any(x => x.Family == d.Who && x.Sown < 1)).OrderByDescending(d => d.Worth).FirstOrDefault(); }
            Check(debt != null, debt == null ? "in four weeks of spring nobody was given corn on trust" : "found");
            if (debt == null) return;
            var f = _realm.Families[debt.Who]; var giver = _realm.Families[debt.To]; var head = _realm.Head(f)!; var s = _realm.Places[f.Place]; var m = s.Market; var ground = _realm.Fields.Where(x => x.Family == f.Id).ToList();
            double bears = ground.Where(x => x.Rough <= 0).Sum(x => Croft.Yields * x.Size * x.Soil * (0.5 + 0.55 * x.Heart)), price = m.Price[(int)Ware.Grain];
            await ADay();          // a day hour by hour, so that everybody is where they are
            string owes = _frames.Describe(head.Id).Facts.FirstOrDefault(x => x.Contains("owes")) ?? "the page does not say so", owed = _realm.Head(giver) is { } g0 ? _frames.Describe(g0.Id).Facts.FirstOrDefault(x => x.Contains("is owed")) ?? "the page does not say so" : "nobody left there";
            Check(owes.Contains("corn given on trust") && giver.Place == f.Place && _realm.SeedOwedBy(f) / price <= bears * 1.05, $"spring of year {_realm.Day / World.DaysPerYear + 1}, day {_realm.Day % World.DaysPerYear + 1}, at {s.Name}: {head.Name}'s household ({f.Members.Count} people, {ground.Sum(x => x.Size):0.00} strips, {f.Coins} coins) had {debt.Grain:0} measures of corn of {(_realm.Head(giver)?.Name ?? "a neighbour")}'s household ({giver.Stock[(int)Ware.Grain]:0} measures in the barn). \"{owes}\". Their ground should bear {bears:0} measures");
            Check(owed.Contains("is owed"), $"and the giver's page: \"{owed}\"");
            var plough = f.Members.Select(i => _realm.Souls[i]).FirstOrDefault(p => p.Doing == LivingWorld.Sim.Doing.Work && p.Acting == Job.Farmer) ?? head;
            if (_frames.Where(plough.Id, Part, _frame) is { Indoors: false } at) { To(at.At); await Frames(5); Open("person:" + plough.Id); await Frames(5); await Snap("01-sowing-on-trust"); ClosePage(); }
            if (_realm.Head(giver) is { } g1 && _frames.Where(g1.Id, Part, _frame) is { Indoors: false } gat) { To(gat.At); await Frames(5); Open("person:" + g1.Id); await Frames(5); await Snap("02-the-neighbour-who-gave-it"); ClosePage(); }
            // On to the harvest. As it is reaped the giver has their part first.
            double most = _realm.SeedOwedBy(f); int reaps = spring + World.DaysPerYear / 2; if (_realm.Day < reaps) Days(reaps - _realm.Day); int took = 0; for (; took < 40 && _realm.SeedOwedBy(f) >= 0.5 && !f.Gone; took++) Days(1);
            double sown = ground.Sum(x => x.Size * x.Sown), reaped = ground.Sum(x => x.Size * x.Reaped);
            Check(!f.Gone && _realm.SeedOwedBy(f) < 0.5, $"day {_realm.Day % World.DaysPerYear + 1} of the year: {sown:0.00} strips sown, {reaped:0.00} reaped so far, and {(_realm.SeedOwedBy(f) < 0.5 ? "the corn is made good" : $"{_realm.SeedOwedBy(f):0} coins' worth is still owed")}; they have {f.Stock[(int)Ware.Grain]:0} measures in the house");
            await ADay(); var reaper = f.Members.Select(i => _realm.Souls[i]).FirstOrDefault(p => p.Doing == LivingWorld.Sim.Doing.Work && p.Acting == Job.Farmer) ?? head;
            if (_frames.Where(reaper.Id, Part, _frame) is { Indoors: false } rat) { To(rat.At); await Frames(5); Open("person:" + reaper.Id); await Frames(5); await Snap("03-made-good-at-harvest"); ClosePage(); }
            // Winter: whoever holds ground and comes to an empty pot is given the evening's meal against next year's harvest.
            int winter = spring + 3 * World.DaysPerYear / 4; if (_realm.Day < winter) Days(winter - _realm.Day); SeedDebt? bread = null;
            for (int d = 0; d < 22 && bread == null; d++) { Days(1); bread = _realm.SeedDebts.Where(x => x.Day >= winter && !_realm.Families[x.Who].Gone).OrderByDescending(x => x.Worth).FirstOrDefault(); }
            if (bread == null) GD.Print("folk ok   (nobody on ground came to an empty pot in three weeks of this winter)");
            else
            {
                var hungry = _realm.Families[bread.Who]; var gave = _realm.Families[bread.To]; var one = _realm.Head(hungry)!; await ADay();
                string says = _frames.Describe(one.Id).Facts.FirstOrDefault(x => x.Contains("owes")) ?? "the page does not say so";
                Check(says.Contains("corn given on trust") && hungry.Place == gave.Place, $"winter, day {_realm.Day % World.DaysPerYear + 1} of the year, at {_realm.Places[hungry.Place].Name}: {one.Name}'s household ({hungry.Members.Count} people, {_realm.Fields.Where(x => x.Family == hungry.Id).Sum(x => x.Size):0.00} strips, {hungry.Coins} coins) had nothing for the pot and was given {bread.Grain:0.0} measures by {(_realm.Head(gave)?.Name ?? "a neighbour")}'s household. \"{says}\"");
                var seen = hungry.Members.Select(i => _realm.Souls[i]).FirstOrDefault(p => _frames.Where(p.Id, Part, _frame) is { Indoors: false }) ?? one;
                if (_frames.Where(seen.Id, Part, _frame) is { Indoors: false } wat) { To(wat.At); await Frames(5); Open("person:" + seen.Id); await Frames(5); await Snap("04-a-meal-on-trust-in-winter"); ClosePage(); }
            }
            Days(Math.Max(1, spring + World.DaysPerYear - 15 - _realm.Day));
            Check(_realm.CountCoins() == _realm.CoinsBrought, $"that year in this land: {_realm.SeedLent - lent0:0} measures given on trust, {_realm.SeedMadeGood - good0:0} given back, {_realm.SeedDebts.Count} households still owe as winter ends, and no coin made or lost");
        }
        // A villager away at a far market who finds no bed at the inn is taken in by a household with a bed to spare; failing that they sleep under the cart.
        async Task PlayRoad()
        {
            var me = _self!; do Hour(); while (_frame.Hour != 11);
            void Days(int n) { me.Lodges = true; _frames.Skip(24 * n - 1); me.Lodges = false; Hour(); }
            if (_realm.Day < 5 * World.DaysPerYear) Days(5 * World.DaysPerYear - _realm.Day);
            int inn = _realm.NightsAtAnInn, with = _realm.NightsWithAHousehold, cart = _realm.NightsUnderTheCart;
            Family? Away(bool taken) => _realm.Families.FirstOrDefault(f => !f.Gone && f.Trip is { Stays: 1, Homeward: false } t && _realm.Souls[t.Who].Alive && (taken ? t.Host >= 0 && t.BedDay >= _realm.Day - 1 && !_realm.Families[t.Host].Gone : t.BedDay < _realm.Day - 1));
            // Somebody a household takes in on the day they come to the far market: go through that day and the next with them, hour by hour, till evening.
            Family? guest = null; int waited = 0;
            for (; waited < 300 && guest == null; waited++)
            {
                Days(1); var comes = _realm.Families.FirstOrDefault(f => !f.Gone && f.Trip is { Stays: 2, Homeward: false, Host: >= 0 } t && t.BedDay >= _realm.Day - 1 && _realm.Souls[t.Who].Alive); if (comes == null) continue;
                me.Lodges = true; do Hour(); while (_frame.Hour != 23); do Hour(); while (_frame.Hour != 20); me.Lodges = false;
                if (!comes.Gone && comes.Trip is { Stays: >= 0, Homeward: false, Host: >= 0 } still && still.BedDay >= _realm.Day - 1 && !_realm.Families[still.Host].Gone && _realm.Souls[still.Who].Alive) guest = comes; else do Hour(); while (_frame.Hour != 11);
            }
            Check(guest != null, guest == null ? "in 300 days no household took in anybody off the road two nights running" : "found");
            if (guest != null)
            {
                var t = guest.Trip!; var p = _realm.Souls[t.Who]; var host = _realm.Families[t.Host]; var village = _realm.Places[host.Place]; var m = village.Market; int inns = _realm.Families.Count(f => !f.Gone && _realm.Places[f.Place].Market == m && f.Members.Any(i => _realm.Souls[i].Calling == Job.Innkeeper));
                string fact = _frames.Describe(p.Id).Facts.FirstOrDefault(x => x.StartsWith("Has a bed for the night with")) ?? "the page does not say so"; var door = _realm.HomeOf(host); var seen = _frames.Where(p.Id, Part, _frame);
                Check(fact.StartsWith("Has a bed") && host.Place == m.Seat && Realm.Roofed(host), $"{p.Name} of {_realm.Places[t.From].Name} is trading at {village.Name} ({inns} {(inns == 1 ? "inn" : "inns")} at its market, {_realm.OnOffer(m, Ware.Lodging):0.#} of their beds still free): \"{fact}\". That household is {host.Members.Count} people in a house with {host.Home!.Design.Beds * 2} places; an inn's bed goes for {m.Price[(int)Ware.Lodging]:0} there");
                Check(seen is { Indoors: true } w && Map.Distance(w.At, door) < 6, seen is { } x ? $"at eight in the evening they are {(x.Indoors ? "indoors" : "out of doors")}, {Map.Distance(x.At, door):0} m from that household's door" : "at eight in the evening they are nowhere to be seen");
                _rig.Zoom(1.7f); _me.Teleport(Main.V(new Point(host.Home.Pitch.Place.At.X, host.Home.Pitch.Place.At.Y - 7))); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); await Frames(20); await Snap("01-the-house-that-took-them-in"); _rig.Zoom(1 / 1.7f);
                // Next morning at the market, what anybody who looks at them is told.
                do Hour(); while (_frame.Hour != 11);
                if (!guest.Gone && guest.Trip is { Stays: >= 0, Homeward: false } && _frames.Where(p.Id, Part, _frame) is { Indoors: false } stall) { To(stall.At); await Frames(3); Open("person:" + p.Id); await Frames(5); await Snap("02-what-their-page-says"); ClosePage(); }
            }
            Family? out_ = Away(false); for (int d = 0; d < 240 && out_ == null; d++) { Days(1); out_ = Away(false); }
            if (out_ != null)
            {
                var t = out_.Trip!; var p = _realm.Souls[t.Who]; string fact = _frames.Describe(p.Id).Facts.FirstOrDefault(x => x.StartsWith("Sleeps under the cart")) ?? "the page does not say so";
                Check(fact.StartsWith("Sleeps under"), $"{p.Name} of {_realm.Places[t.From].Name} found no bed at {_realm.Places[t.To].Name} with {out_.Coins} coins: \"{fact}\", at {p.Health:0.00} of their strength");
                if (_frames.Where(p.Id, Part, _frame) is { } at) { To(at.At); await Frames(3); }
                Open("person:" + p.Id); await Frames(5); await Snap("03-under-the-cart"); ClosePage();
            }
            int a = _realm.NightsAtAnInn - inn, b = _realm.NightsWithAHousehold - with, c = _realm.NightsUnderTheCart - cart;
            Check(b > 0 && _realm.CountCoins() == _realm.CoinsBrought, $"since year five in this land: {a} nights at an inn, {b} with a household, {c} under the cart, and no coin made or lost");
        }
        async Task PlayBounty()
        {
            var me = _self!; do Hour(); while (_frame.Hour != 11); var place = _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); To(place.Centre); await Frames(5);
            int guards = _realm.Souls.Count(p => p.Alive && p.Calling == Job.Guard && _realm.Families[p.Family].Place == place.Id), kept = _realm.Places.Count(s => s.Living && _realm.Souls.Any(p => p.Alive && p.Calling == Job.Guard && _realm.Families[p.Family].Place == s.Id));
            var robber = _realm.Settle(1000); var harmed = _realm.Settle(1000); _realm.Drink(robber, MyPoint); _realm.Drink(harmed, MyPoint); long had = me.Coins;
            Open("jobs"); Check(_realm.WantedIn(place.Id).Count == 0, $"{place.Name} ({place.People} people, {guards} {(guards == 1 ? "guard" : "guards")}; {kept} of {_realm.Places.Count(s => s.Living)} villages keep one) is looking for nobody"); ClosePage();
            _realm.Wronged(CrimeKind.Robbery, robber, harmed, MyPoint, 200, new List<int>()); var told = _realm.TellOf(harmed, MyPoint); var all = _realm.WantedIn(place.Id);
            Check(all.Count == 1 && all[0].Price == 500 && _realm.WhyNotBringIn(me, robber, place.Id) is { } afoot && afoot.Contains("on their feet"), $"a stranger robs another of 200 by the well and the village is told ({told.Say}): {_realm.FineOn(robber, place.Id)} coins are held against them, {(all.Count == 1 ? all[0].Price : -1)} of it for whoever brings them in. {_realm.WhyNotBringIn(me, robber, place.Id)}");
            Open("jobs"); await Snap("01-people-talk-of-somebody"); FolkDo("folk:wanted"); await Snap("02-looked-for-and-on-their-feet");
            int saw = Enumerable.Range(0, _realm.Souls.Count).First(i => _realm.Souls[i].Alive && _realm.Souls[i].Clan < 0 && _realm.Families[_realm.Souls[i].Family].Place == place.Id);
            _realm.Wronged(CrimeKind.Blows, me, robber, MyPoint, 0, new List<int> { saw }); _realm.Hurt(robber, 100); Open("wanted"); await Snap("03-struck-down-by-the-well"); FolkDo("folk:bringin:0"); await Frames(10);
            Check(me.Coins == had + 500 && robber.Coins == 300 && harmed.Coins == 1200 && _realm.WantedIn(place.Id).Count == 0 && _realm.FineOn(me, place.Id) == 0 && !_realm.LookedFor(me, place.Id) && _realm.BroughtIn == 1, $"struck down in front of a villager and handed over: the robber pays 700 (has {robber.Coins} left), the one robbed has {harmed.Coins - 1000} back, the player has {me.Coins - had} of the fine, and {place.Name} holds nothing against the player for the blows");
            await Snap("04-handed-over"); ClosePage();
            // News of a wrong goes where people go: a second stranger kills at the same well, and days later another village is looking for them too.
            var killer = _realm.Settle(3000); var dead = _realm.Settle(0); _realm.Drink(killer, MyPoint); _realm.Drink(dead, MyPoint); _realm.Wronged(CrimeKind.Killing, killer, dead, MyPoint, 0, new List<int>()); _realm.TellOf(dead, MyPoint);
            int days = 0; Settlement? heard = null; for (; days < 40 && heard == null; days++) { _frames.Skip(24); heard = _realm.Places.Where(p => p.Living && p != place && _realm.FineOn(killer, p.Id) > 0).OrderByDescending(p => Map.Distance(p.Centre, place.Centre)).FirstOrDefault(); }
            Hour(); int know = _realm.Places.Count(p => p.Living && _realm.FineOn(killer, p.Id) > 0);
            Check(heard != null, heard == null ? $"after 40 days only {place.Name} is looking for the killer" : $"a killing by the well at {place.Name}: {days} days on {heard.Name}, {Map.Distance(heard.Centre, place.Centre) / 1000:0.0} km off, is looking for them too, for {_realm.PriceOn(killer, heard.Id):N0} coins; {know} of {_realm.Places.Count(p => p.Living)} villages know");
            if (heard != null) { To(heard.Centre); await Frames(5); Open("wanted"); await Snap("05-looked-for-in-another-village"); ClosePage(); }
        }
        async Task PlayCrowded()
        {
            var me = _self!; do Hour(); while (_frame.Hour != 11);
            double Eats(Family f) => Math.Max(0.3, f.Members.Sum(i => _realm.Souls[i].Years(_realm.Day) is var y && y < 3 ? 0.3 : y < 14 ? 0.65 : 1));
            double Larder(Family f) { double sum = 0; for (int w = 0; w <= (int)Ware.Cheese; w++) sum += f.Stock[w] * Callings.Feeds[w]; return sum; }
            Design? Larger(Family f)
            {
                var s = _realm.Places[f.Place]; int adults = f.Members.Count(i => _realm.Souls[i].Grown(_realm.Day));
                long purse = (long)(Math.Max(0, f.Coins - 4 * s.Market.DaysPay) * 0.8 / s.Market.Level) + 9000 + 4500 * Math.Min(3, adults);
                return Architect.Larger(f.Home!.Design, new Needs(_realm.Souls[f.Members[0]].Seed, f.Members.Count, f.Members.Select(i => _realm.Souls[i].Calling).FirstOrDefault(j => Callings.Of(j)?.Bench != null), purse), f.Home.Pitch);
            }
            void Stand(Point p) { _me.Teleport(Main.V(new Point(p.X, p.Y - 7))); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); }
            void Days(int n) { me.Lodges = true; _frames.Skip(24 * n - 1); me.Lodges = false; Hour(); }
            // Five years on, families have outgrown the houses they first built.
            if (_realm.Day < 5 * World.DaysPerYear) Days(5 * World.DaysPerYear - _realm.Day);
            Family? who = null; House? house = null; Design was = default; int people = 0; long coins = 0; double food = 0, pay = 0; _rig.Zoom(1.7f);
            for (int d = 0; d < 720 && who == null; d++)
            {
                // Whoever would add to their house, on the eve of the day their household thinks about it (once in sixty days).
                var next = _realm.Families.Where(f => !f.Gone && Realm.Roofed(f) && f.Home!.Complete && f.Members.Count > f.Home.Design.Beds * 2 && (_realm.Day + f.Id * 7) % 60 is 0 or 59 && Larger(f) != null && _realm.WithoutABed(f).Any(i => _realm.Souls[i].Years(_realm.Day) >= 12)).OrderBy(f => f.Coins).FirstOrDefault(f => !(f.Coins > 10 * _realm.Places[f.Place].Market.DaysPay) && Larder(f) > 12 * Eats(f));
                if (next == null) { Days(1); continue; }
                var h = next.Home!; var d0 = h.Design; int n0 = next.Members.Count; long c0 = next.Coins; double l0 = Larder(next) / Eats(next), p0 = _realm.Places[next.Place].Market.DaysPay;
                Stand(h.Pitch.Place.At); await Frames(20); await Snap("01a-more-of-them-than-beds");
                Days(1); if (h.Design == d0) Days(1);
                if (!next.Gone && next.Home == h && h.Design != d0) { who = next; house = h; was = d0; people = n0; coins = c0; food = l0; pay = p0; }
            }
            Check(who != null, who != null ? $"the {_realm.NameOf(who)} family at {_realm.Places[who.Place].Name}, {people} of them in a house with {(was.Beds == 1 ? "one bed" : $"{was.Beds} beds")}, {coins} coins in the purse (ten days' pay is {10 * pay:0}) and {food:0} days of food in the larder, drew their house again: {was.Wide} bays and {was.Storeys} {(was.Storeys == 1 ? "floor" : "floors")}{(was.Behind != Behind.Nothing ? " with a " + was.Behind.ToString().ToLower() + " behind" : "")} to {house!.Design.Wide} bays and {house.Design.Storeys} floors{(house.Design.Behind != Behind.Nothing ? " with a " + house.Design.Behind.ToString().ToLower() + " behind" : "")}, for {house.Design.Beds} beds" : "no crowded household without coin added to its house in two years");
            if (who == null || house == null) { _rig.Zoom(1 / 1.7f); return; }
            Check(house.Design.Beds > was.Beds && !house.Complete && Realm.Roofed(who), $"they go on living in it while it is added to, and {house.PlanksWanted(1000)} planks are still wanted");
            // One of those who sleep on the floor meanwhile, when they are about out of doors: what is known of them says so.
            int lies = -1; for (int hr = 0; hr < 72 && lies < 0; hr++) { if (_frame.Hour is >= 8 and <= 17) foreach (int i in _realm.WithoutABed(who)) if (_frames.Where(i, Part, _frame) is { Indoors: false }) { lies = i; break; } if (lies < 0) Hour(); }
            if (lies >= 0) { _rig.Zoom(1 / 1.7f); To(_frames.Where(lies, Part, _frame)!.Value.At); await Frames(3); Open("person:" + lies); await Frames(5); await Snap("01p-sleeps-on-the-floor"); ClosePage(); _rig.Zoom(1.7f); }
            Check(lies >= 0, lies >= 0 ? $"{_realm.Souls[lies].Name} is one of {_realm.WithoutABed(who).Count} who sleep on the floor until it is done, at {_realm.Souls[lies].Health:0.00} of their strength: {(_frames.Describe(lies).Facts.FirstOrDefault(x => x.StartsWith("Sleeps on the floor")) ?? "the page does not say so")}" : $"none of the {_realm.WithoutABed(who).Count} who sleep on the floor was about out of doors in three days");
            do Hour(); while (_frame.Hour != 11);
            int took = 0, shot = 0; for (; took < 400 && !house.Complete && !who.Gone && who.Home == house; took++) { Days(1); if (shot == 0 && took >= 4 && house.StandingShare < 1) { shot = 1; Stand(house.Pitch.Place.At); await Frames(20); await Snap("01b-while-they-add-to-it"); } }
            Check(house.Complete && who.Home == house, $"{took} days on it is done: {who.Members.Count} of them and {house.Design.Beds} beds"); Stand(house.Pitch.Place.At); await Frames(20); await Snap("01c-the-house-as-it-stands-now");
            Check(_realm.WithoutABed(who).Count == Math.Max(0, who.Members.Count - house.Beds * 2), $"and {(_realm.WithoutABed(who).Count == 0 ? "nobody of them sleeps on the floor any more" : $"{_realm.WithoutABed(who).Count} of them still sleep on the floor")}");
            Check(_houses != null, $"in the land {_realm.Families.Count(f => !f.Gone && Realm.Roofed(f) && f.Members.Count > f.Home!.Design.Beds * 2)} of {_realm.Families.Count(f => !f.Gone && Realm.Roofed(f))} households under a roof have more people than beds");
            _rig.Zoom(1 / 1.7f);
        }
        async Task PlayGuise()
        {
            var place = _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); To(new Point(place.Centre.X + 6, place.Centre.Y + 4)); await Frames(5); while (_frame.Hour != 10) Hour();
            FolkDo("folk:hood"); Check(!_self!.Hooded, "no hood to put up without one"); _self.Take(Ware.Cloth, 1); _self.Take(Ware.Clothes, 1); Open("mine"); await Snap("00p-no-hood"); FolkDo("folk:makehood"); FolkDo("folk:hood");
            Check(_self is { HasHood: true, Hooded: true } && _self.Has(Ware.Cloth) == 0, "cuts a hood out of a length of cloth and puts it up"); var (wont, of) = _realm.WaryIn(_self, place); Open("mine"); await Snap("00q-hood-up"); ClosePage();
            Check(true, $"with the hood up {wont} of {of} households in {place.Name} will not deal (fear of strangers {_realm.FearOfStrangers(place):0.00})");
            int victim = -1; for (int h = 0; h < 40 && victim < 0; h++) { if (_frame.Hour is >= 9 and <= 16) for (int i = 0; i < _frame.Count; i++) if (_realm.Souls[_frame.Walkers[i].Id] is { Clan: < 0, Alive: true, Calling: not Job.Guard } p && p.Grown(_realm.Day) && _realm.Families[p.Family].Coins > 400 && _frames.Where(p.Id, Part, _frame) is { Indoors: false } w && Map.Distance(w.At, place.Centre) < place.Streets.Reach) { victim = p.Id; break; } if (victim < 0) Hour(); }
            Check(victim >= 0, "somebody is about"); if (victim < 0) return; To(_frames.Where(victim, Part, _frame)!.Value.At); await Frames(3); Open("person:" + victim); long coins = _self.Coins; FolkDo("folk:rob:" + victim); ClosePage(); var deed = _realm.Wrongs.LastOrDefault();
            for (int h = 0; h < 30; h++) Hour(); var (named, told) = _realm.SoughtIn(_self); Open("mine"); await Snap("00r-looked-for"); FolkDo("folk:coat"); var after = _realm.SoughtIn(_self); Open("mine"); await Snap("00s-other-clothes"); ClosePage();
            Check(deed != null && _self.Coins > coins && after.Described == 0 && _self.Has(Ware.Clothes) == 0, $"robs somebody of {_self.Coins - coins} with the hood up: {deed?.Witnesses.Count} saw, guards have the name in {named} places and the clothes in {told}; in other clothes the name in {after.Named} and the clothes in {after.Described}");
        }
        // A troll camp when a stranger comes: who runs with the young, who stays by the hut, and what the stayers do once the stranger is among the huts.
        async Task PlayCamp()
        {
            var clan = _realm.Clans.Where(x => x.Living && x.Lurk == null).OrderByDescending(x => x.Members.Count(i => _realm.Souls[i].Calling != Job.Warrior)).FirstOrDefault(); Check(clan != null, "there is a troll camp"); if (clan == null) return;
            while (_frame.Hour != 12) Hour(); var others = clan.Members.Where(i => _realm.Souls[i].Calling != Job.Warrior).ToList(); int young = others.Count(i => _realm.Souls[i].Years(_realm.Day) < 14);
            To(new Point(clan.Camp.X + 150, clan.Camp.Y)); await Frames(5); await Snap("00t-camp-from-afar"); Check(!others.Any(i => _frames.HasRun(i) || _frames.StaysBy(i)), $"{clan.Name}'s camp, {clan.Members.Count} strong, {others.Count} of them no warriors, {young} young: at 150 m nobody stirs");
            To(new Point(clan.Camp.X + 85, clan.Camp.Y)); _realm.Drink(_self!, MyPoint); Hour(); int ran = others.Count(_frames.HasRun), stay = others.Count(_frames.StaysBy);
            Check(ran + stay == others.Count && ran >= young, $"at 85 m they have seen a stranger worth {_realm.Menace(_self!):0.0}: {ran} run, the {young} young among them, {stay} stay by their huts");
            if (others.Where(_frames.HasRun).Select(i => (i, w: _frames.Where(i, Part, _frame))).Where(k => k.w is { Indoors: false }).OrderBy(k => Map.Distance(k.w!.Value.At, clan.Camp)).Select(k => (int?)k.i).FirstOrDefault() is { } runner)
            { var at = _frames.Where(runner, Part, _frame)!.Value.At; To(new Point(at.X + 7, at.Y + 4)); await Frames(3); await Snap("00u-they-run"); Look(); Check(_hand == Hand.Person, _prompt); Open("person:" + runner); await Snap("00v-one-who-ran"); ClosePage(); Check(true, $"{_realm.Souls[runner].Name} is {Map.Distance(at, clan.Camp):0} m from the camp and going"); }
            // Away again, and back as somebody who has killed their kin: more of them run.
            To(new Point(clan.Camp.X + 3000, clan.Camp.Y)); _realm.Drink(_self!, MyPoint); Hour(); Check(!others.Any(i => _frames.HasRun(i) || _frames.StaysBy(i)), "the stranger gone, nobody is running any more");
            clan.Fears[_self!] = 1; To(new Point(clan.Camp.X + 85, clan.Camp.Y)); _realm.Drink(_self!, MyPoint); Hour(); int ran2 = others.Count(_frames.HasRun), stay2 = others.Count(_frames.StaysBy);
            await Frames(3); await Snap("00w-feared"); Check(ran2 >= ran && ran2 + stay2 == others.Count, $"back as somebody they know for a killer of trolls: {ran2} run, {stay2} stay"); clan.Fears.Remove(_self!);
            To(new Point(clan.Camp.X + 3000, clan.Camp.Y)); _realm.Drink(_self!, MyPoint); Hour();
            // Last, in among the huts: those who stayed have something in their hands, and use it.
            To(new Point(clan.Camp.X + 14, clan.Camp.Y + 3)); _realm.Drink(_self!, MyPoint); Hour(); stay = others.Count(_frames.StaysBy); int clubs = 0, plain = 0; for (int i = 0; i < _frame.Count; i++) if (_frames.StaysBy(_frame.Walkers[i].Id)) { if (_frame.Walkers[i].Look == Sim.Look.TrollWarrior) clubs++; else plain++; }
            int? stayer = others.Where(_frames.StaysBy).Where(i => _frames.Where(i, Part, _frame) is { Indoors: false }).Select(i => (int?)i).FirstOrDefault(); if (stayer is { } near) { var at = _frames.Where(near, Part, _frame)!.Value.At; To(new Point(at.X + 6, at.Y + 3)); }
            await Frames(2); await Snap("00x-among-the-huts"); Check(stay == 0 || clubs > 0 && plain == 0, $"among the huts {clubs} of the {stay} who stayed have taken up what lay to hand");
            if (stayer is { } one) { Open("person:" + one); await Snap("00y-one-who-stayed"); ClosePage(); } await Frames(40); Check(true, _self!.Health < 100 ? $"and they use it: health {_self.Health}" : "and nobody has struck yet");
        }
        // Thirst, a drink at the well, and where the households fetch theirs.
        async Task PlayWater()
        {
            var place = _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); Point dry = place.Centre;
            bool found = false; for (int i = 0; i < 200 && !found; i++) { var p = new Point(place.Centre.X + (260 + i * 12) * Math.Cos(i * 2.4), place.Centre.Y + (260 + i * 12) * Math.Sin(i * 2.4)); if (!_realm.Land.Wet(p) && _realm.Works.All(w => w.Plan != "well" || Map.Distance(w.Place.At, p) > 230) && LivingWorld.Sim.Land.Round(p, 230).All(c => _realm.Land.Kind[c] is not (Terrain.Brook or Terrain.River))) { dry = p; found = true; } }
            if (!found) { GD.Print("folk --   no dry ground near the biggest place"); return; }
            // A full skin is two days' water and each ale is a day's drink: thirst begins the day after the last of them.
            To(dry); await Frames(100); await Frames(5); double skin = _self!.Skin; int ale = (int)_self.Has(Ware.Ale), away = 1 + (int)skin + ale; _self.Take(Ware.Bread, 3 * away); _frames.Skip(24 * away - 1); Hour(); await Frames(5); await Snap("00m-thirsty");
            Check(_self.DaysDry > 0, $"{away} days from any water with {skin:0} in the skin{(ale > 0 ? $" and {ale} ale" : "")}: {_self.DaysDry} without a drink, health {_self.Health}");
            // The village they stand in may have no well of its own (a brook by the door): then it is the nearest one anywhere.
            var well = (place.Works.FirstOrDefault(w => w is { Plan: "well", Done: true }) ?? _realm.Places.SelectMany(p => p.Works).Where(w => w is { Plan: "well", Done: true }).OrderBy(w => Map.Distance(w.Place.At, MyPoint)).First()).Place.At; To(new Point(well.X + 3, well.Y + 2)); await Frames(100); await Snap("00n-at-the-well"); Check(_self.DaysDry == 0 && _self.Skin == Settler.SkinHolds, $"drinks at the well and fills the skin ({Map.Distance(MyPoint, well):0.0} m from it)");
            var fs = _realm.Families.Where(f => !f.Gone && f.Members.Count > 0).ToList(); var far = fs.Where(f => f.WaterFrom != Spring.None).OrderByDescending(f => f.WaterFar).First();
            Check(fs.All(f => f.Fetching > 0), $"{fs.Count(f => f.WaterFrom == Spring.Well)} households draw at {_realm.Places.Where(p => p.Living).Sum(p => p.Works.Count(w => w is { Plan: "well", Done: true }))} wells, {fs.Count(f => f.WaterFrom == Spring.Brook)} dip at a brook, {fs.Count(f => f.WaterFrom == Spring.River)} at the river; the farthest carry it {far.WaterFar:0} m, {far.Fetching:P0} of their day");
            To(far.WaterAt); await Frames(5); while (_frame.Hour != 7) Hour(); await Frames(30); await Snap("00o-where-they-fetch-it");
        }
        // What there is of guilds, and joining one where they would have the player.
        async Task PlayGuild()
        {
            if (OS.GetCmdlineUserArgs().Contains("--guild-only")) for (int n = 0; n < 100 && !_realm.Guilds.Any(g => Realm.OwnCrafts.Any(c => c.Job == g.Job)); n++) { _frames.Skip(24 * 10 - 1); Hour(); }
            if (_realm.Guilds.OrderByDescending(g => Realm.OwnCrafts.Any(c => c.Job == g.Job)).ThenByDescending(g => g.Fellows.Count).FirstOrDefault() is not { } g) { GD.Print("folk --   nobody has a guild yet"); return; }
            var place = _realm.Places[_realm.Markets[g.Market].Seat]; To(place.Centre); await Frames(5); Open("jobs"); await Snap("00f-work-page"); Open("guild"); await Snap("00g-guilds"); ClosePage();
            Bench? own = null; if (Realm.OwnCrafts.Any(c => c.Job == g.Job)) for (int i = 0; i < 400 && own == null; i++) own = _realm.BeginShop(_self!, new Point(place.Centre.X + (9 + i * 0.25) * Math.Cos(i * 2.4), place.Centre.Y + (9 + i * 0.25) * Math.Sin(i * 2.4)), g.Job);
            if (own != null) { own.Gear.Ready = true; _realm.Bring(_self!, g.Due); Agree("guild", t => t.Id == $"guild.{g.Id}"); Open("guild"); await Snap("00h-in-the-guild"); ClosePage(); Check(_realm.GuildOf(_self!) == g, $"is one of the {Callings.Of(g.Job)!.Name}s' guild"); FolkDo("folk:leaveguild"); _realm.LeaveShop(own); }
            // A day at somebody's bench, and asking a craft that has no guild.
            if (_realm.Places.Where(p => p.Living).Select(p => (p, b: _realm.BenchesToHire(_self!, p.Centre))).FirstOrDefault(k => k.b.Count > 0) is { p: not null } idle)
            {
                To(idle.p.Centre); await Frames(3); _realm.Bring(_self!, idle.b[0].Price); Open("shop"); await Snap("00k-benches-to-hire"); Agree("benches", t => t.Id == $"bench.{idle.b[0].Family}.{(int)idle.b[0].Job}"); await Quick("00l-a-bench-for-the-day-in-the-box"); ClosePage(); var mine = _realm.Benches.FirstOrDefault(k => k.Keeper == _self && k.Lent >= 0); Check(mine != null, $"hires {Callings.Of(idle.b[0].Job)!.KitName} for {idle.b[0].Price} coins");
                if (mine != null) { _me.Teleport(Main.V(mine.At)); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); await Frames(20); Look(); Check(_hand == Hand.Shop, $"{_prompt} ({Map.Distance(MyPoint, mine.At):0.0} m from it)"); Open("shop"); await Snap("00l-at-their-bench"); ClosePage(); _realm.LeaveShop(mine); }
            }
            else GD.Print("folk --   no bench stands idle");
            Check(true, $"{_realm.Guilds.Count} guilds, {g.Fellows.Count} {Callings.Of(g.Job)!.Name}s in one, {_realm.BenchesLent} days at somebody else's bench");
        }
        // A workshop of their own: a loom, from planks to cloth.
        async Task PlayShop()
        {
            var place = _frame.Places.OrderByDescending(p => p.People).First(); Point? spot = null; for (int i = 0; i < 300 && spot == null; i++) { var p = new Point(place.Centre.X + (9 + i * 0.25) * Math.Cos(i * 2.4), place.Centre.Y + (9 + i * 0.25) * Math.Sin(i * 2.4)); if (_realm.NoShop(_self!, p) == null && Clear(p) is { } q && Map.Distance(p, q) < 0.5) spot = p; }
            Check(spot != null, "there is room for a workshop"); if (spot is not { } at) return; To(at); await Frames(5); Open("shop"); await Snap("00a-workshop-page"); _self!.Take(Ware.Plank, 10); _self.Take(Ware.Tool, 2); FolkDo("folk:beginshop:" + (int)Job.Weaver); ClosePage(); Check(_realm.ShopAt(_self, at) != null, "begins one"); if (_realm.ShopAt(_self, at) is not { } x) return;
            Look(); Check(_hand == Hand.Shop, _prompt); Use(); await Frames(150); Check(x.Gear.Built > 0, $"works on it: {x.Gear.Built:0.00} days in"); for (int d = 0; d < 12 && !x.Gear.Ready; d++) { while (_realm.WorkShop(_self, at).Done && !x.Gear.Ready) { } if (!x.Gear.Ready) for (int h = 0; h < 24; h++) Hour(); } Check(x.Gear.Ready, "the loom stands"); while (_frame.Hour != 11 || _self.DayLeft(_realm.Day) < 0.9) Hour();
            _self.Take(Ware.Wool, 9); To(new Point(at.X + 1.2, at.Y + 1.2)); await Frames(30); Look(); Use(); await Frames(40); await Snap("00b-at-the-loom"); await Frames(130); while (_realm.WorkShop(_self, MyPoint).Done) { } Check(_self.Has(Ware.Cloth) > 0, $"weaves {_self.Has(Ware.Cloth)} cloth, {_self.Has(Ware.Wool)} wool left"); Open("shop"); await Snap("00c-my-workshop");
            // Somebody else at the bench: wool laid by, wages in the till, and word that there is a day's work.
            _self.Take(Ware.Wool, 12); long wage = _realm.HandAsks(x) * 2; FolkDo("folk:layby"); FolkDo($"folk:benchtill:{Math.Min(_self.Coins, wage * 2)}"); FolkDo($"folk:seekhand:{wage}"); Check(x.Till >= wage && x.Most > 0 && x.Has(Ware.Wool) >= 12, $"lays {x.Has(Ware.Wool)} wool by, {x.Till} in the till, offers {x.Most}"); await Snap("00d-help-asked"); ClosePage();
            int cloth = x.Has(Ware.Cloth); for (int h = 0; h < 49 && x.HandOn < 0; h++) Hour(); Check(x.HandOn >= 0 && x.Has(Ware.Cloth) > cloth, $"help comes: {x.Word}"); while (_frame.Hour != 10) Hour(); await Frames(40); await Snap("00e-help-at-the-loom"); Open("shop"); await Snap("00f-help-came"); ClosePage(); _realm.LeaveShop(x);
        }
        try
        {
            _frames.Skip(24 * World.DaysPerYear * 6 + 3); do Hour(); while (_frame.Hour != 11 || _frame.Counters.Length == 0);
            _rig.Jump(Main.V(_frame.Places.OrderByDescending(p => p.People).First().Centre), 150, 0.5f, false);
            Walk(true); Check(_afoot && _self is { Coins: 500 }, "a newcomer steps into the land with 500 coins");
            if (!OS.GetCmdlineUserArgs().Any(x => x is "--empty-only" or "--gate-only" or "--bounty-only" or "--road-only" or "--trust-only" or "--service-only" or "--raid-only" or "--stand-only" or "--clan-only" or "--box-only" or "--stalls-only" or "--away-only" or "--crowded-only" or "--ruin-only" or "--wear-only" or "--cheer-only" or "--door-only" or "--bar-only" or "--guest-only" or "--inn-only" or "--bed-only" or "--walls-only" or "--chest-only" or "--camp-only" or "--guise-only" or "--water-only" or "--fight-only" or "--muster-only" or "--guild-only" or "--stone-only")) await PlayShop();
            if (!OS.GetCmdlineUserArgs().Any(x => x is "--empty-only" or "--gate-only" or "--bounty-only" or "--road-only" or "--trust-only" or "--service-only" or "--raid-only" or "--stand-only" or "--clan-only" or "--box-only" or "--stalls-only" or "--away-only" or "--crowded-only" or "--ruin-only" or "--wear-only" or "--cheer-only" or "--door-only" or "--bar-only" or "--guest-only" or "--inn-only" or "--bed-only" or "--walls-only" or "--chest-only" or "--camp-only" or "--guise-only" or "--water-only" or "--fight-only" or "--shop-only" or "--muster-only" or "--stone-only")) await PlayGuild();
            if (!OS.GetCmdlineUserArgs().Any(x => x is "--empty-only" or "--gate-only" or "--bounty-only" or "--road-only" or "--trust-only" or "--service-only" or "--raid-only" or "--stand-only" or "--clan-only" or "--box-only" or "--stalls-only" or "--away-only" or "--crowded-only" or "--ruin-only" or "--wear-only" or "--cheer-only" or "--door-only" or "--bar-only" or "--guest-only" or "--inn-only" or "--bed-only" or "--walls-only" or "--chest-only" or "--camp-only" or "--guise-only" or "--water-only" or "--fight-only" or "--shop-only" or "--muster-only" or "--guild-only")) await PlayStone();
            if (!OS.GetCmdlineUserArgs().Any(x => x is "--empty-only" or "--gate-only" or "--bounty-only" or "--road-only" or "--trust-only" or "--service-only" or "--raid-only" or "--stand-only" or "--clan-only" or "--box-only" or "--stalls-only" or "--away-only" or "--crowded-only" or "--ruin-only" or "--wear-only" or "--cheer-only" or "--door-only" or "--bar-only" or "--guest-only" or "--inn-only" or "--bed-only" or "--walls-only" or "--chest-only" or "--camp-only" or "--guise-only" or "--water-only" or "--fight-only" or "--shop-only" or "--guild-only" or "--stone-only")) await PlayMuster();
            if (!OS.GetCmdlineUserArgs().Any(x => x is "--empty-only" or "--gate-only" or "--bounty-only" or "--road-only" or "--trust-only" or "--service-only" or "--raid-only" or "--stand-only" or "--clan-only" or "--box-only" or "--stalls-only" or "--away-only" or "--crowded-only" or "--ruin-only" or "--wear-only" or "--cheer-only" or "--door-only" or "--bar-only" or "--guest-only" or "--inn-only" or "--bed-only" or "--walls-only" or "--chest-only" or "--camp-only" or "--guise-only" or "--fight-only" or "--shop-only" or "--muster-only" or "--guild-only" or "--stone-only")) await PlayWater();
            if (OS.GetCmdlineUserArgs().Contains("--guise-only")) await PlayGuise();
            if (OS.GetCmdlineUserArgs().Contains("--camp-only")) await PlayCamp();
            if (OS.GetCmdlineUserArgs().Contains("--chest-only")) await PlayChest();
            if (OS.GetCmdlineUserArgs().Contains("--walls-only")) await PlayWalls();
            if (OS.GetCmdlineUserArgs().Contains("--bed-only")) await PlayBed();
            if (OS.GetCmdlineUserArgs().Contains("--inn-only")) await PlayGuests();
            if (OS.GetCmdlineUserArgs().Contains("--guest-only")) await PlayGuest();
            if (OS.GetCmdlineUserArgs().Contains("--bar-only")) await PlayBar();
            if (OS.GetCmdlineUserArgs().Contains("--door-only")) await PlayDoor();
            if (OS.GetCmdlineUserArgs().Contains("--cheer-only")) await PlayCheer();
            if (OS.GetCmdlineUserArgs().Contains("--wear-only")) await PlayWear();
            if (OS.GetCmdlineUserArgs().Contains("--ruin-only")) await PlayRuin();
            if (OS.GetCmdlineUserArgs().Contains("--empty-only")) await PlayEmpty();
            if (OS.GetCmdlineUserArgs().Contains("--crowded-only")) await PlayCrowded();
            if (OS.GetCmdlineUserArgs().Contains("--gate-only")) await PlayGate();
            if (OS.GetCmdlineUserArgs().Contains("--bounty-only")) await PlayBounty();
            if (OS.GetCmdlineUserArgs().Contains("--road-only")) await PlayRoad();
            if (OS.GetCmdlineUserArgs().Contains("--trust-only")) await PlayTrust();
            if (OS.GetCmdlineUserArgs().Contains("--service-only")) await PlayService();
            if (OS.GetCmdlineUserArgs().Contains("--raid-only")) await PlayRaid();
            if (OS.GetCmdlineUserArgs().Contains("--stand-only")) await PlayStand();
            if (OS.GetCmdlineUserArgs().Contains("--clan-only")) await PlayClan();
            if (OS.GetCmdlineUserArgs().Contains("--stalls-only")) await PlayStalls();
            if (OS.GetCmdlineUserArgs().Contains("--box-only")) await PlayBox();
            if (OS.GetCmdlineUserArgs().Contains("--away-only")) await PlayAway();
            // These two are whole in themselves: the fighting and the saving further down are not run after them.
            if (OS.GetCmdlineUserArgs().Any(x => x is "--gate-only" or "--bounty-only" or "--road-only" or "--trust-only" or "--service-only" or "--raid-only" or "--stand-only" or "--clan-only" or "--box-only" or "--stalls-only" or "--away-only")) { GetTree().Quit(bad == 0 ? 0 : 1); return; }
            if (!OS.GetCmdlineUserArgs().Any(x => x is "--empty-only" or "--gate-only" or "--bounty-only" or "--road-only" or "--trust-only" or "--service-only" or "--raid-only" or "--stand-only" or "--clan-only" or "--box-only" or "--stalls-only" or "--away-only" or "--crowded-only" or "--ruin-only" or "--wear-only" or "--cheer-only" or "--door-only" or "--bar-only" or "--guest-only" or "--inn-only" or "--bed-only" or "--walls-only" or "--chest-only" or "--camp-only" or "--guise-only" or "--water-only" or "--fight-only" or "--shop-only" or "--muster-only" or "--guild-only" or "--stone-only"))
            {
            await Snap("01-on-foot"); var start = _me.Feet; _me.Goal = start + new Vector3(3, 0, 2); await Frames(40); Check(_me.Feet.DistanceTo(start) > 2, $"and walks: {_me.Feet.DistanceTo(start):0.0} m");

            Counter stall = default; foreach (var one in _frame.Counters.Where(x => x.Family >= 0 && _realm.Dealing(_self!, x.Family).Any(b => b.Sells && b.Price <= 200))) { stall = one; To(one.At); Look(); if (_hand == Hand.Stall && _handId == one.Family) break; }
            Check(_hand == Hand.Stall, $"at a stall: {_prompt}"); Use(); await Snap("02-a-stall");
            var deal = _realm.Dealing(_self!, _handId).First(b => b.Sells && b.Price <= 200); long coins = _self!.Coins; Do($"lift:{(int)deal.What}:1"); Do("even"); Do($"shake:{_box?.Stamp}"); Check(_self.Coins == coins - deal.Price && _self.Has(deal.What) == 1, $"buys {deal.What} for {deal.Price} in the trade box"); ClosePage();

            // Straight at the counter, from in front and from the side: it stands in the way of them and of a troll.
            await Frames(4); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); var here = MyPoint; double off = Map.Distance(here, stall.At); var past = new Point(2 * stall.At.X - here.X, 2 * stall.At.Y - here.Y); double least = off;
            _me.Goal = Main.V(past); for (int i = 0; i < 90; i++) { await Frames(1); least = Math.Min(least, Map.Distance(MyPoint, stall.At)); } Check(least < off - 0.3 && least > 0.7, $"walks up to the stall and no further: {off:0.0} m, then {least:0.0} m"); Check(!Free(here, past), "and a troll cannot run through it"); Look();

            var towns = _frame.Places.OrderByDescending(p => p.People).ToList(); var town = towns[0]; int can = -1, going = 0; foreach (var p in towns) { town = p; To(p.Centre); Open("jobs"); var work = _realm.Terms(_self, p.Id, Talk.Work, MyPoint); going = work.Count; can = work.FindIndex(t => t.No == null); if (can >= 0) break; } await Snap("03-work"); Check(can >= 0, $"{going} jobs going in {town.Name}, all in the trade box");
            if (can >= 0) { Agree("jobs", t => t.No == null); Check(_heading != null, $"takes one: {_heading?.Job.Text}"); Open("mine"); await Snap("04-you"); ClosePage(); }

            int c = Enumerable.Range(0, _frame.Trees.Length).Where(i => _frame.Trees[i] > 120 && !_realm.ByWater(LivingWorld.Sim.Land.Middle(i))).OrderBy(i => Map.Distance(LivingWorld.Sim.Land.Middle(i), town.Centre)).First(); To(LivingWorld.Sim.Land.Middle(c)); Look(); Check(_hand == Hand.Tree, $"in the wood: {_prompt}"); Use(); await Frames(90); await Snap("05-felling"); for (int k = 0; k < 1300 && _felling > 0; k++) await Frames(1); Check(_self.Has(Ware.Log) > 0, $"{_self.Has(Ware.Log)} logs");
            int greens = _self.Has(Ware.Greens); for (int k = 0; k < 4 && _self.Has(Ware.Greens) == greens; k++) { Seek(Wild.Greens); await Frames(40); if (k == 0) await Snap("05b-gathering"); await Frames(120); } Check(_self.Has(Ware.Greens) > greens, $"gathers {_self.Has(Ware.Greens) - greens} greens"); Seek(Wild.Game); await Frames(150); Check(!Busy, $"hunts: {_self.Has(Ware.Meat)} meat, {_self.Has(Ware.Hide)} hides");
            Point? bank = null; foreach (int k in LivingWorld.Sim.Land.Round(town.Centre, 2400).Where(k => _realm.Land.Kind[k] is Terrain.River or Terrain.Brook).OrderBy(k => Map.Distance(LivingWorld.Sim.Land.Middle(k), town.Centre)).Take(60)) { var q = LivingWorld.Sim.Land.Middle(k); for (int a = 0; a < 8 && bank == null; a++) { var e = new Point(q.X + 19 * Math.Cos(a * 0.785), q.Y + 19 * Math.Sin(a * 0.785)); if (!_realm.Land.Wet(e) && _realm.ByWater(e)) bank = e; } if (bank != null) break; }
            if (bank is { } edge) { _me.Teleport(Main.V(edge)); Look(); Check(_hand == Hand.Water, $"at the water: {_prompt}"); for (int k = 0; k < 5 && _self.Has(Ware.Fish) == 0; k++) { Seek(Wild.Fish); await Frames(50); if (k == 0) await Snap("05c-fishing"); await Frames(110); } Check(_self.Has(Ware.Fish) > 0, $"catches {_self.Has(Ware.Fish)} fish"); }
            To(town.Centre); Open("beds"); await Snap("05d-a-bed"); var beds = _realm.Beds(_self, town.Id); Check(beds.Count > 0, $"{beds.Count} beds to be had in {town.Name}"); if (beds.Count > 0 && beds[0].Price <= _self.Coins) { Agree("beds", t => t.Id == $"bed.{beds[0].Family}"); Check(_self.Bed == beds[0].Family, $"takes one for {_self.BedCosts} a night"); } ClosePage();

            To(town.Centre); FolkDo("folk:open"); Check(_realm.Booths.Count == 0, "no stall without planks for it"); _self.Take(Ware.Plank, Realm.StallPlanks); FolkDo("folk:open"); var b = _realm.Booths.LastOrDefault(); Check(b != null, "takes a stall");
            if (b != null) { FolkDo("folk:shelve:" + (int)Ware.Log); FolkDo("folk:till:100"); Agree("hands", t => t.Id.StartsWith($"clerk.{b.Id}.")); Open("stall"); FolkDo($"folk:bid:{(int)Ware.Grain}:10:200"); Check(b.Wanted(Ware.Grain) == 10 && b.Bid(Ware.Grain) == 200, "and buys grain"); Check(b.Has(Ware.Log) > 0 && b.Clerk >= 0, "with logs on it and a helper"); await Snap("06-own-stall"); ClosePage(); }

            // Land of their own: a strip, a spell at the plough, the neighbours' oxen, beasts, a cart and somebody to help.
            var village = towns.First(p => _realm.Places[p.Id].Fat >= 0.6 || _realm.Places[p.Id].Flock < 1); Croft? strip = null; for (int k = 0; k < 300 && strip == null; k++) { double a = k * 2.4, q = 90 + k * 2; var p = new Point(village.Centre.X + q * Math.Cos(a), village.Centre.Y + q * Math.Sin(a)); if (_realm.GroundAt(_self, p) is { No: null, What: Footing.Free or Footing.Beside } || k > 200 && _realm.GroundAt(_self, p) is { No: null, What: Footing.New }) { _me.Teleport(Main.V(p)); Do("folk:ground"); strip = _realm.HoldingOf(_self)?.Strips.FirstOrDefault(); } }
            Check(strip != null, $"takes a strip of {strip?.Size * Croft.Acre:0} square metres, in a field of {strip?.In.Strips.Count}, day {_realm.Day % World.DaysPerYear}");
            if (strip != null)
            {
                To(strip.At); Look(); Check(_hand == Hand.Ground, $"on it: {_prompt}"); while (_self.Has(Ware.Grain) < 20 && _self.Take(Ware.Grain, 20) > 0) { } var hold = _realm.HoldingOf(_self)!; double was = strip.Rough + 1 - strip.Sown; for (int k = 0; k < 4; k++) { Use(); await Frames(40); if (k == 0) await Snap("06b-at-the-plough"); await Frames(110); } Check(_realm.Season != 0 && strip.Rough <= 0 || strip.Rough + 1 - strip.Sown < was, $"works it: {strip.Rough:0.0} days to clear, {strip.Sown:0.00} sown"); Check(_self.DayLeft(_realm.Day) < 0.01, "until the day's work is done");
                _self.Take(Ware.Beast, 4); _self.Take(Ware.Tool, 1); _self.Take(Ware.Plank, Realm.PlanksForACart); _me.Goal = _me.Feet + new Vector3(9, 0, 3); await Frames(60); await Snap("06c-beasts-on-the-rope"); Do("folk:cart"); Check(_self.HasCart, "makes a cart"); Do("folk:turnout"); Check(hold.Beasts == 4 && _self.Has(Ware.Beast) == 0, $"{hold.Beasts} beasts at grass"); var field = MyPoint; To(_realm.Places[hold.Place].Centre); bool asked = Agree("hands", t => t.Id.StartsWith("fieldhand.")); ClosePage(); To(field); if (!asked) GD.Print($"folk --   no field hand was to be asked for in {_realm.Places[hold.Place].Name}: {_self.Coins} coins on the player"); Check(hold.Purse > 0 && hold.Hands == 1, $"asks in the box for somebody to help, at up to {hold.Most} a day, and {hold.Purse} are put by"); Open("land"); await Snap("06d-land-and-beasts"); ClosePage();
                int day = _realm.Day; while (_realm.Day == day) Hour(); Hour(); Do("folk:breakin"); Check(hold.Oxen == 1, "next day an ox is broken in"); Do("folk:hitch"); Check(_self.Hitched, "and put before the cart"); _me.Goal = _me.Feet + new Vector3(-12, 0, 5); await Frames(60); await Snap("06e-ox-and-cart"); Do("folk:unhitch"); while (_frame.Hour != 11) Hour(); To(hold.At); await Frames(30); await Snap("06f-the-heap"); GD.Print($"folk --   {hold.Came} came to help, {hold.Purse} left to pay them, {hold.Word}");
            }

            // A horse, from whoever has one to sell.
            var from = _realm.Places.Where(p => p.Living).Select(p => (P: p, Has: _realm.HorsesFor(_self, p.Centre))).FirstOrDefault(x => x.Has.Count > 0);
            for (int d = 0; d < 60 && from.P == null; d++) { for (int h = 0; h < 24; h++) Hour(); from = _realm.Places.Where(p => p.Living).Select(p => (P: p, Has: _realm.HorsesFor(_self, p.Centre))).FirstOrDefault(x => x.Has.Count > 0); }
            if (from.P == null) GD.Print("folk --   nobody in the land has a horse to sell");
            else
            {
                To(from.P.Centre); var (keeps, asks) = from.Has[0]; _realm.Bring(_self, asks - _self.Coins); Open("land"); await Snap("06g-a-horse-for-sale"); Agree("horses", t => t.Id == $"horse.{keeps}"); await Quick("06h-a-horse-agreed-in-the-box"); Check(_self.HasHorse, $"buys a horse in {from.P.Name} for {asks}"); ClosePage(); To(new Point(from.P.Centre.X + from.P.Streets.Reach + 30, from.P.Centre.Y)); await Frames(5);
                Vector3 set = _me.Feet; _me.Goal = set + new Vector3(60, 0, 8); await Frames(30); float afoot = set.DistanceTo(_me.Feet); await Snap("06h-leading-it"); Mount(true); set = _me.Feet; _me.Goal = set + new Vector3(60, 0, 8); await Frames(30); float ridden = set.DistanceTo(_me.Feet); await Snap("06i-in-the-saddle"); Check(_self.Riding && ridden > afoot * 1.4, $"rides: {ridden:0.0} m in the time {afoot:0.0} m took on foot"); Mount(false); To(from.P.Centre); Do("folk:hitchhorse"); Check(_self is { Hitched: true, ByHorse: true }, "puts it before the cart"); To(new Point(from.P.Centre.X + from.P.Streets.Reach + 30, from.P.Centre.Y)); _me.Goal = _me.Feet + new Vector3(12, 0, 3); await Frames(60); await Snap("06j-horse-and-cart"); Do("folk:unhitch"); Check(!_self.Hitched, "and takes it out");
            }

            int victim = -1; for (int h = 0; h < 40 && victim < 0; h++) { Hour(); if (_frame.Hour is < 9 or > 16) continue; for (int i = 0; i < _frame.Count; i++) if (_realm.Souls[_frame.Walkers[i].Id] is { Clan: < 0, Alive: true, Calling: not Job.Guard } p && p.Grown(_realm.Day) && _realm.Families[p.Family].Coins > 400 && _frames.Where(p.Id, Part, _frame) is { Indoors: false } w && Map.Distance(w.At, town.Centre) < town.Reach) { victim = p.Id; break; } }
            Check(victim >= 0, "somebody is about"); To(_frames.Where(victim, Part, _frame)!.Value.At); await Frames(3); Open("person:" + victim); await Snap("07-somebody"); coins = _self.Coins; FolkDo("folk:rob:" + victim); Check(_self.Coins > coins && _realm.Wrongs.Count == 1, $"robs them of {_self.Coins - coins}; {_realm.Wrongs.LastOrDefault()?.Witnesses.Count} saw"); ClosePage();

            // The town learns of it overnight. Then a guard who meets them runs after them and takes them.
            int guard = -1; for (int h = 0; h < 24 * 5 && guard < 0; h++) { Hour(); for (int i = 0; i < _frame.Count; i++) if (_frame.Walkers[i].Look == Sim.Look.Guard && _realm.LookedFor(_self, _realm.Families[_realm.Souls[_frame.Walkers[i].Id].Family].Place) && _frames.Where(_frame.Walkers[i].Id, Part, _frame) is { Indoors: false }) { guard = _frame.Walkers[i].Id; break; } }
            if (guard < 0) GD.Print("folk --   no guard of a place that wants them came by, so nobody gave chase");
            else { var g = _frames.Where(guard, Part, _frame)!.Value.At; foreach (var (x, y) in new[] { (10, 4), (-10, 4), (4, -10), (-4, 10), (6, 3), (-6, -3) }) { To(new Point(g.X + x, g.Y + y)); if (Map.Distance(MyPoint, g) < Justice.GuardKnowsAt - 3) break; } bool came = false; GD.Print($"folk --   a guard {Map.Distance(MyPoint, g):0} m off"); for (int n = 0; n < 83; n++) { await Frames(1); came |= _chase.Count > 0 || _realm.Wrongs.Count == 0; } Check(came, "a guard comes after them"); await Snap("08-taken"); Check(_realm.Wrongs.Count == 0, "and takes them"); if (_skip != null) await _skip; _skip = null; }
            }
            // Out to the trolls, with a spear in hand.
            var clan = _realm.Clans.Where(x => x.Members.Any(i => _realm.Souls[i].Calling == Job.Warrior)).OrderByDescending(x => x.Members.Count).FirstOrDefault(); int foe = -1;
            for (int h = 0; h < 48 && clan != null && foe < 0; h++) { Hour(); for (int i = 0; i < _frame.Count; i++) if (_frame.Walkers[i].Look == Sim.Look.TrollWarrior && _frames.Where(_frame.Walkers[i].Id, Part, _frame) is { Indoors: false }) { foe = _frame.Walkers[i].Id; break; } }
            Check(foe >= 0, "a troll warrior is about");
            if (foe >= 0)
            {
                var family = _realm.Families.FirstOrDefault(x => !x.Gone && _realm.Forges(_self, x.Id).Any(y => y.Price <= _self.Coins)); if (family != null) { var x = _realm.Forges(_self, family.Id).First(y => y.Price <= _self.Coins); Check(_realm.Forge(_self, family.Id, x.Arm), $"a smith makes {Combat.Of(x.Arm).Name} for {x.Price}"); }
                TakeUp(_self.Owns(Arm.Spear) ? Arm.Spear : Arm.Axe); var w = _frames.Where(foe, Part, _frame)!.Value.At; To(new Point(w.X + 2.6, w.Y)); int fell = _self.Trophies; bool fought = false, seen = false;
                for (int n = 0; n < 260 && _downFor < 0 && _self.Trophies == fell; n++)
                {
                    await Frames(1); fought |= _fray!.Foes.Count > 0; if (n >= 3 && !seen && _fray.Foes.Count > 0) { seen = true; await Snap("09-a-fight"); }
                    if (_fray.Foes.OrderBy(q => Map.Distance(q.At, MyPoint)).FirstOrDefault() is { } q0) Strike(Math.Atan2(q0.At.Y - MyPoint.Y, q0.At.X - MyPoint.X));
                }
                Check(fought && !Deep(MyPoint), $"trolls fight when somebody comes at them, on {_realm.Land.KindAt(MyPoint)}"); Check(_self.Trophies > fell || _downFor >= 0 || _fray!.Foes.Count == 0, _self.Trophies > fell ? $"one goes down, health {_self.Health}" : _downFor >= 0 ? "the player is struck down" : "the troll has had enough and goes");
                // And with nothing in hand, until they are beaten.
                TakeUp(Arm.None);
                for (int n = 0; n < 200 && _downFor < 0; n++)
                {
                    if (_fray!.Foes.Count == 0) for (int i = 0; i < _frame.Count; i++) if (_frame.Walkers[i] is { Look: Sim.Look.TrollWarrior } o && !_downed.Contains(o.Id) && _frames.Where(o.Id, Part, _frame) is { Indoors: false } there) { To(new Point(there.At.X + 2, there.At.Y)); break; }
                    await Frames(1);
                }
                Check(_downFor >= 0, "and they can be beaten"); if (_downFor >= 0) { for (int n = 0; n < 90 && _downFor >= 0; n++) await Frames(1); Check(_self.Health == Combat.WakesWith && _realm.PlaceAt(MyPoint) != null, $"and comes round in {_realm.PlaceAt(MyPoint)?.Name}"); await Snap("10-come-round"); }
            }
            // A starving troll among the houses at midday, and then two: some of those about come to help, and some get away.
            var fierce = _realm.Clans.SelectMany(x => x.Members).Where(i => _realm.Souls[i].Calling == Job.Warrior && !_downed.Contains(i)).Take(2).ToList();
            if (fierce.Count == 2)
            {
                do Hour(); while (_frame.Hour != 11); _self!.Restore(100); TakeUp(Arm.Axe); var abroad = new List<Point>(); for (int i = 0; i < _frame.Count; i++) if (_realm.Souls[_frame.Walkers[i].Id] is { Clan: < 0 } p && p.Grown(_realm.Day) && _frames.Where(p.Id, Part, _frame) is { Indoors: false } w && _realm.PlaceAt(w.At) != null) abroad.Add(w.At);
                To(abroad.OrderByDescending(q => abroad.Count(o => Map.Distance(o, q) < 20)).First()); await Frames(3); var me = MyPoint; foreach (var x in _realm.Clans) x.Food = 0; _fray!.Join(fierce[0], new(me.X + 6, me.Y), 0);
                int came = 0, ran = 0, mostCame = 0, hurt = _hurt.Count; bool shot = false; var ever = new HashSet<int>();
                for (int n = 0; n < 260 && _downFor < 0 && _fray.Foes.Count > 0; n++)
                {
                    if (n == 60) _fray.Join(fierce[1], new(me.X + 5, me.Y + 5), 0);
                    await Frames(1); foreach (var a in _fray.Allies) if (ever.Add(a.Id)) { if (a.Stands) came++; else ran++; } mostCame = Math.Max(mostCame, _fray.Allies.Count(a => a.Stands));
                    if (!shot && _fray.Allies.Any(a => a.Doing == AllyDoing.Swinging)) { shot = true; await Snap("11-side-by-side"); }
                    if (n % 3 == 0 && _fray.Foes.OrderBy(q => Map.Distance(q.At, MyPoint)).FirstOrDefault() is { } q1) Strike(Math.Atan2(q1.At.Y - MyPoint.Y, q1.At.X - MyPoint.X));
                }
                await Snap("12-after"); Check(came > 0 || ran > 0 && _realm.Wrongs.Count > 0, $"{(_realm.Wrongs.Count > 0 ? "to one they know for a robber " : "")}{came} come to help, {ran} run, {_hurt.Count - hurt} struck down, {_fray.Foes.Count} trolls left, health {_self.Health}"); if (_downFor >= 0) for (int n = 0; n < 90 && _downFor >= 0; n++) await Frames(1); EndFray();
            }
            // A guard on the far side of a house comes round it, not through it.
            int runner = _realm.Souls.First(p => p.Alive && p.Clan < 0).Id, houses = 0, through = 0, caught = 0; var stood = MyPoint;
            foreach (var h in _realm.Houses.Where(h => h.Complete).OrderBy(h => Map.Distance(h.Pitch.Place.At, stood)).Take(5))
            {
                var pitch = h.Pitch; houses++; To(pitch.On(0, 9)); _self!.Restore(100); await Frames(2); _chase.Clear(); _chase[runner] = Main.V(Clear(pitch.On(0, -14)) ?? pitch.On(0, -14)); var was = new Point(_chase[runner].X, -_chase[runner].Z);
                _trail = new();
                for (int n = 0; n < 160; n++) { await Frames(1); foreach (var q in _trail) { if (!Free(was, q)) through++; was = q; } _trail.Clear(); if (!_chase.ContainsKey(runner)) { caught++; break; } }
                _trail = null;
            }
            Check(through == 0 && caught >= houses - 1, $"a guard runs round {houses} houses: {through} steps through a wall, catches the player at {caught}");
            await KeptAndOpened(dir, Check, Frames, Snap);
            Walk(false); Check(!_afoot, "and back up to the view from above"); Check(_realm.CountCoins() == _realm.CoinsBrought, "no coin made or lost");
        }
        catch (Exception e) { GD.PrintErr(e); bad++; }
        GetTree().Quit(bad == 0 ? 0 : 1);
    }
}
