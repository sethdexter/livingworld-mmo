using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

/// <summary>A beast on the move: its legs go by the ground it covers, and it eases between standing and going.</summary>
public sealed class Drawing
{
    public Trailing Way; float _pace, _going, _phase; double _clock; Clip _gait = Clip.Walk;
    /// <summary>What the figure shader wants for this moment.</summary>
    /// <param name="stride">How far one round of its walk takes it.</param>
    /// <param name="hauls">Leaning into a load rather than walking free.</param>
    public Vector4 Step(float delta, float went, Moves moves, float stride, bool hauls)
    {
        _clock += delta; if (delta > 0) _pace = Mathf.Lerp(_pace, Mathf.Abs(went) / delta, 1 - Mathf.Exp(-10 * delta)); bool goes = _pace > 0.15f; _going = Mathf.MoveToward(_going, goes ? 1 : 0, delta * 4);
        if (goes) _gait = _pace > (_gait == Clip.Run ? 4.4f : 5f) ? Clip.Run : hauls && _pace < 2.6f ? Clip.Saw : Clip.Walk;      // the pulling movement goes under the saw's name for beasts
        _phase = Mathf.PosMod(_phase + went / (stride * (_gait == Clip.Run ? 1.9f : _gait == Clip.Saw ? 0.8f : 1)), 1);
        return Crowd.Moving(_gait, _phase, 0, Clip.Idle, (float)(_clock / moves.Length(Clip.Idle) % 1), 1 - _going);
    }
}

