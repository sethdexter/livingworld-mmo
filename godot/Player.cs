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
    public const float WalkSpeed = 4.2f, RunSpeed = 7.5f;
    /// <summary>
    /// How high a step is climbed without help, how far below the feet a floor is still stood on, how wide the body
    /// is, and how high it reaches. The top is at the shoulders, not the crown of the head: the kit's stairs start
    /// in the doorway, and a body any taller knocks on the lintel coming down them.
    /// </summary>
    const float StepHeight = 0.6f, Reach = 0.55f, Radius = 0.3f, Height = 1.3f;
    static readonly Color Clothes = new(0.55f, 0.4f, 0.13f);        // nobody else in town wears ochre

    MultiMesh _body = null!;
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
    public bool Wounded, Slow;
    /// <summary>With the hood up.</summary>
    public bool Hooded;
    /// <summary>In the saddle: how much faster than on foot, as a part of it, and how high the body sits. Both are nought on foot.</summary>
    public float Swifter, Seat;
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
        set { _goal = value; _goalLeft = float.MaxValue; _stalled = 0; }
    }
    Vector3? _goal;
    float _goalLeft, _stalled;
    /// <summary>How long to push at something in the way of a goal before giving it up, in seconds.</summary>
    const float GiveUpAfter = 0.7f;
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
        // A traveller's dress that nobody in town wears, with the tools of the trades and the town's arms to take in hand.
        var figure = Figures.Load(Figures.Near, "courier", Crowd.ClothGain, false,
            ("woodcutter", "tool_r", Tool.Axe), ("miner", "tool_r", Tool.Pick), ("builder", "tool_r", Tool.Hammer), ("carpenter", "tool_r", Tool.Saw),
            ("guard", "tool_r", Tool.Spear), ("militia_sword", "tool_r", Tool.Sword), ("militia_sword", "tool_l", Tool.Sword), ("militia_maul", "tool_r", Tool.Maul));
        _moves = figure.Moves;
        _body = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = figure.Mesh, InstanceCount = 1 };
        AddChild(new MultiMeshInstance3D { Multimesh = _body, MaterialOverride = figure.Material, ExtraCullMargin = 3 });
        _start = GlobalPosition;
        Pose();
    }

    /// <summary>Puts the player somewhere at once.</summary>
    public void Teleport(Vector3 feet, float facing = 0)
    {
        GlobalPosition = feet; Velocity = Vector3.Zero;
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
    public void Step(float delta, Vector3 wish, bool run)
    {
        if (_hold > 0) { _hold--; Animate(0, Clip.Idle, 0); return; }
        delta = Mathf.Min(delta, 0.25f);        // after a long hitch, walk on from here rather than leap
        run &= !Wounded && !Slow;
        float speed = (run ? RunSpeed : WalkSpeed) * (1 + Swifter);
        if (Wounded) speed *= WoundedPace;
        if (Slow) speed = Mathf.Min(speed, GuardSpeed);
        var sent = wish.LengthSquared() > 0.001f ? null : Goal;
        if (wish.LengthSquared() > 0.001f) Goal = null;
        else if (Goal is { } goal)
        {
            var to = new Vector3(goal.X - GlobalPosition.X, 0, goal.Z - GlobalPosition.Z);
            float left = to.Length();
            if (left < _goalLeft - 0.02f) { _goalLeft = left; _stalled = 0; }
            else _stalled += delta;
            if (left < 0.12f || _stalled > GiveUpAfter) Goal = null;       // there, or a wall is in the way
            else { wish = to / left; speed = Mathf.Min(speed, left / Mathf.Max(delta, 0.001f)); }
        }
        wish.Y = 0;
        if (wish.LengthSquared() > 1) wish = wish.Normalized();
        if (_on != null || TakeLadder(wish, sent)) { Climb(delta, wish); return; }

        // Short steps, so that a slow frame cannot carry the body into a stair before the feet have found it.
        var before = GlobalPosition;
        int steps = Mathf.Clamp(Mathf.CeilToInt(delta * 45), 1, 12);
        float part = delta / steps;
        for (int i = 0; i < steps; i++)
        {
            float y = GlobalPosition.Y;
            Velocity = wish * (speed * Tempo / steps);      // MoveAndSlide moves by a whole frame's worth each call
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
        bool going = went > 0.3f * delta && wish.LengthSquared() > 0.01f;
        if (going) _facing = Mathf.LerpAngle(_facing, Mathf.Atan2(-wish.Z, wish.X), 1 - Mathf.Exp(-14 * delta));
        Animate(delta, going && Seat <= 0 ? run ? Clip.Run : Wounded ? Clip.Limp : Clip.Walk : Clip.Idle, went);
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
            bool inStep = (now is Clip.Walk or Clip.Run or Clip.Limp) && (_clip is Clip.Walk or Clip.Run or Clip.Limp);       // a walk breaks into a run without missing a step
            _was = _clip; _wasPhase = _phase; _fade = 1;
            _clip = now;
            if (!inStep) _phase = 0;
        }
        // Anything else waits the instant it takes the fade in hand to finish: two movements can be mixed, not three.
        _fade = Mathf.MoveToward(_fade, 0, delta / FadeSeconds);
        _phase = _clip switch
        {
            Clip.Walk => (_phase + went / Crowd.WalkStride) % 1,        // the legs keep step with the ground
            Clip.Run => (_phase + went / Crowd.RunStride) % 1,
            Clip.Limp => (_phase + went / (Crowd.WalkStride * 0.8f)) % 1,
            Clip.Climb => (_phase + went / ClimbStride + 1) % 1,        // hand over hand with the rungs, and back the same way coming down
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
        var m = new Basis(Vector3.Up, _facing);
        var b = _buffer;
        b[0] = m.X.X; b[1] = m.Y.X; b[2] = m.Z.X; b[3] = 0;
        b[4] = m.X.Y; b[5] = m.Y.Y; b[6] = m.Z.Y; b[7] = _lift + Seat;
        b[8] = m.X.Z; b[9] = m.Y.Z; b[10] = m.Z.Z; b[11] = 0;
        b[12] = Clothes.R; b[13] = Clothes.G; b[14] = Clothes.B; b[15] = Hooded ? 0 : 1;
        var move = Crowd.Moving(_clip, _phase, (int)Held, _was, _wasPhase, _fade);
        b[16] = move.X; b[17] = move.Y; b[18] = move.Z; b[19] = move.W;
        _body.Buffer = b;
    }
}
