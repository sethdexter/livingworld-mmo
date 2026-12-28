using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// Fighting trolls on foot in the wider land. The blows are carried by Fray, as in the first town. Whether a troll comes at all,
// and when it has had enough, it decides for itself (Realm.Nerve). This part plays the blows and shows the hurt.
public partial class RealmMain
{
    Fray? _fray;
    Arm _arm;
    bool _guarding, _guardAsked, _posed;
    /// <summary>Trolls the player has brought down, lying where they fell, until the game hour after which they are gone.</summary>
    readonly List<(int Id, Vector3 At, float Facing, double Since, int Until)> _lying = new();
    readonly HashSet<int> _downed = new();
    readonly Dictionary<int, (Clip Clip, float Phase, Clip Was, float WasPhase, double Since, double Walked)> _shownFoe = new();
    /// <summary>What those who have come to help look like, and those lying hurt until somebody carries them off.</summary>
    readonly Dictionary<int, (Sim.Look Look, Job Job)> _besides = new();
    readonly List<(int Id, Sim.Look Look, Job Job, Vector3 At, float Facing, double Since, int Until, bool Dead)> _hurt = new();
    /// <summary>How far off people take notice of a fight, and how near a troll has to be before those who will not fight run from it.</summary>
    const double Sees = 24, Flees = 9;
    const int PeopleToATroll = 3;
    double _reel = -1, _downFor = -1, _nerveAt;
    int _restedTo = -1, _struckBy = -1, _toldHungry;
    Moves _folkMoves = null!, _trollMoves = null!;
    const float FoeEase = 0.2f, DarkSeconds = 3.2f, OutOfReach = 1.5f;
    /// <summary>A troll this near has no choice but to fight, and people this near stand with the player as far as a troll can tell.</summary>
    const double Cornered = 3.4, Stands = 14;
    const int LieHours = 14;

    static Tool ToolOf(Arm arm) => arm switch { Arm.Spear => Tool.Spear, Arm.SwordAndShield => Tool.Sword, Arm.Maul => Tool.Maul, Arm.Axe => Tool.Axe, Arm.Pick => Tool.Pick, Arm.Hammer => Tool.Hammer, _ => Tool.None };
    static (Clip Clip, float Share) SwingOf(Arm arm) => arm switch { Arm.Spear => (Clip.Thrust, 1), Arm.SwordAndShield => (Clip.Attack, 1), Arm.Pick => (Clip.Mine, 1), Arm.Hammer => (Clip.Hammer, 0.5f), _ => (Clip.Chop, 1) };

    void TakeUp(Arm arm)
    {
        if (_self is not { } me || !me.Owns(arm) || _downFor >= 0) return;
        StopFelling(); _arm = arm; _me.Held = ToolOf(arm); _hud.SetArmed(arm != Arm.None);
        _hud.Flash(arm == Arm.None ? "Your hands are empty." : $"{Large(Combat.Of(arm).Name)}. What it brings: {Combat.Of(arm).Brings}.");
    }
    /// <summary>The next thing they have to fight with, and after the last, nothing.</summary>
    void NextArm() { if (_self is { } me) { int n = (int)_arm; do n = (n + 1) % Combat.Weapons.Length; while (!me.Owns((Arm)n)); TakeUp((Arm)n); } }

    void StrikeAt(Vector2 mouse)
    {
        Vector3 from = _rig.Cam.ProjectRayOrigin(mouse), way = _rig.Cam.ProjectRayNormal(mouse), feet = _me.Feet;
        if (way.Y > -0.001f) { Strike(_me.Facing); return; }
        var hit = from + way * ((feet.Y + 1 - from.Y) / way.Y); float dx = hit.X - feet.X, dz = hit.Z - feet.Z;
        Strike(dx * dx + dz * dz < 0.04f ? _me.Facing : Mathf.Atan2(-dz, dx));
    }
    void Strike(double toward)
    {
        if (!_afoot || _downFor >= 0 || _fray == null) return; if (!_fray.Strike(_arm, toward)) { Holds(toward); return; } Swung();
        StopFelling(); _me.Goal = null; _me.Face(_me.Feet + new Vector3((float)Math.Cos(toward), 0, (float)-Math.Sin(toward)));
    }
    /// <summary>True while the player cannot walk: a blow is on its way, or they are down.</summary>
    bool Rooted => _downFor >= 0 || _fray is { Swinging: true };

