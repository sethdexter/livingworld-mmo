using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

/// <summary>
/// The trees and rocks a settler can work. The scenery plants them by the ten thousand, a batch to each half-kilometre
/// square; this remembers each one, so that a single tree can be felled and a single rock quarried without anything
/// else being redrawn. How much they give and when they come back is decided in the simulation library.
/// </summary>
public partial class Gather : Node3D
{
    public enum Kind { Oak, Pine, Rock }

    /// <summary>One tree or rock.</summary>
    public sealed class Standing
    {
        public int Id;
        public Kind Kind;
        public Transform3D Xf;
        public Color Tint;
        /// <summary>How big it has grown: about 1 to 2.4 for a tree, 1 to 11 for a rock.</summary>
        public float Size;
        public MultiMesh Mm = null!;
        public int Index;
        /// <summary>True once a tree is felled or a rock worked out, until it comes back.</summary>
        public bool Down;
        /// <summary>For a rock: how much of it is left, from 1 down to about a half.</summary>
        public float Left = 1;

        public Vector3 At => Xf.Origin;
        public bool IsTree => Kind != Kind.Rock;
        /// <summary>How far its trunk or its flank is from its middle, at the height of someone walking by.</summary>
        public float Girth => Kind switch { Kind.Oak => 0.42f * Size, Kind.Pine => 0.3f * Size, _ => 0.82f * Size * Left };
        public string Name => Kind switch { Kind.Oak => "oak", Kind.Pine => "pine", _ => Size > 4 ? "crag" : "rock" };
    }

    public readonly Wilds Wilds = new();
    readonly List<Standing> _all = new();
    readonly Dictionary<(int, int), List<Standing>> _cells = new();
    const float CellSize = 16;

    readonly Dictionary<Kind, (Mesh Mesh, Material Material)> _looks = new();
    Mesh? _stumpMesh;
    MultiMesh _stumps = null!;
    readonly List<Standing> _stumpOf = new();

    sealed class Falling { public Standing Tree = null!; public MultiMeshInstance3D Node = null!; public Vector3 Axis; public float Time; }
    readonly List<Falling> _falling = new();

    const int Trunks = 12;
    readonly StaticBody3D[] _trunks = new StaticBody3D[Trunks];
    readonly CylinderShape3D[] _trunkShapes = new CylinderShape3D[Trunks];
    readonly List<Standing> _near = new();
    Vector3 _solidAt = new(float.MaxValue, 0, 0);
    bool _solidStale;

    public int Count => _all.Count;
    public int Down { get; private set; }

