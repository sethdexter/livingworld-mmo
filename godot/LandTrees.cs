using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
namespace LivingWorld.View;

/// <summary>One tree as it is drawn: which cell of the land it stands in, which of the trees there it is, where its foot is and how large it is.</summary>
public readonly record struct StandingTree(int Cell, int K, Vector3 At, float Size, float Turn, bool Pine);

// The land says how much wood stands in a cell; where each tree of it stands is only drawn. For somebody with an axe the tree in front of
// them has to be one tree, that can be walked up to, falls, and is gone.
public partial class Land
{
    /// <summary>Trees seen brought down since the land was opened, by cell, and how much wood was drawn there then: until that changes, the wood of the fallen is still counted in it.</summary>
    readonly Dictionary<int, List<(int K, int Then)>> _felled = new();
    /// <summary>Cells that others had cleared before that was drawn: how much was drawn. They are bare until that changes.</summary>
    readonly Dictionary<int, int> _spent = new();
    public void Spent(int cell) { _spent[cell] = _trees[cell]; _treesStale = true; }
    int WoodOf(int c) => _spent.TryGetValue(c, out int then) && then == _trees[c] ? 0 : _trees[c];

    /// <summary>Every tree that stands in a cell, each with its own wood out of what the land has there: so there is none that cannot be felled.</summary>
    IEnumerable<StandingTree> Standing(int x, int y)
    {
        int c = y * LivingWorld.Sim.Land.Side + x, wood = WoodOf(c), left = wood; uint h = Mix(x, y); var felled = _felled.GetValueOrDefault(c);
        for (int k = 0; LivingWorld.Sim.Land.LogsIn(left) > 0; k++)
        {
            var (px, py, size, turn, pine, _) = OneTree(x, y, c, k, true, 1, ref h); int takes = LivingWorld.Sim.Land.WoodFor(Realm.LogsOf(size)), f = felled?.FindIndex(t => t.K == k) ?? -1;
            if (f >= 0) { if (felled![f].Then == wood) left -= takes; continue; } if (takes > left) continue; left -= takes;
            if (!Rise.Taken(px, -py) && !(_map.Island && Rise.Steepness(px, -py) > 0.8f)) yield return new(c, k, new Vector3(px, 0, -py), size, turn, pine);
        }
    }
    readonly List<(StandingTree Tree, Node3D Pivot, ShaderMaterial Look, Vector3 Over, double Age, bool Down)> _falling = new();
    readonly Queue<Node3D> _stumps = new();
    ArrayMesh? _stump;
    /// <summary>Smaller than this it is undergrowth, drawn simply.</summary>
    const float Sapling = 0.9f;
    /// <summary>How long a tree takes to come down, and how long it then lies before it is only logs, in seconds.</summary>
    const float FallSeconds = 1.7f, LiesSeconds = 5;
    /// <summary>A tree has struck the ground: where, and how large it was.</summary>
    public Action<Vector3, float>? Landed;

    /// <summary>The next tree of a cell, from the cell's own numbers: always the same one for the same place in the row.</summary>
    (float X, float Y, float Size, float Turn, bool Pine, bool Small) OneTree(int x, int y, int c, int k, bool thick, float larger, ref uint h)
    {
        const int cell = LivingWorld.Sim.Land.Cell; const float corner = LivingWorld.Sim.Land.Corner; h = Pal.Hash(h + 977u * (uint)(k + 1)); bool small = thick && k % 3 == 2;
        return (corner + (x + Pal.Unit(h)) * cell, corner + (y + Pal.Unit(h >> 9)) * cell, (small ? 0.35f + 0.35f * Pal.Unit(h >> 17) : 1.0f + 1.0f * Pal.Unit(h >> 17)) * larger, Pal.Unit(h >> 4) * Mathf.Tau, Pal.Unit(h >> 13) < (_map.Island ? Mathf.Lerp(0.06f, 0.9f, Mathf.SmoothStep(120, 185, _map.Cold[c])) : _map.Height[c] > 0.5f ? 0.8f : 0.25f), small);
    }

