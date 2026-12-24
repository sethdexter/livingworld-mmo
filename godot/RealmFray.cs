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
    double _reel = -1, _downFor = -1, _nerveAt;
    int _restedTo = -1, _struckBy = -1;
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
        if (!_afoot || _downFor >= 0 || _fray == null || !_fray.Strike(_arm, toward)) return;
        StopFelling(); _me.Goal = null; _me.Face(_me.Feet + new Vector3((float)Math.Cos(toward), 0, (float)-Math.Sin(toward)));
    }
    /// <summary>True while the player cannot walk: a blow is on its way, or they are down.</summary>
    bool Rooted => _downFor >= 0 || _fray is { Swinging: true };

    bool Free(Point from, Point to)
    {
        Vector3 a = Main.V(from, 1.2f), b = Main.V(to, 1.2f); if ((b - a).LengthSquared() < 1e-8f) return true;
        var query = PhysicsRayQueryParameters3D.Create(a, b); query.CollisionMask = Kit.WallLayer; return GetWorld3D().DirectSpaceState.IntersectRay(query).Count == 0;
    }

    void Lay(int id, Point at, double facing) { _downed.Add(id); _shownFoe.Remove(id); _lying.Add((id, Main.V(at, 0.02f), (float)facing, _time, _frame.Day * 24 + _frame.Hour + LieHours)); }
    void EndFray() { _fray?.Break(); _fray?.Foes.Clear(); _shownFoe.Clear(); _reel = -1; _guarding = _guardAsked = false; if (_posed) { _me.Rest(); _posed = false; } }

    /// <summary>Call every frame while on foot, before anyone is drawn.</summary>
    void Fraying(float delta)
    {
        if (_self is not { } me) return;
        _folkMoves ??= Moves.Of("human"); _trollMoves ??= Moves.Of("troll"); _fray ??= new Fray(me);
        int hour = _frame.Day * 24 + _frame.Hour; if (_restedTo >= 0 && hour > _restedTo) { me.Rest(hour - _restedTo); Meet(); } _restedTo = hour;
        var at = MyPoint; bool awake = me.Health > 0 && _downFor < 0, within = _me.Feet.Y < OutOfReach; int folk = 0;
        for (int i = 0; i < _crowd.SeenIds.Count; i++) if (_crowd.SeenAt[i].DistanceTo(_me.Feet) < Stands && _realm.Souls[_crowd.SeenIds[i]] is { Clan: < 0, Calling: Job.Guard }) folk++;

        foreach (var w in _crowd.Warriors)
        {
            if (_downed.Contains(w.Id)) continue;
            if (_fray.Find(w.Id) is { } known) { known.Home = w.At; if (w.Falls) { _fray.Foes.Remove(known); Lay(known.Id, known.At, known.Facing); } continue; }
            double far = Map.Distance(w.At, at); if (!awake || !within || w.Falls || far > Combat.Notice) continue;
            int mates = _crowd.Warriors.Count(o => o.Id != w.Id && !o.Falls && !_downed.Contains(o.Id) && Map.Distance(o.At, w.At) < Stands); bool comes = far < Cornered;
            if (!comes) Ask(() => comes = _realm.ComesFor(w.Id, 1, mates, me, _arm, folk, w.At), wait: false);
            if (comes && _fray.Join(w.Id, w.At, w.Facing) && _page != "") ClosePage();
        }
        // Each has its own point at which it has had enough.
        if (_time >= _nerveAt + 0.4 && _fray.Foes.Count > 0)
        {
            _nerveAt = _time;
            Ask(() =>
            {
                foreach (var f in _fray.Foes) if (f.Doing == FoeDoing.Coming && _realm.LosesHeart(f.Id, f.Health / (double)Combat.TrollHealth, Math.Max(0, _fray.Foes.Count(o => o.Doing != FoeDoing.Leaving) - 1), me, _arm, folk, f.Home)) { f.Doing = FoeDoing.Leaving; f.Clock = 0; f.Wary = Combat.LeavesAlone; }
            }, wait: false);
        }

        _guarding = _arm == Arm.SwordAndShield && awake && (_guardAsked || _shots == null && (Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsKeyPressed(Key.Ctrl)));
        foreach (var n in _fray.Step(delta, at, _me.Facing, _guarding, within, Free))
            switch (n.What)
            {
                case FrayNews.FoeKilled:
                    Lay(n.Foe, n.At, n.Facing); long had = 0; Ask(() => had = _realm.Slay(me, n.Foe), wait: true);
                    _hud.Flash(had > 0 ? $"The troll is down. It had {had:N0} coins on it." : "The troll is down."); break;
                case FrayNews.FoeLeft: _shownFoe.Remove(n.Foe); break;
                case FrayNews.Struck: _reel = 0; _hud.Wince(0.6f); StopFelling(); ClosePage(); break;
                case FrayNews.Guarded: _hud.Wince(0.2f); break;
                case FrayNews.StruckDown: _downFor = 0; _reel = -1; _struckBy = n.Foe; StopFelling(); ClosePage(); _me.Goal = null; _hud.Flash("You are struck down."); break;
            }
        _lying.RemoveAll(b => b.Until <= hour);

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

        foreach (var f in _fray.Foes) { _unseen.Add(f.Id); _others.Add(Show(f)); }
        _unseen.UnionWith(_downed); float falls = _trollMoves.Length(Clip.Fall);
        foreach (var b in _lying) _others.Add(new(b.Id, Sim.Look.TrollWarrior, Job.Warrior, b.At, b.Facing, Clip.Fall, Mathf.Min(1, (float)((_time - b.Since) / falls))));
    }

    /// <summary>The hour has turned. A foe the land no longer has, dead or gone, is let go.</summary>
    void Meet()
    {
        if (_fray == null || _fray.Foes.Count == 0) return; var here = new HashSet<int>(); for (int i = 0; i < _frame.Count; i++) here.Add(_frame.Walkers[i].Id);
        foreach (var f in _fray.Foes.ToArray()) if (!here.Contains(f.Id)) { _fray.Foes.Remove(f); Lay(f.Id, f.At, f.Facing); }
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

    /// <summary>The trolls take what they want and go. Somebody from the nearest place finds the player and brings them in.</summary>
    void ComeRound()
    {
        string where = ""; long coins = 0; int food = 0; Point to = default;
        Ask(() => { var (s, c, n) = _realm.Beaten(_self!, _struckBy, MyPoint); where = s.Name; to = s.Centre; coins = c; food = n; }, wait: true);
        _downFor = -1; EndFray(); _me.Rest(); _me.Teleport(Main.V(Clear(to) ?? to)); _houses.SetPlayer(_me.Feet); _houses.MakeSolid();
        string lost = coins > 0 && food > 0 ? $"The trolls took {coins:N0} coins and your food. " : coins > 0 ? $"The trolls took {coins:N0} coins. " : food > 0 ? "The trolls took your food. " : "";
        _hud.Flash($"You come round by the well in {where}, where they carried you. {lost}Only time mends a wound.");
    }
}
