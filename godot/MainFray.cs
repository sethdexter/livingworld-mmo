using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
namespace LivingWorld.View;

// Fighting on foot. The rules and every number are in the simulation library (Fray.cs): what each thing in the hand
// does, how a troll comes on and swings, what a blow costs. This part says which trolls are near enough to come for
// the player, plays the blows and shows the hurt. Nothing is drawn over anyone's head: a troll that is hurt stoops
// and slows, and how the player is doing is told in the pack panel.
public partial class Main
{
    Fray _fray = null!;
    /// <summary>What the player has in hand to fight with.</summary>
    Arm _arm;
    /// <summary>True while the shield is up, and true while the self-test or a picture asks for it to be.</summary>
    bool _guarding, _guardAsked;
    /// <summary>Trolls that are not drawn from the hour's frame: those fighting the player just now, and those brought down for good.</summary>
    readonly HashSet<int> _hidden = new();
    readonly HashSet<int> _felled = new();
    /// <summary>The trolls the player has brought down, lying where they fell for as long as the fallen of any fight do.</summary>
    readonly List<(int Id, Vector3 At, float Facing, double Since, int UntilHour)> _fallen = new();
    readonly List<Crowd.Extra> _extras = new();
    /// <summary>Trolls brought down whose deaths the simulation has still to be told of, because it was busy working out the next hour.</summary>
    readonly List<int> _toTell = new();
    /// <summary>How each foe was last shown, so that one movement gives way to the next over a moment and does not jump.</summary>
    readonly Dictionary<int, (Clip Clip, float Phase, Clip Was, float WasPhase, double Since, double Walked)> _shown = new();
    /// <summary>Seconds since the player was last struck, and since they were struck down. Below zero when neither.</summary>
    double _reel = -1, _down = -1;
    bool _posed;
    /// <summary>The game hour up to which the player's wounds have had their rest.</summary>
    int _restedTo = -1;
    Moves _folk = null!, _trollKind = null!;

    /// <summary>How high up the player must be for a troll to have no way of getting at them, in metres: up a stair, on a floor above.</summary>
    const float OutOfReach = 1.5f;
    /// <summary>How long one of a foe's movements takes to give way to the next, and how long the dark lasts after being struck down, in seconds.</summary>
    const float FoeEase = 0.2f, DarkSeconds = 3.2f;
    /// <summary>How long the fallen lie, in game hours: the same as after any fight.</summary>
    const int LieHours = 14;

    static Tool ToolOf(Arm arm) => arm switch
    {
        Arm.Spear => Tool.Spear, Arm.SwordAndShield => Tool.Sword, Arm.Maul => Tool.Maul, Arm.Axe => Tool.Axe, Arm.Pick => Tool.Pick, Arm.Hammer => Tool.Hammer, _ => Tool.None,
    };

    /// <summary>
    /// The movement a blow is shown with, and how much of that movement one blow is: the hammer's movement has two
    /// strikes in it, so a blow is half of it. The moment each lands is in the rules, and matches the art.
    /// </summary>
    static (Clip Clip, float Share) SwingOf(Arm arm) => arm switch
    {
        Arm.Spear => (Clip.Thrust, 1), Arm.SwordAndShield => (Clip.Attack, 1), Arm.Pick => (Clip.Mine, 1), Arm.Hammer => (Clip.Hammer, 0.5f), _ => (Clip.Chop, 1),
    };

    void StartFray()
    {
        _fray = new Fray(_settler);
        _folk = Moves.Of("human"); _trollKind = Moves.Of("troll");
    }

    /// <summary>Takes something in hand to fight with, or puts it away with <see cref="Arm.None"/>.</summary>
    void TakeUp(Arm arm, bool say = true)
    {
        // While time stands still in the middle of a fight, nothing changes hands.
        if (_paused && _fray.Foes.Count > 0 && !_shots) return;
        if (arm != Arm.None)
        {
            if (!_walking) { _hud.Flash("Step down into the town first: Tab."); return; }
            if (_down >= 0) return;
            Build(false); StopWork(null); CloseTrade();
        }
        _arm = arm;
        _player.Held = ToolOf(arm);
        _hud.InHand = Combat.Of(arm);
        _packShown = -1;
        ShowModes();
        if (say) _hud.Flash(arm == Arm.None ? "Your hands are empty." : $"{char.ToUpper(Combat.Of(arm).Name[0])}{Combat.Of(arm).Name[1..]}. What it brings: {Combat.Of(arm).Brings}.");
    }