    /// <summary>The nearest tree that stands within reach of somebody's feet, and before them if it is said which way they face, or null.</summary>
    public StandingTree? TreeNear(Vector3 feet, float reach, float? facing = null)
    {
        if (_trees.Length == 0) return null; const int side = LivingWorld.Sim.Land.Side, cell = LivingWorld.Sim.Land.Cell; const float corner = LivingWorld.Sim.Land.Corner;
        int cx = (int)((feet.X - corner) / cell), cy = (int)((-feet.Z - corner) / cell); StandingTree? best = null; float least = reach;
        for (int y = Math.Max(0, cy - 1); y <= Math.Min(side - 1, cy + 1); y++) for (int x = Math.Max(0, cx - 1); x <= Math.Min(side - 1, cx + 1); x++)
            foreach (var tree in Standing(x, y))
            {
                float dx = tree.At.X - feet.X, dz = tree.At.Z - feet.Z, far = new Vector2(dx, dz).Length();
                if (far < least && (facing is not { } f || dx * Mathf.Cos(f) - dz * Mathf.Sin(f) >= far * 0.36f)) { least = far; best = tree; }
            }
        return best;
    }

    /// <summary>Brings a tree down, away from somewhere, and leaves a stump.</summary>
    public void Topple(StandingTree tree, Vector3 from)
    {
        if (!_felled.TryGetValue(tree.Cell, out var gone)) _felled[tree.Cell] = gone = new(); if (gone.Exists(t => t.K == tree.K)) return; gone.Add((tree.K, WoodOf(tree.Cell))); _treesStale = true;
        var away = tree.At - from; away.Y = 0; if (away.LengthSquared() < 0.01f) away = Vector3.Right; away = away.Normalized();
        // A copy of the wood's own look, because the crown of a tree that falls is seen, however near the walker stands.
        var look = (ShaderMaterial)_solid.Duplicate(); var pivot = new Node3D { Position = tree.At + new Vector3(0, 0.35f, 0) }; AddChild(pivot);
        pivot.AddChild(new MeshInstance3D { Mesh = (tree.Size < Sapling ? tree.Pine ? _farPines : _farOaks : tree.Pine ? _pines : _oaks).Mesh, MaterialOverride = look, Transform = new Transform3D(new Basis(Vector3.Up, tree.Turn).Scaled(Vector3.One * tree.Size), Vector3.Zero) });
        _falling.Add((tree, pivot, look, Vector3.Up.Cross(away), 0, false));
        if (_stump == null) { var b = new MeshBuilder(); b.Lathe(Vector3.Zero, 7, Pal.Bark, (0.4f, 0), (0.31f, 0.36f)); b.Lathe(new Vector3(0, 0.36f, 0), 7, new Color(0.62f, 0.47f, 0.29f), (0.31f, 0), (0, 0.03f)); _stump = b.Build(); }
        var stump = new MeshInstance3D { Mesh = _stump, MaterialOverride = _solid, Position = tree.At, Scale = Vector3.One * tree.Size }; AddChild(stump); _stumps.Enqueue(stump); if (_stumps.Count > 80) _stumps.Dequeue().QueueFree();
    }

    /// <summary>Carries falling trees on. Call every frame.</summary>
    public void Fall(float delta)
    {
        for (int i = _falling.Count - 1; i >= 0; i--)
        {
            var f = _falling[i]; f.Age += delta; float part = Mathf.Clamp((float)f.Age / FallSeconds, 0, 1), tilt = Mathf.Pow(part, 2.6f);
            // It gives a little when it strikes, and lies on its branches.
            float bounce = f.Age > FallSeconds ? 0.05f * Mathf.Exp(-(float)(f.Age - FallSeconds) * 6) * Mathf.Sin((float)(f.Age - FallSeconds) * 16) : 0;
            f.Pivot.Basis = new Basis(f.Over, tilt * 1.46f - Mathf.Abs(bounce)); float leaf = Mathf.Clamp((float)f.Age * 2.5f, 0, 1); f.Look.SetShaderParameter("clearing", leaf >= 1 ? Vector4.Zero : new Vector4(f.Tree.At.X, f.Tree.At.Z, 0.01f - leaf, 1.01f - leaf));
            if (!f.Down && part >= 1) { f.Down = true; Landed?.Invoke(f.Tree.At + Vector3.Up.Cross(f.Over) * -4 * f.Tree.Size, f.Tree.Size); }
            if (f.Age > FallSeconds + LiesSeconds) { f.Pivot.QueueFree(); _falling.RemoveAt(i); } else _falling[i] = f;
        }
    }
}