/// <summary>Beasts led on a rope and an ox before a cart, which follow in the steps of whoever leads them, and a heap of sheaves and logs.</summary>
public partial class Train : Node3D
{
    const float OxStride = 1.35f; public const float HorseStride = 1.7f, HorseTrots = HorseStride * 1.9f;
    MultiMesh _cows = null!, _oxen = null!, _horse = null!; Moves _moves = null!; MeshInstance3D _heap = null!; Yard _yard = null!; Hauled? _cart; readonly Drawing _ox = new(), _nag = new(); readonly List<Drawing> _herd = new(); Vector3 _led; bool _set; (int, int) _heaped = (-1, -1);
    public override void _Ready()
    {
        var everywhere = new Aabb(new Vector3(-40000, -50, -40000), new Vector3(80000, 300, 80000));
        MultiMesh Herd(string name) { var figure = Figures.Load(Figures.Jointed, name, 1f); _moves = figure.Moves; var m = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = figure.Mesh, CustomAabb = everywhere }; AddChild(new MultiMeshInstance3D { Multimesh = m, MaterialOverride = figure.Material, CustomAabb = everywhere }); return m; }
        _cows = Herd("cow"); _oxen = Herd("ox"); _horse = Herd("horse"); _yard = new Yard(this);
        AddChild(_heap = new MeshInstance3D { MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://solid.gdshader") }, ExtraCullMargin = Rise.Most, Visible = false });
    }

    static readonly (string Thing, float X, float Z, float Up, float Turned)[] Load = { ("grain", -0.3f, -0.7f, 0, 0.3f), ("bundle", 0.3f, -0.6f, 0, 1.2f), ("log", 0.45f, 0.2f, 0, 1.57f), ("log", 0.15f, 0.2f, 0, 1.62f), ("flour", -0.35f, 0.1f, 0, 2), ("grain", -0.3f, 0.7f, 0, 1.5f), ("log", 0.32f, 0.2f, 0.38f, 1.53f), ("bundle", -0.32f, 0.4f, 0.42f, 0.8f), ("flour", 0.05f, -0.75f, 0.42f, 0.4f) };
    static readonly Dictionary<string, Mesh> _loads = new();
    /// <summary>A bag to either side behind the saddle, in the horse's own space: it looks along z.</summary>
    static readonly (string, Transform3D)[] Saddlebags = { ("satchel_full", new(new Basis(Vector3.Up, 0).Scaled(Vector3.One * 1.2f), new(0.30f, 1.22f, -0.42f))), ("satchel_full", new(new Basis(Vector3.Up, Mathf.Pi).Scaled(Vector3.One * 1.2f), new(-0.30f, 1.22f, -0.42f))) };
    static Mesh Harness(string thing) { if (!_loads.TryGetValue(thing, out var mesh)) { _loads[thing] = mesh = (Mesh)Things.Lying(thing).Duplicate(); mesh.SurfaceSetMaterial(0, Things.Paint()); } return mesh; }
    /// <summary>What lies on the bed of a cart that is so full, 0 to 3: sacks, bundles and logs, the more the fuller.</summary>
    public static void Loaded(int full, Transform3D body, Action<Mesh, Transform3D> put)
    {
        const float Bed = 0.93f;
        foreach (var l in Load.Take(full * 3))
        {
            if (!_loads.TryGetValue(l.Thing, out var mesh)) { _loads[l.Thing] = mesh = (Mesh)Things.Lying(l.Thing).Duplicate(); mesh.SurfaceSetMaterial(0, Things.Paint()); }
            put(mesh, body * new Transform3D(new Basis(Vector3.Up, l.Turned).Scaled(Vector3.One * 1.8f), new Vector3(l.X, Bed + l.Up, l.Z)));
        }
    }

    public void Go(float delta, Vector3 feet, Vector3 moved, int led, bool cart, bool horse, bool horseCart, bool ridden, float facing, bool byHand = false, int load = 0, bool bare = false)
    {
        feet.Y = 0; bool afresh = !_set || feet.DistanceTo(_led) > 12; _set = true; _led = feet; if (afresh) _cart = null;
        // Each goes after the one before it: whoever leads, a horse, whatever is before the cart, the cart, and then the beasts two by two.
        var last = feet; float lastFacing = facing; int horses = 0, oxen = 0;
        if (ridden) { float went = moved.Dot(Trailing.Way(facing)); _nag.Way.Set(feet, facing, 0); Show(_horse, horses++, _nag, went, HorseStride, false, 0); Saddled(true); }
        else if (horse && !horseCart) { Comes(_nag, 2.6f); Show(_horse, horses++, _nag, _nag.Way.Went, HorseStride, false, 0); Saddled(false); }
        if (cart)
        {
            var kind = Vehicle.Named("cart"); float pull = kind.Pull;
            if (byHand) pull = 2.85f;      // by the shafts there is nothing before the cart but whoever pulls it
            else { var beast = horseCart ? _nag : _ox; Comes(beast, 2.7f); if (horseCart) Show(_horse, horses++, beast, beast.Way.Went, HorseStride, true, 0); else Show(_oxen, oxen++, beast, beast.Way.Went, OxStride, true, 0); }
            _cart ??= new Hauled(); _cart.Go(kind, last, lastFacing, pull); var on = _cart.OnGround; _cart.Draw(kind, (mesh, xf) => _yard.Put(mesh, on * xf)); Loaded(load, _cart.Body, (mesh, xf) => _yard.Put(mesh, on * xf)); last = _cart.Body.Origin; lastFacing = _cart.Facing;
        }
        else _cart = null;
        while (_herd.Count < led) { _herd.Add(new Drawing()); var on = _herd.Count > 2 ? _herd[^3].Way : new Trailing { At = last, Facing = lastFacing }; _herd[^1].Way.Set(on.At, on.Facing, 2.4f); }
        if (_herd.Count > led) _herd.RemoveRange(led, _herd.Count - led);
        for (int i = 0; i < led; i++)
        {
            var (at, turn) = i < 2 ? (last, lastFacing) : (_herd[i - 2].Way.At, _herd[i - 2].Way.Facing); float far = i < 2 && cart ? 3.4f : 2.5f; var side = i < 2 ? new Vector3(Mathf.Sin(turn), 0, Mathf.Cos(turn)) * (led == 1 ? 0 : i % 2 == 0 ? -0.65f : 0.65f) : Vector3.Zero;
            if (afresh) _herd[i].Way.Set(at + side, turn, far); else _herd[i].Way.Follow(at + side, far, true); Show(_cows, i, _herd[i], _herd[i].Way.Went, OxStride, false, i);
        }
        _horse.VisibleInstanceCount = horses; _oxen.VisibleInstanceCount = oxen; _cows.VisibleInstanceCount = led; _yard.Upload();

        // A saddle with its stirrups on a horse that is ridden or led, and the reins up to the hands of whoever sits on it.
        void Saddled(bool sat) { var on = new Transform3D(new Basis(Vector3.Up, _nag.Way.Facing + Mathf.Pi / 2), Rise.Up(_nag.Way.At)); _yard.Put(Harness("saddle"), on); if (sat) _yard.Put(Harness("reins"), on); if (!bare) foreach (var (bag, at) in Saddlebags) _yard.Put(Harness(bag), on * at); }
        void Comes(Drawing beast, float far) { if (afresh || beast.Way.At.DistanceTo(last) > far + 12) beast.Way.Set(last, lastFacing, far); else beast.Way.Follow(last, far, true); last = beast.Way.At; lastFacing = beast.Way.Facing; }
        void Show(MultiMesh into, int i, Drawing beast, float went, float stride, bool hauls, int coat)
        {
            if (into.InstanceCount <= i) into.InstanceCount = i + 8; var move = beast.Step(delta, went, _moves, stride, hauls);
            into.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, beast.Way.Facing), beast.Way.At)); into.SetInstanceColor(i, Colors.White * (0.86f + 0.05f * (coat % 4))); into.SetInstanceCustomData(i, new Color(move.X, move.Y, move.Z, move.W));
        }
    }
    public void Heap((Vector3 At, int Grain, int Logs)? what)
    {
        _heap.Visible = what is { } w0 && w0.Grain + w0.Logs > 0; if (what is not { } w || !_heap.Visible) return; _heap.Position = w.At; var now = (Math.Min(24, (w.Grain + 11) / 12), Math.Min(18, (w.Logs + 1) / 2)); if (now == _heaped) return; _heaped = now; var b = new MeshBuilder();
        // Sheaves stand in twos and threes, logs lie crosswise.
        for (int i = 0; i < now.Item1; i++) { uint h = Pal.Hash((uint)i + 77); b.Box(new Vector3(i % 6 * 0.62f + 0.2f * Pal.Unit(h), 0, i / 6 * 0.7f + 0.2f * Pal.Unit(h >> 9)), new Vector3(0.36f, 0.85f + 0.2f * Pal.Unit(h >> 17), 0.36f), new Color(0.62f, 0.5f, 0.22f).Darkened(0.2f * Pal.Unit(h >> 3)), 0.6f); }
        for (int i = 0; i < now.Item2; i++) b.Box(new Vector3(-1.6f, i / 6 * 0.26f, i % 6 * 0.27f), new Vector3(2.2f, 0.24f, 0.24f), Pal.Timber.Darkened(0.15f * Pal.Unit(Pal.Hash((uint)i))));
        _heap.Mesh = b.Build();
    }
}