    /// <summary>Starts a blow toward the spot on the ground under the mouse.</summary>
    void StrikeAt(Vector2 mouse)
    {
        Vector3 from = _rig.Cam.ProjectRayOrigin(mouse), way = _rig.Cam.ProjectRayNormal(mouse), feet = _player.Feet;
        if (way.Y > -0.001f) { Strike(_player.Facing); return; }
        var hit = from + way * ((feet.Y + 1 - from.Y) / way.Y);      // at chest height, where the blow goes
        float dx = hit.X - feet.X, dz = hit.Z - feet.Z;
        Strike(dx * dx + dz * dz < 0.04f ? _player.Facing : Mathf.Atan2(-dz, dx));
    }

    /// <summary>Starts a blow toward an angle on the map. The player turns to it and stands rooted until it is done.</summary>
    void Strike(double toward)
    {
        if (!_walking || _building || _down >= 0 || _arm == Arm.None || _paused) return;
        if (!_fray.Strike(_arm, toward)) return;
        _player.Goal = null;
        _player.Face(_player.Feet + new Vector3((float)Math.Cos(toward), 0, (float)-Math.Sin(toward)));
    }

    /// <summary>True while the player cannot walk: a blow is on its way, or they are down.</summary>
    bool Rooted => _down >= 0 || (_fray != null && (_fray.Swinging || (_paused && _fray.Foes.Count > 0)));

    /// <summary>
    /// Whether the straight line between two spots is free at chest height: no wall of a house, or of anything built
    /// by hand, on it. A troll does not walk through what is in the way, and neither its club nor the player's blow
    /// goes through it. A door stands open to all three.
    /// </summary>
    bool Clear(Point from, Point to)
    {
        Vector3 a = V(from, 1.2f), b = V(to, 1.2f);
        if ((b - a).LengthSquared() < 1e-8f) return true;
        var query = PhysicsRayQueryParameters3D.Create(a, b);
        query.CollisionMask = Kit.WallLayer;
        return GetWorld3D().DirectSpaceState.IntersectRay(query).Count == 0;
    }

    /// <summary>A troll lies where it fell from now on, and is never again drawn from the hour's frame.</summary>
    void Lay(int id, Point at, double facing)
    {
        _felled.Add(id); _hidden.Add(id); _shown.Remove(id);
        _fallen.Add((id, V(at, 0.02f), (float)facing, _time, _frame.Day * 24 + _frame.Hour + LieHours));
    }

    /// <summary>The fight is broken off at once: the player has gone back up above the town, or has been carried away.</summary>
    void EndFray()
    {
        _fray.Break();      // a blow on its way is given up with the rest
        foreach (var f in _fray.Foes) _hidden.Remove(f.Id);
        _fray.Foes.Clear();
        _shown.Clear();
        _reel = -1; _guardAsked = false; _guarding = false;
        if (_posed) { _player.Rest(); _posed = false; }
    }

    /// <summary>
    /// The hour has turned. Whoever the player is fighting has to be among the living of the hour now shown: a troll
    /// that the town's side brought down in the hour before, or that is gone some other way, is a foe no longer.
    /// </summary>
    void Meet(Frame f)
    {
        if (_fray == null || _fray.Foes.Count == 0) return;
        var living = new HashSet<int>();
        for (int i = 0; i < f.Count; i++) if (f.Walkers[i].Look == Look.TrollWarrior) living.Add(f.Walkers[i].Id);
        for (int i = _fray.Foes.Count - 1; i >= 0; i--)
        {
            var foe = _fray.Foes[i];
            if (living.Contains(foe.Id)) continue;
            _fray.Foes.RemoveAt(i);
            _shown.Remove(foe.Id);
            bool lies = false;
            foreach (var b in f.Bodies) lies |= b.Id == foe.Id;
            // Brought down by someone else, it lies where it stood before the player. Otherwise it is simply let go.
            if (lies) Lay(foe.Id, foe.At, foe.Facing); else _hidden.Remove(foe.Id);
        }
    }

    /// <summary>
    /// Tells the simulation of the trolls the player has brought down, and pays the bounty. If the simulation is in
    /// the middle of working out an hour this waits for a later frame: the picture never stops for it.
    /// </summary>
    void TellOfTheDead()
    {
        if (_toTell.Count == 0 || !System.Threading.Monitor.TryEnter(_gate)) return;
        long paid = 0;
        try { foreach (int id in _toTell) paid += Math.Max(0, _maker.World.Fell(_settler, id)); }
        finally { System.Threading.Monitor.Exit(_gate); }
        _hud.Flash(paid > 0 ? $"The troll is down. The town pays {paid} coins for it." : "The troll is down.");
        _toTell.Clear();
        _packShown = -1;
    }

