using Godot;
using System;
namespace LivingWorld.View;

/// <summary>
/// The player's own character, on foot among the simulated townsfolk. The body is a drum that floats a step's
/// height above the feet, so door sills, kerbs and stairs pass under it and only walls stop it, while rays cast
/// down find the floor or the stair to stand on. Out of doors the land is flat, so the ground is simply height zero.
/// </summary>
public partial class Player : CharacterBody3D
{
    public const float WalkSpeed = (float)LivingWorld.Sim.Map.WalksASecond, RunSpeed = 4.2f;
    /// <summary>What the pace of a horse at a walk and at full tilt is reckoned from; a cart's is from the first.</summary>
    const float RideWalk = 4.2f, RideRun = 7.5f;
    /// <summary>
    /// How high a step is climbed without help, how far below the feet a floor is still stood on, how wide the body
    /// is, and how high it reaches. The top is at the shoulders, not the crown of the head: the kit's stairs start
    /// in the doorway, and a body any taller knocks on the lintel coming down them.
    /// </summary>
    const float StepHeight = 0.6f, Reach = 0.55f, Radius = 0.3f, Height = 1.3f;
    MultiMesh _body = null!; MultiMeshInstance3D _drawn = null!; Color _clothes; float _size = 1; (int, int, bool, int) _looks = (-1, 0, false, 0);
    /// <summary>What they wear, as a number of the crowd's, and the seed of their looks: the same that everybody else is told of them.</summary>
    public int Worn, Seed;
    void Dress()
    {
        var now = (Worn, Seed, Held != Tool.None, Armour); if (now == _looks) return; _looks = now;
        var (figure, tint, size) = Crowd.Self(Worn, Seed, Held != Tool.None, Armour); (_clothes, _size, _moves) = (tint, size, figure.Moves); _body.Mesh = figure.Mesh; _drawn.MaterialOverride = figure.Material;
    }
    /// <summary>What they have in hand and on them, and whether the tool they were modelled with is put away for it.</summary>
    /// <summary>Something lies on their shoulder.</summary>
    public bool Burdened;
    public Has[] Has = System.Array.Empty<Has>(); public bool Bare; readonly System.Collections.Generic.Dictionary<(Has, int), (MultiMesh Many, MultiMeshInstance3D Node)> _borne = new();
    void Bear()
    {
        foreach (var (_, node) in _borne.Values) node.Visible = false; if (!_drawn.IsVisibleInTree() || _drawn.MaterialOverride is not ShaderMaterial body) return;
        foreach (var has in Has)
        {
            var key = (has, Things.BuildOf(body)); if (!_borne.TryGetValue(key, out var b)) { var (mesh, paint) = Things.On(has, body); b.Many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, InstanceCount = 1, Mesh = mesh }; AddChild(b.Node = new MultiMeshInstance3D { Multimesh = b.Many, MaterialOverride = paint, ExtraCullMargin = 3 + Rise.Most }); _borne[key] = b; }
            b.Many.Buffer = _buffer; b.Node.Visible = true;
        }
    }
    readonly float[] _buffer = new float[20];
    float _facing, _fall;
    Vector3 _start;

    Moves _moves = null!;
    /// <summary>The movement in hand and how far through it, and the one just left, which fades out over a moment.</summary>
    Clip _clip = Clip.Idle, _was = Clip.Idle;
    float _phase, _wasPhase, _fade;
    Clip? _work;
    float _workPhase;
    /// <summary>How long one movement takes to give way to the next, in seconds.</summary>
    const float FadeSeconds = 0.16f;
    /// <summary>What is in the hand.</summary>
    public Tool Held;
    /// <summary>Hurt badly enough to limp: slower, and no running. And moving with care behind a raised shield.</summary>
    public bool Wounded, Slow, Drunk;
    /// <summary>Their health, from 0 to 1: a limp eases as it comes back.</summary>
    public float Health = 1;
    /// <summary>They have a cart by the shafts and lean into it; with any cart they do not run.</summary>
    public bool Pulls, Carts;
    /// <summary>With the hood up.</summary>
    public bool Hooded;
    /// <summary>What armour is worn, 0 for none: a quilted jack, a mail shirt or a coat of plates.</summary>
    public int Armour;
    /// <summary>Limbs lost for good, as the figure shader takes them: 1 a leg, 2 an arm.</summary>
    public int Limbs;
    /// <summary>Whether they hold up a lit torch.</summary>
    public bool Lit;
    /// <summary>In the saddle: how much faster than on foot, as a part of it, and how high the body sits. Both are nought on foot.</summary>
    public float Swifter, Seat, Road = 1;
    /// <summary>Where the body is drawn, off from where they stand: on the bed they have lain down in.</summary>
    public Vector3 Aside;
    /// <summary>How fast time goes for them, as a part of what the clock says: less in the moment a blow lands.</summary>
    public float Tempo = 1;
    /// <summary>How fast the feet go behind a raised shield, in metres a second, and how much a wound slows them.</summary>
    const float GuardSpeed = 1.8f, WoundedPace = 0.7f;
    /// <summary>Which way the body faces, as an angle on the map: 0 is east and a quarter turn is north.</summary>
    public float Facing => _facing;

    /// <summary>A place to walk to, set by a click. Cleared on arrival, when a key is pressed, or when something is in the way.</summary>
    public Vector3? Goal
    {
        get => _goal;
        set { _goal = value; _goalLeft = float.MaxValue; _stalled = 0; _sent = null; _vias.Clear(); _viaEnd = null; }
    }
    /// <summary>
    /// A place to walk to round whatever stands in the way: set by a click, and by holding the button down. The feet are
    /// sent a stretch at a time, and the way is looked for again as they go, since walls are only solid near whoever is played.
    /// </summary>
    public Vector3? Sent
    {
        get => _sent;
        set { if (value is { } to) { if (_sent is not { } was || was.DistanceTo(to) > 0.25f) { if (_sent is not { } old || old.DistanceTo(to) > 3) _turned.Clear(); _sent = to; _plannedAt = -1; _lost = false; _route.Clear(); Plan(); } } else if (_sent != null) Goal = null; }
    }
    Vector3? _sent; bool _lost;
    /// <summary>Sends the feet somewhere by a way somebody knows, such as the lanes of a village: each turning in order, and round whatever stands between them.</summary>
    public void SendBy(System.Collections.Generic.IReadOnlyList<Vector3> turnings)
    {
        if (turnings.Count == 0) return; if (_viaEnd is { } end && end.DistanceTo(turnings[^1]) < 0.25f) return;
        Sent = null; _vias.Clear(); for (int i = 1; i < turnings.Count; i++) _vias.Add(turnings[i]); Sent = turnings[0]; _viaEnd = turnings[^1];
    }
    readonly System.Collections.Generic.List<Vector3> _vias = new(); Vector3? _viaEnd;
    /// <summary>On to the next turning of a known way, once the feet are nearly at this one.</summary>
    bool NextTurning()
    {
        if (_vias.Count == 0) return false; var next = _vias[0]; _vias.RemoveAt(0);
        _sent = next; _turned.Clear(); _route.Clear(); _lost = false; Plan(); return true;
    }
    float _plannedAt, _clock;
    /// <summary>How far ahead a way is looked for, how wide a square of ground is tried, how thin the body is taken to be in trying it, and how many squares at most are tried in one look.</summary>
    const float PlanReach = 13, PlanCell = 0.4f, PlanRadius = 0.26f, PlanEvery = 0.35f; const int PlanTries = 2500;

    /// <summary>Tells water too deep to wade from ground, for whoever looks for a way.</summary>
    public Func<Vector3, bool>? Wet;
    /// <summary>True if a body a little thinner than the player's fits at a spot: the thinness lets a way through a doorway be found on squares that do not line up with it.</summary>
    bool Fits(PhysicsDirectSpaceState3D space, Vector3 feet, bool whole = false)
    {
        if (Wet?.Invoke(feet) == true) return false;
        ref var body = ref whole ? ref _whole : ref _thin; body ??= new PhysicsShapeQueryParameters3D { Shape = new CylinderShape3D { Radius = whole ? Radius + 0.02f : PlanRadius, Height = Height - StepHeight - 0.1f }, CollisionMask = Kit.WallLayer };
        body.Transform = new Transform3D(Basis.Identity, feet + new Vector3(0, StepHeight + 0.05f + (Height - StepHeight) / 2, 0));
        return space.IntersectShape(body, 1).Count == 0;
    }
    PhysicsShapeQueryParameters3D? _thin, _whole;

    /// <summary>True if the body can walk straight from one spot to another on the level. Its whole breadth is reckoned with, but for the first half metre, where it may be leaving a wall, unless <paramref name="thin"/>.</summary>
    bool Straight(PhysicsDirectSpaceState3D space, Vector3 from, Vector3 to, bool thin = false)
    {
        float far = new Vector2(to.X - from.X, to.Z - from.Z).Length(); int n = Mathf.Max(1, Mathf.CeilToInt(far / 0.3f));
        for (int i = 1; i <= n; i++) if (!Fits(space, from.Lerp(to, i / (float)n) with { Y = from.Y }, !thin && far * i / n > 0.5f)) return false;
        return true;
    }

    /// <summary>Sends the feet the next stretch of the way to where they were sent: straight if nothing stands between, or else round it.</summary>
    void Plan()
    {
        if (_sent is not { } to) return; _plannedAt = _clock;
        var at = GlobalPosition; var space = GetWorld3D().DirectSpaceState;
        // A way once found is kept to, a stretch at a time, for as long as it stays open: looking afresh at every step makes for dithering between two ways round.
        if (_route.Count > 0)
        {
            int ahead = -1; for (int i = Mathf.Min(_route.Count - 1, 40); i >= 0; i--) if (Straight(space, at, _route[i] with { Y = at.Y }, i < 3)) { ahead = i; break; }
            if (ahead >= 0 && (ahead > 0 || new Vector2(_route[0].X - at.X, _route[0].Z - at.Z).Length() > 0.35f)) { var spot = _route[ahead] with { Y = at.Y }; _route.RemoveRange(0, ahead); if (_goal is not { } g || g.DistanceTo(spot) > 0.05f) { _goal = spot; _goalLeft = float.MaxValue; _stalled = 0; } return; }
            _route.Clear();
        }
        var flat = new Vector3(to.X - at.X, 0, to.Z - at.Z); float far = flat.Length();
        var aim = far > PlanReach ? at + flat * (PlanReach / far) : to with { Y = at.Y };
        void Send(Vector3 spot) { _goal = spot; _goalLeft = float.MaxValue; _stalled = 0; }
        if (!OnGround || at.Y > 0.3f || Mathf.Abs(to.Y - at.Y) > 0.3f || Straight(space, at, aim)) { Send(far > PlanReach ? aim : to); return; }
        // Squares of ground, the same ones wherever the feet are, so that what one look found the next need not try again.
        if (_triedAt.DistanceTo(at) > 4 || Mathf.Abs(_triedAt.Y - at.Y) > 0.2f) { _tried.Clear(); _triedAt = at; }
        (int X, int Z) Cell(Vector3 v) => (Mathf.RoundToInt(v.X / PlanCell), Mathf.RoundToInt(v.Z / PlanCell));
        Vector3 Spot((int X, int Z) c) => new(c.X * PlanCell, at.Y, c.Z * PlanCell);
        _turned.Add(at); if (_turned.Count > 24) { Goal = null; return; }       // round and round: there is no way
        var start = Cell(at); var goal = Cell(to); int reach = Mathf.CeilToInt(PlanReach / PlanCell) + 2;
        var came = new System.Collections.Generic.Dictionary<(int, int), (int, int)> { [start] = start }; var cost = new System.Collections.Generic.Dictionary<(int, int), float> { [start] = 0 };
        var open = new System.Collections.Generic.PriorityQueue<(int X, int Z), float>(); open.Enqueue(start, 0);
        float Left((int X, int Z) c) => new Vector2(c.X - goal.X, c.Z - goal.Z).Length();
        bool near = far < 9;       // so near that whatever way there is lies within what is looked at
        float edge = (PlanReach - 1) / PlanCell; bool Edge((int X, int Z) c) { if (near || new Vector2(c.X - start.X, c.Z - start.Z).Length() < edge) return false; var s = Spot(c); foreach (var been in _turned) if (new Vector2(been.X - s.X, been.Z - s.Z).Length() < 5) return false; return true; }       // not back to where a way was already looked for
        // What it costs to cross a square: more where the shoulders brush a wall, as in a doorway, and nought where there is no crossing it.
        int Tight((int X, int Z) c) { if (Mathf.Abs(c.X - start.X) > reach || Mathf.Abs(c.Z - start.Z) > reach) return 0; if (!_tried.TryGetValue(c, out int cost_)) _tried[c] = cost_ = Fits(space, Spot(c), true) ? 1 : Fits(space, Spot(c)) ? 5 : 0; return cost_; }
        bool Free((int X, int Z) c) => Tight(c) > 0;
        // Where the looking ends: at the place, or at whichever square it would have gone on from, which is the one on the likeliest way round.
        // The looking ends at the place, or at the rim of what can be told from here, at whichever square there lies on the shortest way.
        (int X, int Z) best = start; bool found = false, out_ = false; int tries = 0; float least = Left(start);
        while (open.TryDequeue(out var c, out _))
        {
            if (Left(c) < 0.8f / PlanCell) { best = c; found = true; break; } if (Edge(c)) { best = c; out_ = true; break; }
            if (Left(c) < least) { least = Left(c); best = c; } if (tries++ >= PlanTries) break;
            for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++)
            {
                if (dx == 0 && dz == 0) continue; var n = (c.X + dx, c.Z + dz);
                if (!Free(n) || (dx != 0 && dz != 0 && (!Free((c.X + dx, c.Z)) || !Free((c.X, c.Z + dz))))) continue;      // no cutting a corner
                float g = cost[c] + (dx != 0 && dz != 0 ? 1.414f : 1) * Tight(n); if (cost.TryGetValue(n, out float had) && had <= g) continue;
                cost[n] = g; came[n] = c; open.Enqueue(n, g + Left(n));
            }
        }
        // No way to a place so near: it is taken up, or shut. They go as near as they can and stay there, not off round the houses to look for another.
        if (near && !found)
        {
            if (best == start || least > Left(start) - 1) { if (!NextTurning()) Goal = null; return; }
            to = Spot(best); if (_vias.Count == 0) _sent = to; found = true;
        }
        if (best == start || (!found && !out_ && least > Left(start) - 1)) { Send(far > PlanReach ? aim : to); return; }      // shut in, or shut out: the feet try it, and give up at the wall
        var way = new System.Collections.Generic.List<(int X, int Z)>(); for (var c = best; c != start; c = came[c]) way.Add(c); way.Reverse();
        // The furthest square of the way that can be walked to straight.
        int next = 0; for (int i = Mathf.Min(way.Count - 1, 40); i > 0; i--) if (Straight(space, at, Spot(way[i]), i < 3)) { next = i; break; }
        _route.Clear(); for (int i = next; i < way.Count; i++) _route.Add(Spot(way[i])); if (found) _route.Add(to with { Y = at.Y });
        Send(next == way.Count - 1 && found ? to : Spot(way[next]));
    }
    readonly System.Collections.Generic.List<Vector3> _route = new(), _turned = new();
    readonly System.Collections.Generic.Dictionary<(int, int), int> _tried = new(); Vector3 _triedAt = new(1e9f, 0, 0);
    Vector3? _goal;
    float _goalLeft, _stalled;
    /// <summary>How long to push at something in the way of a goal before giving it up, in seconds.</summary>
    const float GiveUpAfter = 0.7f;
    /// <summary>How long the feet take to gather way and to lose it, in seconds, and how fast they step aside or back with the body turned elsewhere, as a part of the pace forward.</summary>
    public const float EaseIn = 0.12f, EaseOut = 0.10f, AsidePace = 0.8f;
    Vector3 _pace;
    /// <summary>Where the feet are.</summary>
    public Vector3 Feet => GlobalPosition;
    /// <summary>Where the feet are drawn: a step up or down is taken at once and shown smoothly.</summary>
    public Vector3 Shown => GlobalPosition + new Vector3(0, _lift, 0);
    float _lift;
    public bool OnGround { get; private set; } = true;

    /// <summary>Shows the player at their work: which movement, and how far through it from 0 to 1. Call every frame while the work lasts.</summary>
    public void Work(Clip clip, float phase) { _work = clip; _workPhase = phase; }

    /// <summary>Back to standing and walking.</summary>
    public void Rest() => _work = null;

    /// <summary>Turns to face a spot at once: something about to be worked on.</summary>
    public void Face(Vector3 spot)
    {
        var to = spot - GlobalPosition;
        if (to.X * to.X + to.Z * to.Z > 0.0001f) _facing = Mathf.Atan2(-to.Z, to.X);
        Pose();
    }

    public override void _Ready()
    {
        MotionMode = MotionModeEnum.Floating;
        WallMinSlideAngle = 0;
        CollisionLayer = 0;
        CollisionMask = Kit.WallLayer;      // stairs are for the feet only
        AddChild(new CollisionShape3D
        {
            Shape = new CylinderShape3D { Radius = Radius, Height = Height - StepHeight },
            Position = new Vector3(0, StepHeight + (Height - StepHeight) / 2, 0),
        });
        _body = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, InstanceCount = 1 };
        AddChild(_drawn = new MultiMeshInstance3D { Multimesh = _body, ExtraCullMargin = 3 + Rise.Most }); Dress();
        _start = GlobalPosition;
        Pose();
    }

    /// <summary>Puts the player somewhere at once.</summary>
    public void Teleport(Vector3 feet, float facing = 0)
    {
        GlobalPosition = feet; Velocity = Vector3.Zero; _pace = Vector3.Zero;
        _fall = 0; _lift = 0; _facing = facing; Goal = null;
        _on = null; _offLadder = false;
        _hold = 3;      // long enough for the floors here to become solid
        Pose();
    }
    int _hold;

    /// <summary>The ladders within reach of anyone on foot, if the world has told the player of them.</summary>
    public Ladders? Ladders;
    /// <summary>The ladder being climbed, how far up it the feet are from 0 at the foot to 1 at the top, and which way they are going.</summary>
    Ladder? _on;
    float _rung;
    bool _up;
    /// <summary>The way the feet were heading when they took the ladder: leaning on the keys the other way turns the climber round.</summary>
    Vector3 _took;
    /// <summary>
    /// Set when a climb ends, and cleared once the feet have stood still for a moment: whoever holds a key down all
    /// the way up a ladder is not sent straight down the hatch again, or up the next ladder.
    /// </summary>
    bool _offLadder;
    /// <summary>True while the player is on a ladder.</summary>
    public bool Climbing => _on != null;
    /// <summary>How fast a ladder is climbed, in metres a second along it, and how far up one round of the climbing movement carries the body.</summary>
    public const float ClimbSpeed = 1.7f, ClimbStride = 0.6f;
    /// <summary>How near the foot of a ladder, or the hatch at its top, the feet have to come to take it, and how near the hatch nobody can help taking it.</summary>
    const float LadderReach = 0.45f, HatchMiddle = 0.4f;       // a hatch is 0.9 m across: anyone standing over the hole is on the ladder

    /// <summary>Takes a ladder if the feet are at one end of it and heading for it. True if a climb began.</summary>
    /// <param name="sent">Where a click sent the player, even if the feet have just got there.</param>
    bool TakeLadder(Vector3 wish, Vector3? sent)
    {
        if (Ladders == null) return false;
        bool still = wish.LengthSquared() < 0.01f;
        if (still) _offLadder = false;
        if (_offLadder) return false;
        var at = GlobalPosition;
        // Sent somewhere by a click, the player takes only the ladder the click was on, not one that happens to be on the way.
        // On a slow frame the feet can be there before anything has looked, so arriving counts as well as approaching.
        bool keys = sent == null && !still;
        bool Aimed(Vector3 end) => sent is { } goal && new Vector2(goal.X - end.X, goal.Z - end.Z).Length() < 0.3f;
        var space = GetWorld3D().DirectSpaceState;
        // A ladder is only any use with a hole over its top and a clear floor beside the hole to step off onto.
        bool Open(in Ladder ladder) => Under(space, ladder.Top) < ladder.Top.Y - 0.6f;       // whatever stands further down the hole is not a floor over it
        if (OnGround && Ladders.Near(at, false, LadderReach) is { } up && Open(up) && StepOff(space, up) != null)
        {
            // Up: walking into the ladder the way it leans, or sent to its foot by a click.
            var lean = new Vector3(up.Top.X - up.Foot.X, 0, up.Top.Z - up.Foot.Z).Normalized();
            if ((keys && wish.Dot(lean) > 0.5f) || Aimed(up.Foot)) { _on = up; _rung = 0; _up = true; }
        }
        if (_on == null && Ladders.Near(at, true, LadderReach) is { } down && Open(down))
        {
            // Down: walking at the hatch, sent to it by a click, or standing over the middle of it. On a slow frame one stride
            // can carry the feet from the floor to over the hole, so someone just beginning to drop through is caught by the ladder too.
            var to = new Vector3(down.Top.X - at.X, 0, down.Top.Z - at.Z);
            float far = to.Length();
            if (far < HatchMiddle || (keys && wish.Dot(to / Mathf.Max(far, 0.001f)) > 0.5f) || Aimed(down.Top)) { _on = down; _rung = 1; _up = false; }
        }
        if (_on == null) return false;
        Goal = null; _fall = 0; _lift = 0;
        _took = still ? Vector3.Zero : wish.Normalized();
        return true;
    }

    /// <summary>Where a climber steps off at the top of a ladder: the first of its two places with a floor under it and nothing standing on it.</summary>
    Vector3? StepOff(PhysicsDirectSpaceState3D space, in Ladder ladder)
    {
        foreach (var off in new[] { ladder.Off, ladder.OrOff })
            if (Under(space, off) != float.MinValue && Clear(space, off)) return off;
        return null;
    }

    /// <summary>True if the body fits at a spot without standing in a wall or a crate.</summary>
    bool Clear(PhysicsDirectSpaceState3D space, Vector3 feet)
    {
        _probe ??= new PhysicsShapeQueryParameters3D { Shape = new CylinderShape3D { Radius = Radius, Height = Height - StepHeight }, CollisionMask = Kit.WallLayer };
        _probe.Transform = new Transform3D(Basis.Identity, feet + new Vector3(0, StepHeight + (Height - StepHeight) / 2, 0));
        return space.IntersectShape(_probe, 1).Count == 0;
    }
    PhysicsShapeQueryParameters3D? _probe;

    /// <summary>Carries a climb on by one frame.</summary>
    void Climb(float delta, Vector3 wish)
    {
        var ladder = _on!.Value;
        var rise = ladder.Top - ladder.Foot;
        var lean = new Vector3(rise.X, 0, rise.Z).Normalized();
        if (wish.LengthSquared() > 0.01f && wish.Dot(_took) < -0.5f) { _up = !_up; _took = -_took; }
        float was = _rung;
        _rung = Mathf.MoveToward(_rung, _up ? 1 : 0, ClimbSpeed * delta / rise.Length());
        GlobalPosition = ladder.Foot + rise * _rung;
        Velocity = Vector3.Zero;
        _facing = Mathf.LerpAngle(_facing, Mathf.Atan2(-lean.Z, lean.X), 1 - Mathf.Exp(-14 * delta));
        if (_rung >= 1)
        {
            // Off at the top, onto the floor beside the hatch. If something has been put there since the climb began, down again.
            if (StepOff(GetWorld3D().DirectSpaceState, ladder) is { } off) { GlobalPosition = off; _on = null; }
            else _up = false;
        }
        else if (_rung <= 0)
        {
            // Off at the foot. The art stands the climber close to the wall behind, so a step in toward the ladder if the body does not fit.
            var space = GetWorld3D().DirectSpaceState;
            var foot = ladder.Foot;
            for (int i = 0; i < 8 && !Clear(space, foot); i++) foot += lean * 0.05f;
            GlobalPosition = foot; _on = null;
        }
        if (_on == null) { _offLadder = true; OnGround = true; _fall = 0; }
        Animate(delta, Clip.Climb, (_rung - was) * rise.Y);
    }

    /// <summary>Moves for one frame.</summary>
    /// <param name="wish">Which way the keys point, on the flat, up to 1 long. Nothing held walks on toward the goal, if there is one.</param>
    /// <param name="aim">Which way the body is turned whatever way the feet go, as with a weapon out and the pointer on a foe. Steps to the side and back are shorter.</param>
    /// <param name="sharp">True for a spring or anything else that takes no moment to gather way.</param>
    public void Step(float delta, Vector3 wish, bool run, float? aim = null, bool sharp = false)
    {
        if (_hold > 0) { _hold--; _pace = Vector3.Zero; Animate(0, Clip.Idle, 0); return; }
        _clock += delta;
        if (Drunk && wish.LengthSquared() > 0.001f) wish = wish.Rotated(Vector3.Up, 0.4f * Mathf.Sin((float)_clock * 2.3f));      // drunk: they cannot hold a line
        delta = Mathf.Min(delta, 0.25f);        // after a long hitch, walk on from here rather than leap
        run &= !Wounded && !Slow && !Carts;
        float speed = (Seat > 0 || Carts ? run ? RideRun : RideWalk : run ? RunSpeed : WalkSpeed) * (1 + Swifter) * Road;
        if (Wounded) speed *= Mathf.Lerp(WoundedPace, 1, Mathf.Clamp((Health * 100 - Sim.Combat.WakesWith) / (Sim.Combat.Limps - Sim.Combat.WakesWith), 0, 1));
        if (Slow) speed = Mathf.Min(speed, GuardSpeed);
        var sent = wish.LengthSquared() > 0.001f ? null : Goal;
        if (wish.LengthSquared() > 0.001f) Goal = null;
        else if (Goal is { } goal)
        {
            if (_sent is { } via && _vias.Count > 0 && new Vector2(via.X - GlobalPosition.X, via.Z - GlobalPosition.Z).Length() < 2.2f) NextTurning();
            if (_sent != null && _clock - _plannedAt > PlanEvery) Plan();
            if (Goal is not { } still) { wish = Vector3.Zero; goto walk; }
            goal = still;
            var to = new Vector3(goal.X - GlobalPosition.X, 0, goal.Z - GlobalPosition.Z);
            float left = to.Length();
            if (left < _goalLeft - 0.02f) { _goalLeft = left; _stalled = 0; }
            else _stalled += delta;
            bool last = _vias.Count == 0 && (_sent is not { } end || new Vector2(end.X - goal.X, end.Z - goal.Z).Length() < 0.05f);
            if (_stalled > GiveUpAfter && _sent != null && !_lost) { _lost = true; _route.Clear(); _tried.Clear(); Plan(); }       // held up: one more look, afresh
            else if (_stalled > GiveUpAfter) Goal = null;       // a wall is in the way
            else if (left < (last ? 0.12f : 0.3f)) { if (last) Goal = null; else Plan(); }       // there, or at a turning of the way
            else
            {
                wish = to / left;
                // Slowing in time to stop on the spot.
                if (last) speed = Mathf.Min(speed, Mathf.Max(0.6f, Mathf.Sqrt(2 * left * speed / EaseOut)));
                speed = Mathf.Min(speed, left / Mathf.Max(delta, 0.001f));
            }
        }
        walk:
        wish.Y = 0;
        if (wish.LengthSquared() > 1) wish = wish.Normalized();
        if (_on != null || TakeLadder(wish, sent)) { _pace = Vector3.Zero; Climb(delta, wish); return; }
        // With the body turned one way and the feet going another, the steps are shorter.
        if (aim is { } turned && wish.LengthSquared() > 0.01f && wish.Normalized().Dot(new Vector3(Mathf.Cos(turned), 0, -Mathf.Sin(turned))) < 0.5f) speed *= AsidePace;
        // Weight: a moment to gather way and a moment to lose it, never faster than the pace itself.
        var want = wish * speed; float top = Mathf.Max(speed, _pace.Length());
        _pace = sharp || Seat > 0 ? want : _pace.MoveToward(want, top * delta / (want.LengthSquared() > _pace.LengthSquared() ? EaseIn : EaseOut));

        // Short steps, so that a slow frame cannot carry the body into a stair before the feet have found it.
        var before = GlobalPosition;
        int steps = Mathf.Clamp(Mathf.CeilToInt(delta * 45), 1, 12);
        float part = delta / steps;
        for (int i = 0; i < steps; i++)
        {
            float y = GlobalPosition.Y;
            Velocity = _pace * (Tempo / steps);      // MoveAndSlide moves by a whole frame's worth each call
            MoveAndSlide();
            var at = GlobalPosition;
            at.Y = Settle(at with { Y = y }, part);
            if (OnGround) _lift -= at.Y - y;        // the body steps at once; the figure catches up over a few frames
            GlobalPosition = at;
        }
        _lift = Mathf.Abs(_lift) > 1.5f ? 0 : _lift * Mathf.Exp(-16 * delta);
        Velocity = Vector3.Zero;
        if (GlobalPosition.Y < -30) Teleport(_start);

        var moved = GlobalPosition - before;
        moved.Y = 0;
        float went = moved.Length();
        bool going = went > 0.5f * delta && (wish.LengthSquared() > 0.01f || _pace.LengthSquared() > 0.6f);
        if (went < 0.3f * _pace.Length() * delta && wish.LengthSquared() > 0.01f) _pace *= Mathf.Exp(-40 * delta);       // against a wall there is no way to keep; by the clock, or at many frames a second nobody would ever set off
        if (aim is { } faces) _facing = Mathf.LerpAngle(_facing, faces, 1 - Mathf.Exp(-18 * delta));
        else if (going && wish.LengthSquared() > 0.01f) _facing = Mathf.LerpAngle(_facing, Mathf.Atan2(-wish.Z, wish.X), 1 - Mathf.Exp(-14 * delta));
        Animate(delta, Seat > 0 ? going && run ? Clip.RideTrot : Clip.Ride : going ? run ? Clip.Run : Pulls ? Clip.Push : Wounded || Drunk ? Clip.Limp : Burdened ? Clip.Carry : Clip.Walk : Clip.Idle, went);
    }

    /// <summary>Carries the body's movement on by one frame: the work in hand if there is any, or else standing, walking or running.</summary>
    /// <param name="went">How far the feet went over the ground this frame, in metres.</param>
    void Animate(float delta, Clip gait, float went)
    {
        var now = _work ?? gait;
        if (now != _clip && _fade > 0 && now == _was)
        {
            // Turning back to what was being left, as in stopping and setting off again: the fade runs the other way, so nothing jumps.
            (_clip, _was) = (_was, _clip);
            (_phase, _wasPhase) = (_wasPhase, _phase);
            _fade = 1 - _fade;
        }
        else if (now != _clip && _fade <= 0)
        {
            bool inStep = (now is Clip.Walk or Clip.Run or Clip.Limp or Clip.Push or Clip.Carry) && (_clip is Clip.Walk or Clip.Run or Clip.Limp or Clip.Push or Clip.Carry);       // a walk breaks into a run without missing a step
            _was = _clip; _wasPhase = _phase; _fade = 1;
            _clip = now;
            if (!inStep) _phase = 0;
        }
        // Anything else waits the instant it takes the fade in hand to finish: two movements can be mixed, not three.
        _fade = Mathf.MoveToward(_fade, 0, delta / FadeSeconds);
        _phase = _clip switch
        {
            Clip.Walk => (_phase + went / Crowd.WalkStride) % 1,        // the legs keep step with the ground
            Clip.Carry => (_phase + went / (float)Crowd.PorterStride) % 1,
            Clip.Run => (_phase + went / Crowd.RunStride) % 1,
            Clip.Limp => (_phase + went / (Crowd.WalkStride * 0.8f)) % 1,
            Clip.Push => (_phase + went / (Crowd.WalkStride * 0.7f)) % 1,        // short steps, leaning into the shafts
            Clip.Climb => (_phase + went / ClimbStride + 1) % 1,        // hand over hand with the rungs, and back the same way coming down
            Clip.Ride => (_phase + (went > 0.2f * delta ? went / Train.HorseStride : delta / 7)) % 1,       // with the horse's own steps, and hardly at all while it stands
            Clip.RideTrot => (_phase + went / Train.HorseTrots) % 1,
            Clip.Idle => (_phase + delta / _moves.Length(Clip.Idle)) % 1,
            _ => _workPhase,
        };
        Pose();
    }

    /// <summary>The height the feet should be at: on whatever is under them, or falling if nothing is.</summary>
    float Settle(Vector3 at, float delta)
    {
        var space = GetWorld3D().DirectSpaceState;
        float land = at.Y - Reach <= 0 ? 0 : float.MinValue;        // out of doors the ground is flat
        // What is under the middle of the body decides. Only over a gap, such as the edge of a stairwell, do the sides get a say.
        float floor = Mathf.Max(land, Under(space, at));
        if (floor == float.MinValue)
            foreach (var side in Sides) floor = Mathf.Max(floor, Under(space, at + side));
        if (floor == float.MinValue)
        {
            OnGround = false;
            _fall += 22 * delta;
            return at.Y - _fall * delta;
        }
        OnGround = true; _fall = 0;
        return floor;
    }
    Godot.Collections.Array<Rid>? _skip;
    static readonly Vector3[] Sides = { new(0.26f, 0, 0), new(-0.26f, 0, 0), new(0, 0, 0.26f), new(0, 0, -0.26f) };

    /// <summary>The height of the floor or stair under a point, if there is one within a step up or a reach down.</summary>
    float Under(PhysicsDirectSpaceState3D space, Vector3 at)
    {
        _skip ??= new Godot.Collections.Array<Rid> { GetRid() };
        var from = at + new Vector3(0, StepHeight, 0);
        var query = PhysicsRayQueryParameters3D.Create(from, from + new Vector3(0, -StepHeight - Reach, 0));
        query.Exclude = _skip;
        query.CollisionMask = Kit.WallLayer | Kit.StepLayer;
        var hit = space.IntersectRay(query);
        return hit.Count > 0 ? hit["position"].AsVector3().Y : float.MinValue;
    }

    void Pose()
    {
        Dress(); var m = new Basis(Vector3.Up, _facing).Scaled(Vector3.One * _size);
        var b = _buffer;
        b[0] = m.X.X; b[1] = m.Y.X; b[2] = m.Z.X; b[3] = Aside.X;
        b[4] = m.X.Y; b[5] = m.Y.Y; b[6] = m.Z.Y; b[7] = _lift + Seat + Aside.Y;
        b[8] = m.X.Z; b[9] = m.Y.Z; b[10] = m.Z.Z; b[11] = Aside.Z;
        var worn = _clothes; b[12] = worn.R; b[13] = worn.G; b[14] = worn.B; b[15] = Hooded ? 0 : 1;
        var move = Crowd.Moving(_clip, _phase, Bare ? Figures.OwnTool : (int)Held, _was, _wasPhase, _fade, Limbs, Lit);
        b[16] = move.X; b[17] = move.Y; b[18] = move.Z; b[19] = move.W;
        _body.Buffer = b; Bear();
    }
}
