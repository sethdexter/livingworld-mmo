using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;
namespace LivingWorld.View;

/// <summary>A cart, wagon or coach as the art thread made it (kit/vehicles.json): its body, the front carriage that steers, and its wheels.</summary>
public sealed class Vehicle
{
    public readonly record struct Wheel(Mesh Mesh, Vector3 At, float Radius, bool Front, bool Turned);
    public Mesh Body = null!; public Mesh? Front;
    /// <summary>Along the vehicle's own length, forwards from its middle: the pin the front carriage turns on, and the hind axle.</summary>
    public float King, Rear;
    /// <summary>How far before the first axle the middle of whatever draws it goes.</summary>
    public float Pull;
    public Vector3 Driver; public Vector3[] Benches = Array.Empty<Vector3>(); public Wheel[] Wheels = Array.Empty<Wheel>();

    static Dictionary<string, Vehicle>? _all;
    public static Vehicle Named(string name) => (_all ??= Read())[name];

    static Dictionary<string, Vehicle> Read()
    {
        var meshes = new Dictionary<string, Mesh>(); var all = new Dictionary<string, Vehicle>();
        Mesh Get(string file)
        {
            if (meshes.TryGetValue(file, out var mesh)) return mesh;
            var root = GD.Load<PackedScene>($"res://kit/{file}.gltf").Instantiate(); var found = new List<(MeshInstance3D Node, Transform3D Xf)>(); Kit.Shape.Meshes(root, Transform3D.Identity, found);
            mesh = found[0].Node.Mesh; root.Free(); return meshes[file] = mesh;
        }
        static Vector3 V(JsonElement a) => new(a[0].GetSingle(), a[1].GetSingle(), a[2].GetSingle());
        using var json = JsonDocument.Parse(FileAccess.GetFileAsString("res://kit/vehicles.json"));
        foreach (var p in json.RootElement.EnumerateObject())
        {
            var e = p.Value; var wheels = new List<Wheel>(); foreach (var w in e.GetProperty("wheels").EnumerateArray()) wheels.Add(new(Get(w.GetProperty("file").GetString()!), V(w.GetProperty("at")), w.GetProperty("radius").GetSingle(), w.GetProperty("front").GetBoolean(), w.GetProperty("turned").GetBoolean()));
            var v = all[p.Name] = new Vehicle { Body = Get(e.GetProperty("body").GetString()!), King = e.GetProperty("king").GetSingle(), Rear = e.GetProperty("rear").GetSingle(), Pull = e.GetProperty("pull").GetSingle(), Wheels = wheels.ToArray() };
            if (e.GetProperty("front").GetString() is { } front) v.Front = Get(front); foreach (var s in e.GetProperty("seats").EnumerateArray()) if (s.GetProperty("use").GetString() == "driver") v.Driver = V(s.GetProperty("at")); else v.Benches = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Append(v.Benches, V(s.GetProperty("at"))));
        }
        return all;
    }
}

/// <summary>Somebody or something that comes along behind: it goes straight for whatever leads it and keeps its distance, so it cuts corners a little and never snaps round.</summary>
public struct Trailing
{
    public Vector3 At; public float Facing;
    /// <summary>How far it went in the last step, forwards, and all in all.</summary>
    public float Went, Gone;
    public static Vector3 Way(float facing) => new(Mathf.Cos(facing), 0, -Mathf.Sin(facing));
    public void Set(Vector3 lead, float facing, float far) { Facing = facing; At = lead - Way(facing) * far; Went = 0; }
    /// <param name="slack">True on a rope, which pulls and never pushes; false between shafts.</param>
    public void Follow(Vector3 lead, float far, bool slack = false)
    {
        var to = lead - At; to.Y = 0; float off = to.Length(); if (off < 0.01f) return; var was = At;
        if (!slack || off > far) { At = lead - to / off * far; Facing = Mathf.Atan2(-to.Z, to.X); }
        At.Y = lead.Y; Went = (At - was).Dot(Way(Facing)); Gone += Went;
    }
}