    /// <summary>Wounds mend with the hours, however they pass: one at a time on screen, or many at once when days are skipped.</summary>
    void RestTo(Frame f)
    {
        int now = f.Day * 24 + f.Hour;
        if (_restedTo >= 0 && now > _restedTo) _settler.Rest(now - _restedTo);
        _restedTo = now;
    }

    /// <summary>Call every frame, before the crowd is drawn. Carries the fight on, and says how the player and their foes are to be shown.</summary>
    void Fraying(float delta)
    {
        _extras.Clear();
        if (_paused) delta = 0;
        var feet = _player.Feet;
        var me = new Point(feet.X, -feet.Z);
        bool awake = _settler.Health > 0 && _down < 0;
        bool within = _walking && feet.Y < OutOfReach;
        int hour = _frame.Day * 24 + _frame.Hour;

        // Any troll warrior comes for someone who walks within its notice: at the gate, on a bridge it holds, on the march, in its camp.
        if (_walking && !_shots && !_paused)
            foreach (var w in _crowd.Warriors)
            {
                if (_felled.Contains(w.Id)) continue;
                if (_fray.Find(w.Id) is { } known)
                {
                    known.Home = w.At;
                    // The town's own fight has brought it down this hour. It falls where it stands, to someone else's blow.
                    if (w.Falls) { _fray.Foes.Remove(known); Lay(known.Id, known.At, known.Facing); }
                    continue;
                }
                if (awake && within && !w.Falls && Map.Distance(w.At, me) <= Combat.Notice && _fray.Join(w.Id, w.At, w.Facing)) _hidden.Add(w.Id);
            }

        if (!_paused)
            _guarding = _arm == Arm.SwordAndShield && awake && _walking && !_building
                && (_guardAsked || (!_testing && !_shots && (Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsKeyPressed(Key.Ctrl))));
        foreach (var n in _fray.Step(delta, me, _player.Facing, _guarding, within, Clear))
            switch (n.What)
            {
                case FrayNews.FoeKilled: Lay(n.Foe, n.At, n.Facing); _toTell.Add(n.Foe); break;
                case FrayNews.FoeLeft: _hidden.Remove(n.Foe); _shown.Remove(n.Foe); break;
                case FrayNews.Struck:
                    _reel = 0;
                    _hud.Wince(0.6f);
                    if (_toil != Toil.None || _swing != null) StopWork(null);
                    CloseTrade();
                    break;
                case FrayNews.Guarded: _hud.Wince(0.2f); break;
                case FrayNews.StruckDown:
                    _down = 0; _reel = -1;
                    Build(false); StopWork(null); CloseTrade();
                    _player.Goal = null;
                    _hud.Flash("You are struck down.");
                    break;
            }
        TellOfTheDead();
        _fallen.RemoveAll(b => b.UntilHour <= hour);

        // The player's own body.
        _player.Wounded = _settler.Limps;
        _player.Slow = _guarding;
        bool posed = false;
        if (_down >= 0)
        {
            _down += delta;
            _player.Work(Clip.Fall, Mathf.Min(1, (float)(_down / _folk.Length(Clip.Fall))));
            _hud.Wince(Mathf.Clamp((float)(_down - 0.6) / 1.4f, 0, 1));
            posed = true;
            if (_down >= DarkSeconds) ComeRound();
        }
        else if (_fray.Swinging)
        {
            var (clip, share) = SwingOf(_fray.SwungWith.Arm);
            _player.Work(clip, (float)_fray.SwingPart * share);
            posed = true;
        }
        else if (_reel >= 0 && (_reel += delta) < _folk.Length(Clip.Hit))
        {
            _player.Work(Clip.Hit, (float)(_reel / _folk.Length(Clip.Hit)));
            posed = true;
        }
        else if (_guarding)
        {
            _player.Work(Clip.Guard, (float)(_time / _folk.Length(Clip.Guard) % 1));
            posed = true;
        }
        if (!posed)
        {
            _reel = -1;
            if (_posed) _player.Rest();
        }
        _posed = posed;
        // The work in hand has its own tool. Otherwise what was taken up to fight with is what is held.
        if (_arm != Arm.None && _toil == Toil.None && _swing == null) _player.Held = ToolOf(_arm);

        foreach (var f in _fray.Foes) _extras.Add(Show(f, delta > 0));
        float falls = _trollKind.Length(Clip.Fall);
        foreach (var b in _fallen)
            _extras.Add(new(b.Id, Look.TrollWarrior, Job.Warrior, b.At, b.Facing, Clip.Fall, Mathf.Min(1, (float)((_time - b.Since) / falls))));
    }