    public override void _Ready()
    {
        _stumps = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true };
        for (int i = 0; i < Trunks; i++)
        {
            _trunkShapes[i] = new CylinderShape3D { Radius = 0.5f, Height = 2 };
            _trunks[i] = new StaticBody3D { CollisionLayer = Kit.WallLayer, CollisionMask = 0, Position = new Vector3(0, -100, 0) };
            _trunks[i].AddChild(new CollisionShape3D { Shape = _trunkShapes[i] });
            AddChild(_trunks[i]);
        }
    }

    // ---- told by the scenery as it plants ----

    public void SetLook(Kind kind, Mesh mesh, Material material) => _looks[kind] = (mesh, material);

    public void SetStump(Mesh mesh, Material material)
    {
        _stumpMesh = mesh;
        _stumps.Mesh = mesh;
        AddChild(new MultiMeshInstance3D { Multimesh = _stumps, MaterialOverride = material, ExtraCullMargin = 2 });
    }

    public void Add(Kind kind, Transform3D xf, Color tint, MultiMesh mm, int index)
    {
        var s = new Standing { Id = _all.Count, Kind = kind, Xf = xf, Tint = tint, Size = xf.Basis.Scale.X, Mm = mm, Index = index };
        _all.Add(s);
        var cell = CellOf(xf.Origin);
        if (!_cells.TryGetValue(cell, out var list)) _cells[cell] = list = new List<Standing>();
        list.Add(s);
    }

    static (int, int) CellOf(Vector3 at) => (Mathf.FloorToInt(at.X / CellSize), Mathf.FloorToInt(at.Z / CellSize));

    // ---- finding ----

    /// <summary>The tree or rock nearest to a spot that can still be worked, if its trunk or flank is within reach.</summary>
    public Standing? Nearest(Vector3 at, float reach)
    {
        Standing? best = null;
        float nearest = reach;
        var (cx, cz) = CellOf(at);
        for (int x = cx - 1; x <= cx + 1; x++)
            for (int z = cz - 1; z <= cz + 1; z++)
            {
                if (!_cells.TryGetValue((x, z), out var list)) continue;
                foreach (var s in list)
                {
                    if (s.Down) continue;
                    float dx = s.At.X - at.X, dz = s.At.Z - at.Z, gap = Mathf.Sqrt(dx * dx + dz * dz) - s.Girth;
                    if (gap < nearest) { nearest = gap; best = s; }
                }
            }
        return best;
    }

    /// <summary>The first tree or rock of a kind found within a distance of a spot, nearest first: for the self-test and the screenshots.</summary>
    public Standing? Find(Vector3 at, float within, bool tree)
    {
        Standing? best = null;
        float nearest = within * within;
        int span = Mathf.CeilToInt(within / CellSize);
        var (cx, cz) = CellOf(at);
        for (int x = cx - span; x <= cx + span; x++)
            for (int z = cz - span; z <= cz + span; z++)
            {
                if (!_cells.TryGetValue((x, z), out var list)) continue;
                foreach (var s in list)
                {
                    if (s.Down || s.IsTree != tree) continue;
                    float d = new Vector2(s.At.X - at.X, s.At.Z - at.Z).LengthSquared();
                    if (d < nearest) { nearest = d; best = s; }
                }
            }
        return best;
    }

    // ---- working ----

    /// <summary>Brings a tree down, away from whoever felled it, and leaves its stump. Returns the logs in it.</summary>
    public int Fell(Standing tree, Vector3 feller, int day)
    {
        if (tree.Down || !tree.IsTree) return 0;
        tree.Down = true; Down++;
        Wilds.Fell(tree.Id, day);
        tree.Mm.SetInstanceTransform(tree.Index, Hidden(tree.Xf));
        _stumpOf.Add(tree);
        DrawStumps();
        _solidStale = true;
        if (_looks.TryGetValue(tree.Kind, out var look))
        {
            var one = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = look.Mesh, InstanceCount = 1 };
            one.SetInstanceTransform(0, Transform3D.Identity);
            one.SetInstanceColor(0, tree.Tint);
            var node = new MultiMeshInstance3D { Multimesh = one, MaterialOverride = look.Material, Transform = tree.Xf, ExtraCullMargin = 12 };
            AddChild(node);
            var away = new Vector3(tree.At.X - feller.X, 0, tree.At.Z - feller.Z);
            away = away.LengthSquared() < 0.01f ? Vector3.Right : away.Normalized();
            _falling.Add(new Falling { Tree = tree, Node = node, Axis = Vector3.Up.Cross(away).Normalized() });
        }
        return Labour.LogsIn(tree.Size);
    }

    /// <summary>Takes one load from a rock, which shrinks as it is worked. Returns the stone in the load and whether there was ore in it.</summary>
    public (int Stone, bool Ore) Quarry(Standing rock, int day)
    {
        if (rock.Down || rock.IsTree) return (0, false);
        int holds = Labour.LoadsIn(rock.Size), load = Wilds.LoadsTaken(rock.Id);
        if (!Wilds.TakeLoad(rock.Id, holds, day)) return (0, false);
        rock.Left = 1 - 0.5f * (load + 1) / holds;
        if (load + 1 >= holds) { rock.Down = true; Down++; }
        rock.Mm.SetInstanceTransform(rock.Index, rock.Xf.ScaledLocal(Vector3.One * rock.Left));
        if (rock.Down) rock.Mm.SetInstanceColor(rock.Index, new Color(rock.Tint.R * 0.62f, rock.Tint.G * 0.62f, rock.Tint.B * 0.62f));
        _solidStale = true;
        return (Labour.StonePerLoad, Labour.OreIn(rock.Id, load));
    }

    /// <summary>How many loads a rock still holds.</summary>
    public int LoadsLeft(Standing rock) => Math.Max(0, Labour.LoadsIn(rock.Size) - Wilds.LoadsTaken(rock.Id));

    /// <summary>Call when a new day dawns: trees that have had their time stand again, and rested rocks are whole.</summary>
    public void NewDay(int day)
    {
        var (trees, rocks) = Wilds.Restored(day);
        if (trees.Count + rocks.Count == 0) return;
        foreach (int id in trees.Concat(rocks))
        {
            var s = _all[id];
            // If days were skipped while it was still coming down, the falling copy goes: the tree stands again.
            for (int i = _falling.Count - 1; i >= 0; i--)
                if (_falling[i].Tree == s) { _falling[i].Node.QueueFree(); _falling.RemoveAt(i); }
            if (s.Down) Down--;
            s.Down = false; s.Left = 1;
            s.Mm.SetInstanceTransform(s.Index, s.Xf);
            s.Mm.SetInstanceColor(s.Index, s.Tint);
            _stumpOf.Remove(s);
        }
        DrawStumps();
        _solidStale = true;
    }

    static Transform3D Hidden(Transform3D xf) => new(Basis.Identity.Scaled(Vector3.One * 0.001f), xf.Origin + new Vector3(0, -60, 0));

    void DrawStumps()
    {
        if (_stumpMesh == null) return;
        if (_stumps.InstanceCount < _stumpOf.Count) _stumps.InstanceCount = Math.Max(16, _stumpOf.Count * 2);
        for (int i = 0; i < _stumpOf.Count; i++)
        {
            var tree = _stumpOf[i];
            float girth = Mathf.Min(tree.Size * (tree.Kind == Kind.Oak ? 0.5f : 0.36f), 0.75f);     // low enough to step over
            _stumps.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, tree.Id * 1.7f).Scaled(Vector3.One * girth), tree.At));
            _stumps.SetInstanceColor(i, Colors.White);
        }
        _stumps.VisibleInstanceCount = _stumpOf.Count;
    }

    // ---- every frame ----

    /// <summary>Lets felled trees fall, and keeps the trunks and rocks round a walker solid.</summary>
    /// <param name="feet">Where the player stands, or null when nobody walks the land.</param>
    public void Look(Vector3? feet, float delta)
    {
        for (int i = _falling.Count - 1; i >= 0; i--)
        {
            var f = _falling[i];
            f.Time += delta;
            const float FallTime = 1.3f, Rest = 0.7f, Sink = 1.0f;
            float t = Mathf.Min(1, f.Time / FallTime), angle = 1.5f * Mathf.Pow(t, 2.4f);     // slowly, then all at once
            float sunk = Mathf.Clamp((f.Time - FallTime - Rest) / Sink, 0, 1);
            f.Node.Transform = new Transform3D(new Basis(f.Axis, angle) * f.Tree.Xf.Basis, f.Tree.At + new Vector3(0, -1.6f * f.Tree.Size * sunk, 0));
            if (sunk >= 1) { f.Node.QueueFree(); _falling.RemoveAt(i); }
        }

        if (feet is not { } at)
        {
            if (_solidAt.X != float.MaxValue) { foreach (var body in _trunks) body.Position = new Vector3(0, -100, 0); _solidAt = new Vector3(float.MaxValue, 0, 0); }
            return;
        }
        if (!_solidStale && new Vector2(at.X - _solidAt.X, at.Z - _solidAt.Z).LengthSquared() < 1) return;
        _solidAt = at; _solidStale = false;
        _near.Clear();
        var (cx, cz) = CellOf(at);
        for (int x = cx - 1; x <= cx + 1; x++)
            for (int z = cz - 1; z <= cz + 1; z++)
                if (_cells.TryGetValue((x, z), out var list))
                    foreach (var s in list) if (!(s.Down && s.IsTree)) _near.Add(s);
        _near.Sort((a, b) => Gap(a).CompareTo(Gap(b)));
        for (int i = 0; i < Trunks; i++)
        {
            if (i >= _near.Count || Gap(_near[i]) > 14) { _trunks[i].Position = new Vector3(0, -100, 0); continue; }
            var s = _near[i];
            float height = s.IsTree ? 3 : Mathf.Max(0.9f, 0.55f * s.Size * s.Left);
            _trunkShapes[i].Radius = Mathf.Max(0.2f, s.Girth * (s.IsTree ? 1 : 0.9f));
            _trunkShapes[i].Height = height;
            _trunks[i].Position = s.At + new Vector3(0, height / 2, 0);
        }
        float Gap(Standing s) => new Vector2(s.At.X - at.X, s.At.Z - at.Z).Length() - s.Girth;
    }
}
