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
    static readonly Color Clothes = new(0.74f, 0.57f, 0.2f);        // nobody else in town wears ochre

    MultiMesh _body = null!;
    readonly float[] _buffer = new float[20];
    float _stride, _facing, _moving, _fall;
    Vector3 _start;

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
    /// <summary>How far the right arm is raised, in radians, while working at something.</summary>
    public float ArmRaised;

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
        var figure = Figures.Load("townsman", Crowd.ClothGain);
        _body = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = figure.Mesh, InstanceCount = 1 };
        AddChild(new MultiMeshInstance3D { Multimesh = _body, MaterialOverride = figure.Material, ExtraCullMargin = 2 });
        _start = GlobalPosition;
        Pose(0);
    }

    /// <summary>Puts the player somewhere at once.</summary>
    public void Teleport(Vector3 feet, float facing = 0)
    {
        GlobalPosition = feet; Velocity = Vector3.Zero;
        _fall = 0; _lift = 0; _facing = facing; Goal = null;
        _hold = 3;      // long enough for the floors here to become solid
        Pose(0);
    }
    int _hold;

    /// <summary>Moves for one frame.</summary>
    /// <param name="wish">Which way the keys point, on the flat, up to 1 long. Nothing held walks on toward the goal, if there is one.</param>
    public void Step(float delta, Vector3 wish, bool run)
    {
        if (_hold > 0) { _hold--; return; }
        delta = Mathf.Min(delta, 0.25f);        // after a long hitch, walk on from here rather than leap
        float speed = run ? RunSpeed : WalkSpeed;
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

        // Short steps, so that a slow frame cannot carry the body into a stair before the feet have found it.
        var before = GlobalPosition;
        int steps = Mathf.Clamp(Mathf.CeilToInt(delta * 45), 1, 12);
        float part = delta / steps;
        for (int i = 0; i < steps; i++)
        {
            float y = GlobalPosition.Y;
            Velocity = wish * (speed / steps);      // MoveAndSlide moves by a whole frame's worth each call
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
        _moving = Mathf.MoveToward(_moving, going ? 1 : 0, delta * 7);
        _stride = (_stride + went * (run ? 2.3f : 3.1f)) % Mathf.Tau;
        if (going) _facing = Mathf.LerpAngle(_facing, Mathf.Atan2(-wish.Z, wish.X), 1 - Mathf.Exp(-14 * delta));
        Pose(run && going ? 1.3f : 1);
    }

    /// <summary>The height the feet should be at: on whatever is under them, or falling if nothing is.</summary>
    float Settle(Vector3 at, float delta)
    {
        var space = GetWorld3D().DirectSpaceState;
        _skip ??= new Godot.Collections.Array<Rid> { GetRid() };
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
        var from = at + new Vector3(0, StepHeight, 0);
        var query = PhysicsRayQueryParameters3D.Create(from, from + new Vector3(0, -StepHeight - Reach, 0));
        query.Exclude = _skip;
        query.CollisionMask = Kit.WallLayer | Kit.StepLayer;
        var hit = space.IntersectRay(query);
        return hit.Count > 0 ? hit["position"].AsVector3().Y : float.MinValue;
    }

    void Pose(float reach)
    {
        float hop = Mathf.Abs(Mathf.Cos(_stride)) * 0.05f * _moving;
        var m = new Basis(Vector3.Up, _facing) * new Basis(Vector3.Back, -0.06f * _moving * reach);
        var b = _buffer;
        b[0] = m.X.X; b[1] = m.Y.X; b[2] = m.Z.X; b[3] = 0;
        b[4] = m.X.Y; b[5] = m.Y.Y; b[6] = m.Z.Y; b[7] = hop + _lift;
        b[8] = m.X.Z; b[9] = m.Y.Z; b[10] = m.Z.Z; b[11] = 0;
        b[12] = Clothes.R; b[13] = Clothes.G; b[14] = Clothes.B; b[15] = 1;
        b[16] = _stride; b[17] = _moving * reach; b[18] = ArmRaised; b[19] = 0;
        _body.Buffer = b;
    }
}