    /// <summary>The movement a foe is in, from what it is doing.</summary>
    /// <param name="running">False while time stands still: a troll caught in mid-stride stays in it.</param>
    Crowd.Extra Show(Foe f, bool running)
    {
        bool known = _shown.TryGetValue(f.Id, out var last);
        Clip clip; float phase;
        switch (f.Doing)
        {
            case FoeDoing.Coming or FoeDoing.Leaving or FoeDoing.Resting when !running && known && last.Clip is Clip.Walk or Clip.Idle && f.Walked <= last.Walked:
                clip = last.Clip; phase = last.Phase; break;
            case FoeDoing.Swinging: clip = Clip.Attack; phase = (float)Math.Min(1, f.Clock / Combat.TrollSwing); break;
            case FoeDoing.Reeling: clip = Clip.Hit; phase = (float)Math.Min(1, f.Clock / _trollKind.Length(Clip.Hit)); break;
            case FoeDoing.Down: clip = Clip.Knockdown; phase = (float)Math.Min(1, f.Clock / Combat.TrollDown); break;
            default:
                // Its feet keep step with the ground it covers.
                if (f.Walked > last.Walked + 1e-5) { clip = Clip.Walk; phase = (float)(f.Walked / Crowd.StrideOf(f.Id) % 1); }
                else { clip = Clip.Idle; phase = (float)((_time / _trollKind.Length(Clip.Idle) + f.Id * 0.618034) % 1); }
                break;
        }
        // Walking and standing change places many times as a troll shuffles to keep its distance: those two are told apart only once it has stood a moment.
        if (clip == Clip.Idle && last.Clip == Clip.Walk && _time - last.Since < 0.12) { clip = Clip.Walk; phase = last.Phase; }
        var was = last.Was; float wasPhase = last.WasPhase; double since = last.Since;
        if (!_shown.ContainsKey(f.Id)) { was = clip; wasPhase = phase; since = _time - FoeEase; }
        else if (clip != last.Clip) { was = last.Clip; wasPhase = last.Phase; since = _time; }
        _shown[f.Id] = (clip, phase, was, wasPhase, since, f.Walked);
        float mixed = Mathf.Clamp(1 - (float)(_time - since) / FoeEase, 0, 1);
        // Nothing is drawn over a troll's head: one that is badly hurt goes stooped and reeling, and slower.
        if (mixed <= 0 && f.Hurt && clip is Clip.Walk or Clip.Idle) { was = Clip.Hit; wasPhase = 0.45f; mixed = 0.4f; }
        return new(f.Id, Look.TrollWarrior, Job.Warrior, V(f.At, 0.02f), (float)f.Facing, clip, phase, was, wasPhase, mixed);
    }

    /// <summary>
    /// Struck down, the player is carried inside the walls and comes round on the market square, badly hurt. Nothing
    /// they carried is lost: what the fallen should drop is still to be decided.
    /// </summary>
    void ComeRound()
    {
        _down = -1;
        EndFray();
        _settler.ComeRound();
        _player.Rest(); _posed = false;
        Place(V(Arrival), 24);
        _hud.Flash("You come round on the market square, carried in from the fight. Only time mends a wound.");
    }

    /// <summary>
    /// When a warband comes in sight of the place it means to strike, the hours stop flying by, so that there is
    /// time to get there: whoever is watching from above is told where to go.
    /// </summary>
    void Heed(Frame f)
    {
        bool forming = false;
        foreach (var b in f.Bands) forming |= b.State == BandState.Forming;
        if (forming && !_formingKnown && !_testing && !_shots)
        {
            if (_speed > 1) { _speed = 1; _hud.SetButtons(_speed, _paused, _rig.Tactical, _walking, _building); }
            if (!_walking) _hud.Flash("The trolls are forming up. East gate shows the place: Tab there to stand with the town.");
        }
        _formingKnown = forming;
    }
    bool _formingKnown;

    /// <summary>Where the next strike will land, or the east gate if none is on its way.</summary>
    Point StrikeSpot()
    {
        foreach (var b in _frame.Bands)
            if (b.Goal != BandGoal.HoldBridge && b.State is BandState.Marching or BandState.Forming)
                return b.Goal == BandGoal.Siege ? Map.Of(Site.Town) : Map.Of(Site.Farms);
        return Map.EastGate;
    }
}