    bool Free(Point from, Point to)
    {
        Vector3 a = Main.V(from, 1.2f), b = Main.V(to, 1.2f); if ((b - a).LengthSquared() < 1e-8f) return true;
        var query = PhysicsRayQueryParameters3D.Create(a, b); query.CollisionMask = Kit.WallLayer; return GetWorld3D().DirectSpaceState.IntersectRay(query).Count == 0;
    }

    // Stalls and wells stand in the way of everybody on foot, as walls do. They are set out anew when the hour changes them.
    StaticBody3D? _solid; Frame? _solidFor; Point _solidAt;
    void StandInTheWay()
    {
        var me = MyPoint; if (_solidFor == _frame && Map.Distance(me, _solidAt) < 120) return; _solidFor = _frame; _solidAt = me;
        _solid?.QueueFree(); AddChild(_solid = InTheWay(_frame, me));
    }

    /// <summary>The stalls and wells about somebody, as something to run into. Online play uses it too.</summary>
    internal static StaticBody3D InTheWay(Frame frame, Point me)
    {
        var solid = new StaticBody3D { CollisionLayer = Kit.WallLayer, CollisionMask = 0 };
        void Put(Point at, double facing, Vector3 size)
        {
            // Not on top of the player: if one goes up round them they can step out of it.
            if (Map.Distance(at, me) is < 1.9 or > 300) return;
            solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Transform = new Transform3D(new Basis(Vector3.Up, (float)facing + Mathf.Pi / 2), Main.V(at, size.Y / 2)) });
        }
        foreach (var c in frame.Counters) Put(c.At, c.Facing, new Vector3(2.3f, 2.2f, 1.6f));
        foreach (var w in frame.Works) if (w.Plan == "well" && w.Standing > 0) Put(w.Place.At, w.Place.Facing, new Vector3(1.7f, 2, 1.7f)); else if (w.Plan == "notice_board" && w.Standing > 0) Put(w.Place.At, w.Place.Facing, new Vector3(1.8f, 2.2f, 0.4f));
        // A palisade stops whoever is on foot once its stakes stand breast high, and so do the posts of its gates; the gateway between them is open.
        // It is laid in short lengths, so that the one length somebody is standing in when it goes up can be left out and they can step clear;
        // leaning on it from outside leaves nothing out.
        foreach (var run in frame.Wall)
        {
            if (run.Raised < 0.35f) continue; double length = Map.Distance(run.A, run.B); if (length < 0.05 || FromRun(me, run.A, run.B) > 300) continue;
            int parts = Math.Max(1, (int)Math.Ceiling(length / 2.4)); float way = (float)Math.Atan2(run.B.Y - run.A.Y, run.B.X - run.A.X), high = 3.2f * run.Raised;
            for (int k = 0; k < parts; k++)
            {
                var mid = Map.Between(run.A, run.B, (k + 0.5) / parts); if (FromRun(me, Map.Between(run.A, run.B, (double)k / parts), Map.Between(run.A, run.B, (k + 1.0) / parts)) < 0.66) continue;
                solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3((float)(length / parts) + 0.05f, high, 0.62f) }, Transform = new Transform3D(new Basis(Vector3.Up, way), Main.V(mid, high / 2)) });
            }
        }
        foreach (var gate in frame.Gates)
            foreach (float side in new[] { -2.75f, 2.75f })
            {
                var post = new Point(gate.At.X - side * Math.Sin(gate.Facing), gate.At.Y + side * Math.Cos(gate.Facing)); if (Map.Distance(post, me) is < 0.75 or > 300) continue;
                solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.6f, 4.6f, 0.6f) }, Transform = new Transform3D(new Basis(Vector3.Up, (float)gate.Facing), Main.V(post, 2.3f)) });
            }
        return solid;

        static double FromRun(Point p, Point a, Point b) { double dx = b.X - a.X, dy = b.Y - a.Y, t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / Math.Max(1e-9, dx * dx + dy * dy), 0, 1); return Map.Distance(p, new Point(a.X + t * dx, a.Y + t * dy)); }
    }

    void Lay(int id, Point at, double facing) { _downed.Add(id); _shownFoe.Remove(id); _lying.Add((id, Main.V(at, 0.02f), (float)facing, _time, _frame.Day * 24 + _frame.Hour + LieHours)); }
    void EndFray() { _fray?.Break(); _fray?.Foes.Clear(); _fray?.Allies.Clear(); _besides.Clear(); _shownFoe.Clear(); _reel = -1; _guarding = _guardAsked = false; if (_posed) { _me.Rest(); _posed = false; } }

    /// <summary>Call every frame while on foot, before anyone is drawn.</summary>
    void Fraying(float delta)
    {
        if (_self is not { } me) return;
        _folkMoves ??= Moves.Of("human"); _trollMoves ??= Moves.Of("troll"); _fray ??= new Fray(me) { Winds = true };
        int hour = _frame.Day * 24 + _frame.Hour; if (_restedTo >= 0 && hour > _restedTo) { me.Rest(hour - _restedTo); Meet(); if (me.DaysHungry > 0 && _toldHungry != me.DaysHungry) _hud.Flash(me.DaysHungry > 2 ? "You are weak with hunger. Buy something to eat." : "You have nothing to eat. No wound mends on an empty stomach."); _toldHungry = me.DaysHungry; } _restedTo = hour;
        var at = MyPoint; bool awake = me.Health > 0 && _downFor < 0, within = _me.Feet.Y < OutOfReach; int folk = 0;
        for (int i = 0; i < _crowd.SeenIds.Count; i++) if (_crowd.SeenAt[i].DistanceTo(_me.Feet) < Stands && _realm.Souls[_crowd.SeenIds[i]] is { Clan: < 0, Calling: Job.Guard } && _fray.Side(_crowd.SeenIds[i]) == null) folk++;
        foreach (var a in _fray.Allies) if (a.Stands) folk++;

        foreach (var w in _crowd.Warriors)
        {
            if (_downed.Contains(w.Id)) continue;
            if (_fray.Find(w.Id) is { } known) { known.Home = w.At; if (w.Falls) { _fray.Foes.Remove(known); Lay(known.Id, known.At, known.Facing); } continue; }
            double far = Map.Distance(w.At, at); foreach (var a in _fray.Allies) if (a.Stands) far = Math.Min(far, Map.Distance(w.At, a.At)); if (!awake || !within || w.Falls || far > Combat.Notice) continue;
            int mates = _crowd.Warriors.Count(o => o.Id != w.Id && !o.Falls && !_downed.Contains(o.Id) && Map.Distance(o.At, w.At) < Stands); bool comes = far < Cornered;
            if (!comes) Ask(() => comes = _realm.ComesFor(w.Id, 1, mates, me, _arm, folk, w.At), wait: false);
            if (comes && _fray.Join(w.Id, w.At, w.Facing) && _page != "") ClosePage();
        }
        // Each has its own point at which it has had enough.
        if (_time >= _nerveAt + 0.4 && _fray.Foes.Count > 0)
        {
            _nerveAt = _time; Gather(me, at);
            Ask(() =>
            {
                NerveOfBeasts(me, folk); foreach (var f in _fray.Foes) if (!IsBeast(f) && f.Doing == FoeDoing.Coming && _realm.LosesHeart(f.Id, f.Health / (double)Combat.TrollHealth, Math.Max(0, _fray.Foes.Count(o => o.Doing != FoeDoing.Leaving) - 1), me, _arm, folk, f.Home)) { f.Doing = FoeDoing.Leaving; f.Clock = 0; f.Wary = Combat.LeavesAlone; }
            }, wait: false);
        }

        _guarding = _arm == Arm.SwordAndShield && awake && (_guardAsked || _shots == null && (Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsKeyPressed(Key.Ctrl)));
        foreach (var n in Told(_fray.Step(delta, at, _me.Facing, _guarding, within, Free)))
            switch (n.What)
            {
                case FrayNews.FoeKilled when IsBeast(n.Foe): Killed(me, n); break;
                case FrayNews.FoeKilled when n.By >= 0:
                    Lay(n.Foe, n.At, n.Facing); Ask(() => _realm.SlainBy(n.By, n.Foe, me), wait: true); _hud.Flash($"{_realm.Souls[n.By].Name} brings the troll down."); break;
                case FrayNews.AllyDown:
                    bool dies = false; Ask(() => dies = _realm.Struck(n.By, me), wait: true); var (look, job) = _besides.GetValueOrDefault(n.By); _besides.Remove(n.By); _shownFoe.Remove(n.By);
                    _hurt.Add((n.By, look, job, Main.V(n.At, 0.02f), (float)n.Facing, _time, hour + (dies ? LieHours : 1), dies)); if (dies) _dead.Add(n.By);
                    _hud.Flash($"{_realm.Souls[n.By].Name} is struck down."); break;
                case FrayNews.AllyLeft: _besides.Remove(n.By); _shownFoe.Remove(n.By); break;
                case FrayNews.FoeKilled:
                    Lay(n.Foe, n.At, n.Facing); long had = 0; Ask(() => had = _realm.Slay(me, n.Foe), wait: true);
                    _hud.Flash(had > 0 ? $"The troll is down. It had {had:N0} coins on it." : "The troll is down."); break;
                case FrayNews.FoeLeft: _shownFoe.Remove(n.Foe); break;
                case FrayNews.Struck: _reel = 0; _hud.Wince(0.6f); StopFelling(); ClosePage(); break;
                case FrayNews.Guarded: _hud.Wince(0.2f); break;
                case FrayNews.StruckDown: _downFor = 0; _reel = -1; _struckBy = n.Foe; StopFelling(); ClosePage(); _me.Goal = null; _hud.Flash("You are struck down."); break;
            }
        _lying.RemoveAll(b => b.Until <= hour); _hurt.RemoveAll(b => b.Until <= hour);

        _me.Wounded = me.Limps; _me.Slow = _guarding; bool posed = true;
        if (_downFor >= 0)
        {
            _downFor += delta; _me.Work(Clip.Fall, Mathf.Min(1, (float)(_downFor / _folkMoves.Length(Clip.Fall)))); _hud.Wince(Mathf.Clamp((float)(_downFor - 0.6) / 1.4f, 0, 1));
            if (_downFor >= DarkSeconds) { ComeRound(); return; }
        }
        else if (_fray.Swinging) { var (clip, share) = SwingOf(_fray.SwungWith.Arm); _me.Work(clip, (float)_fray.SwingPart * share); }
        else if (_reel >= 0 && (_reel += delta) < _folkMoves.Length(Clip.Hit)) _me.Work(Clip.Hit, (float)(_reel / _folkMoves.Length(Clip.Hit)));
        else if (_guarding) _me.Work(Clip.Guard, (float)(_time / _folkMoves.Length(Clip.Guard) % 1));
        else { posed = false; _reel = -1; if (_posed) _me.Rest(); }
        _posed = posed; if (_felling <= 0) _me.Held = ToolOf(_arm);

        foreach (var f in _fray.Foes) if (!IsBeast(f)) { _unseen.Add(f.Id); _others.Add(Show(f)); }
        foreach (var a in _fray.Allies) { _unseen.Add(a.Id); _others.Add(Show(a)); }
        foreach (var b in _hurt) { _unseen.Add(b.Id); _others.Add(new(b.Id, b.Look, b.Job, b.At, b.Facing, Clip.Fall, Mathf.Min(1, (float)((_time - b.Since) / _folkMoves.Length(Clip.Fall))))); }
        _unseen.UnionWith(_downed); float falls = _trollMoves.Length(Clip.Fall);
        foreach (var b in _lying) _others.Add(new(b.Id, Sim.Look.TrollWarrior, Job.Warrior, b.At, b.Facing, Clip.Fall, Mathf.Min(1, (float)((_time - b.Since) / falls))));
    }

    /// <summary>Everybody who can see the fight makes up their own mind: to come and help, to keep away, or to run. Those in it may think again.</summary>
    void Gather(Settler me, Point at)
    {
        var fray = _fray!; var beside = fray.Allies.Where(a => a.Stands).Select(a => a.Id).ToList(); int trolls = Weigh(fray); if (trolls == 0) return;
        var look = new List<(int Id, Point At, double Facing, Sim.Look Look, Job Job, double Far)>(); var near = new Dictionary<int, Vector3>();
        for (int i = 0; i < _crowd.SeenIds.Count; i++) if (_crowd.SeenAt[i].DistanceTo(_me.Feet) < Sees + 10) near[_crowd.SeenIds[i]] = _crowd.SeenAt[i];
        for (int i = 0; i < _frame.Count; i++)
        {
            ref readonly var w = ref _frame.Walkers[i];
            if (fray.Side(w.Id) is { } known) { if (w.At(Part, out var home, out _, out _)) known.Home = home; continue; }
            int id = w.Id; if (!near.TryGetValue(id, out var v) || w.Look is Sim.Look.TrollWarrior or Sim.Look.Troll or Sim.Look.Carter || w.FallsAt < 2 || _chase.ContainsKey(w.Id) || _dead.Contains(w.Id) || _hurt.Exists(h => h.Id == id)) continue;
            w.At(Part, out _, out double facing, out _); var p = new Point(v.X, -v.Z); double far = fray.Foes.Min(f => Map.Distance(f.At, p)); if (far < Sees) look.Add((w.Id, p, facing, w.Look, w.Job, far));
        }
        int about = look.Count(w => w.Look != Sim.Look.Child);
        Ask(() =>
        {
            foreach (var a in fray.Allies) if (a.Stands && _realm.Falter(a.Id, a.Health / 100.0, trolls, beside, about, me, _arm, a.At)) { a.Doing = AllyDoing.Running; a.Clock = 0; beside.Remove(a.Id); }
            foreach (var w in look.OrderBy(x => x.Far))
            {
                bool guard = w.Job == Job.Guard, comes = beside.Count < trolls * PeopleToATroll && _realm.StandsBy(w.Id, 1, trolls, beside, about - 1, me, _arm, w.At); if (!comes && (guard || w.Far > Flees)) continue;
                // What people have to hand is an axe, and they are slower with it than those who fight for a living.
                if (fray.Stand(w.Id, w.At, w.Facing, guard && _realm.Souls[w.Id].Armed ? Arm.SwordAndShield : Arm.Axe, guard ? 1 : 0.6, guard ? 0.8 : 1.4, !comes) == null) continue;
                _besides[w.Id] = (w.Look, w.Job); if (!comes) continue; if (beside.Count == 0) _hud.Flash($"{_realm.Souls[w.Id].Name} comes to your side."); beside.Add(w.Id);
            }
        }, wait: false);
    }

    Crowd.Extra Show(Ally a)
    {
        var (look, job) = _besides.GetValueOrDefault(a.Id); _shownFoe.TryGetValue(a.Id, out var last); Clip clip; float phase;
        switch (a.Doing)
        {
            case AllyDoing.Swinging: var (swing, share) = SwingOf(a.Arm); clip = swing; phase = (float)Math.Min(1, a.Clock / Combat.Of(a.Arm).Seconds) * share; break;
            case AllyDoing.Reeling: clip = Clip.Hit; phase = (float)Math.Min(1, a.Clock / _folkMoves.Length(Clip.Hit)); break;
            default:
                if (a.Walked > last.Walked + 1e-5) { clip = a.Doing == AllyDoing.Leaving ? Clip.Walk : Clip.Run; phase = (float)(a.Walked / (clip == Clip.Run ? Crowd.RunStride : Crowd.WalkStride) % 1); }
                else { clip = Clip.Idle; phase = (float)((_time / _folkMoves.Length(Clip.Idle) + a.Id * 0.618034) % 1); }
                break;
        }
        var was = last.Was; float wasPhase = last.WasPhase; double since = last.Since;
        if (!_shownFoe.ContainsKey(a.Id)) { was = clip; wasPhase = phase; since = _time - FoeEase; } else if (clip != last.Clip) { was = last.Clip; wasPhase = last.Phase; since = _time; }
        _shownFoe[a.Id] = (clip, phase, was, wasPhase, since, a.Walked); return new(a.Id, look, job, Main.V(a.At, 0.02f), (float)a.Facing, clip, phase, was, wasPhase, Mathf.Clamp(1 - (float)(_time - since) / FoeEase, 0, 1));
    }

    /// <summary>The hour has turned. A foe the land no longer has, dead or gone, is let go.</summary>
    void Meet()
    {
        if (_fray == null || _fray.Foes.Count == 0) return; var here = new HashSet<int>(); for (int i = 0; i < _frame.Count; i++) here.Add(_frame.Walkers[i].Id);
        foreach (var a in _fray.Allies.ToArray()) if (!here.Contains(a.Id)) { _fray.Allies.Remove(a); _besides.Remove(a.Id); _shownFoe.Remove(a.Id); }
        foreach (var f in _fray.Foes.ToArray()) if (!IsBeast(f) && !here.Contains(f.Id)) { _fray.Foes.Remove(f); Lay(f.Id, f.At, f.Facing); }
    }

    /// <summary>The movement a foe is in, from what it is doing.</summary>
    Crowd.Extra Show(Foe f)
    {
        _shownFoe.TryGetValue(f.Id, out var last); Clip clip; float phase;
        switch (f.Doing)
        {
            case FoeDoing.Swinging: clip = Clip.Attack; phase = (float)Math.Min(1, f.Clock / Combat.TrollSwing); break;
            case FoeDoing.Reeling: clip = Clip.Hit; phase = (float)Math.Min(1, f.Clock / _trollMoves.Length(Clip.Hit)); break;
            case FoeDoing.Down: clip = Clip.Knockdown; phase = (float)Math.Min(1, f.Clock / Combat.TrollDown); break;
            default:
                if (f.Walked > last.Walked + 1e-5) { clip = Clip.Walk; phase = (float)(f.Walked / Crowd.StrideOf(f.Id) % 1); }
                else { clip = Clip.Idle; phase = (float)((_time / _trollMoves.Length(Clip.Idle) + f.Id * 0.618034) % 1); }
                break;
        }
        if (clip == Clip.Idle && last.Clip == Clip.Walk && _time - last.Since < 0.12) { clip = Clip.Walk; phase = last.Phase; }
        var was = last.Was; float wasPhase = last.WasPhase; double since = last.Since;
        if (!_shownFoe.ContainsKey(f.Id)) { was = clip; wasPhase = phase; since = _time - FoeEase; } else if (clip != last.Clip) { was = last.Clip; wasPhase = last.Phase; since = _time; }
        _shownFoe[f.Id] = (clip, phase, was, wasPhase, since, f.Walked); float mixed = Mathf.Clamp(1 - (float)(_time - since) / FoeEase, 0, 1);
        if (mixed <= 0 && f.Hurt && clip is Clip.Walk or Clip.Idle) { was = Clip.Hit; wasPhase = 0.45f; mixed = 0.4f; }       // one badly hurt goes stooped
        return new(f.Id, Sim.Look.TrollWarrior, Job.Warrior, Main.V(f.At, 0.02f), (float)f.Facing, clip, phase, was, wasPhase, mixed);
    }

    /// <summary>Puts the player on their feet near a spot, where there is room to stand and walk off.</summary>
    void SetDownBy(Point to) { _me.Rest(); _me.Teleport(Main.V(Clear(to) ?? to)); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); _rig.Jump(_me.Shown + new Vector3(0, 1.1f, 0), _rig.GoalDist, _rig.Yaw, false); }

    /// <summary>The trolls take what they want and go. Somebody from the nearest place finds the player and brings them in.</summary>
    void ComeRound()
    {
        if (IsBeast(_struckBy)) { ComeRoundFrom(_struckBy); return; } string where = ""; long coins = 0; int food = 0; Point to = default;
        Ask(() => { var (s, c, n) = _realm.Beaten(_self!, _struckBy, MyPoint); where = s.Name; to = s.Centre; coins = c; food = n; }, wait: true);
        _downFor = -1; EndFray(); SetDownBy(to);
        string lost = coins > 0 && food > 0 ? $"The trolls took {coins:N0} coins and your food. " : coins > 0 ? $"The trolls took {coins:N0} coins. " : food > 0 ? "The trolls took your food. " : "";
        _hud.Flash($"You come round by the well in {where}, where they carried you. {lost}Only time mends a wound.");
    }
}