/// <summary>One vehicle on the move, drawn behind whatever pulls it.</summary>
public sealed class Hauled
{
    Trailing _front, _rear; bool _set; public float Went => _front.Went; public ulong Seen; public float Facing => _rear.Facing;
    public Transform3D Body { get; private set; }
    /// <summary>Sets what is reckoned on the flat down on the drawn hills, leaning with the ground from end to end. Vehicles keep the art's own materials, which know nothing of the hills.</summary>
    public Transform3D OnGround { get; private set; } = Transform3D.Identity;

    public void Go(Vehicle v, Vector3 puller, float facing, float pull)
    {
        float apart = v.King - v.Rear;
        if (!_set || puller.DistanceTo(_front.At) > pull + 12) { _set = true; _front.Set(puller, facing, pull); _rear.Set(_front.At, facing, apart); }
        _front.Follow(puller, pull); if (v.Front == null) _rear = _front; else _rear.Follow(_front.At, apart);
        // A little sway, by how far it has gone and not by the clock, so that it stands still when it stands.
        float gone = _rear.Gone, roll = 0.011f * Mathf.Sin(gone * 1.9f) + 0.007f * Mathf.Sin(gone * 4.3f), pitch = 0.008f * Mathf.Sin(gone * 2.7f + 1);
        var turn = new Basis(Vector3.Up, _rear.Facing + Mathf.Pi / 2); Body = new Transform3D(turn * new Basis(Vector3.Back, roll) * new Basis(Vector3.Right, pitch), _rear.At - Trailing.Way(_rear.Facing) * v.Rear);
        var way = Trailing.Way(_rear.Facing); float fore = Rise.At(Body.Origin + way), hind = Rise.At(Body.Origin - way); var lean = way * (fore - hind) / 2;
        OnGround = new Transform3D(new Vector3(1, lean.X, 0), Vector3.Up, new Vector3(0, lean.Z, 1), new Vector3(0, (fore + hind) / 2 - lean.Dot(Body.Origin), 0));
    }

    public void Draw(Vehicle v, Action<Mesh, Transform3D> put)
    {
        put(v.Body, Body); var fore = new Transform3D(new Basis(Vector3.Up, _front.Facing + Mathf.Pi / 2), _front.At); if (v.Front != null) put(v.Front, fore);
        var hind = new Transform3D(new Basis(Vector3.Up, _rear.Facing + Mathf.Pi / 2), _rear.At - Trailing.Way(_rear.Facing) * v.Rear);
        foreach (var w in v.Wheels)
        {
            float gone = w.Front ? _front.Gone : _rear.Gone; var spin = new Basis(Vector3.Right, gone / w.Radius); if (w.Turned) spin *= new Basis(Vector3.Up, Mathf.Pi);
            put(w.Mesh, (w.Front ? fore : hind) * new Transform3D(spin, w.At));
        }
    }
}

/// <summary>Draws any number of vehicles: every part of the same make in one batch.</summary>
public sealed class Yard
{
    sealed class Batch { public MultiMesh Many = null!; public MultiMeshInstance3D Node = null!; public readonly List<Transform3D> At = new(); }
    readonly Node _parent; readonly Dictionary<Mesh, Batch> _parts = new();
    public Yard(Node parent) => _parent = parent;

    public void Put(Mesh mesh, Transform3D at)
    {
        if (!_parts.TryGetValue(mesh, out var b))
        {
            var everywhere = new Aabb(new Vector3(-40000, -50, -40000), new Vector3(80000, 300, 80000));
            _parts[mesh] = b = new Batch { Many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, CustomAabb = everywhere } }; _parent.AddChild(b.Node = new MultiMeshInstance3D { Multimesh = b.Many, CustomAabb = everywhere });
        }
        b.At.Add(at);
    }
    public void Upload()
    {
        foreach (var b in _parts.Values)
        {
            b.Node.Visible = b.At.Count > 0; if (b.At.Count == 0) continue; if (b.Many.InstanceCount < b.At.Count) b.Many.InstanceCount = b.At.Count; b.Many.VisibleInstanceCount = b.At.Count;
            for (int i = 0; i < b.At.Count; i++) b.Many.SetInstanceTransform(i, b.At[i]); b.At.Clear();
        }
    }
}
