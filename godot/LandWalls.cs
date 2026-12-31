using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
namespace LivingWorld.View;

// Bridges, and the palisades of villages: stakes with their bark on, sharpened, with rails lashed along the inside, and a roofed gateway where each road goes through. The models are out of godot/woods.
public partial class Land
{
    Node3D _wall = null!, _bridges = null!;
    /// <summary>How far off a stake is still drawn whole, and the length of a stretch that is drawn or left out together.</summary>
    const float StakesWhole = 130, Stretch = 60;

    /// <summary>Stone walls, their towers and keeps, block by block: each course is laid before the next is begun. Built on flat ground: the shader lifts it.</summary>
    void Masonry()
    {
        const float Course = 0.45f;
        var cells = new Dictionary<(int X, int Z), MeshBuilder>();
        MeshBuilder At(Vector3 foot, Basis turn)
        {
            var key = (Mathf.FloorToInt(foot.X / Stretch), Mathf.FloorToInt(foot.Z / Stretch));
            if (!cells.TryGetValue(key, out var b)) cells[key] = b = new();
            b.Xf = new Transform3D(turn, foot);
            return b;
        }
        Color Shade(int n) => Pal.Stone.Mul(0.82f + 0.36f * Pal.Unit(Mix(n, 3)));
        void Tower(Vector3 foot, float high, int n)
        {
            var b = At(foot, Basis.Identity);
            for (int c = 0; c * Course < high; c++) b.Lathe(new Vector3(0, c * Course, 0), 8, Shade(n + c), (1.5f, 0), (1.5f, Course));
            b.Lathe(new Vector3(0, high, 0), 8, Pal.Slate, (1.8f, 0), (0, 2.2f));
        }
        for (int r = 0; r < _wallShown.Length; r++)
        {
            var run = _wallShown[r]; if (run.Kind == 0) continue; float length = (float)Map.Distance(run.A, run.B); if (length < 0.05f) continue;
            Vector3 from = Main.V(run.A, 0), along = Main.V(run.B, 0) - from; var turn = new Basis(Vector3.Up, Mathf.Atan2(-along.Z, along.X));
            int courses = run.Kind == 2 ? 20 : 8, blocks = Mathf.Max(1, Mathf.RoundToInt(length / 1.5f)), laid = Mathf.CeilToInt(courses * blocks * run.Raised);
            for (int k = 0; k < laid; k++)
            {
                int c = k / blocks, i = k % blocks;
                var b = At(from + along * ((i + 0.5f) / blocks), turn);
                b.Box(new Vector3(0, c * Course, 0), new Vector3(length / blocks * 0.97f, Course * 0.95f, 0.9f), Shade(r * 997 + k));
            }
            if (run.Raised < 1) continue;
            for (int i = 0; i < blocks; i += 2) At(from + along * ((i + 0.5f) / blocks), turn).Box(new Vector3(0, courses * Course, 0), new Vector3(length / blocks, 0.6f, 0.9f), Shade(r + i));
            if (run.Kind == 2 || r % 4 == 0) Tower(from, courses * Course + 1.6f, r * 31);
        }
        // A tower each side of a stone gate, once its wall is begun.
        foreach (var gate in _gatesShown) if (gate.Stone)
        {
            var side = new Vector3(-Mathf.Sin((float)gate.Facing), 0, -Mathf.Cos((float)gate.Facing)) * ((float)Rampart.Wide / 2 + 1);
            Tower(Main.V(gate.At, 0) + side, 5.2f, 1); Tower(Main.V(gate.At, 0) - side, 5.2f, 2);
        }
        foreach (var stone in cells.Values)
            _wall.AddChild(new MeshInstance3D { Mesh = stone.Build(), MaterialOverride = _solid, ExtraCullMargin = Rise.Most });
    }

    void Palisades()
    {
        foreach (var old in _wall.GetChildren()) old.QueueFree();
        if (_wallShown.Length + _gatesShown.Length == 0) return;
        Masonry();
        var all = new Dictionary<(int X, int Z, string Of), List<Transform3D>>();
        void Put(string of, Vector3 near, Transform3D at) => Land.Put(all, of, near, at);
        for (int r = 0; r < _wallShown.Length; r++)
        {
            var run = _wallShown[r]; float length = (float)Map.Distance(run.A, run.B); if (length < 0.05f || run.Kind != 0) continue;
            float way = (float)Math.Atan2(run.B.Y - run.A.Y, run.B.X - run.A.X); Vector3 from = Main.V(run.A, 0), along = Main.V(run.B, 0) - from;
            // Staked out, it is a peg at each end; as it is raised the stakes come up out of the ground, points first, each a little out of true.
            bool staked = run.Raised < 0.08f; int stakes = staked ? 1 : Math.Max(2, Mathf.RoundToInt(length / 0.50f)); float sunk = staked ? 0 : (1 - run.Raised) * 3.1f;
            for (int k = 0; k < stakes; k++)
            {
                uint h = Mix(r * 31 + k, 7); float a = Pal.Unit(h), b = Pal.Unit(h >> 8), c = Pal.Unit(h >> 16); var foot = from + along * (staked ? 0 : (k + 0.5f) / stakes);
                var basis = new Basis(Vector3.Up, way) * new Basis(Vector3.Back, (a - 0.5f) * 0.09f) * new Basis(Vector3.Right, (b - 0.5f) * 0.07f) * new Basis(Vector3.Up, c * Mathf.Tau);
                basis = basis.Scaled(staked ? new Vector3(0.3f, 0.2f, 0.3f) : new Vector3(1, 0.93f + 0.16f * b, 1)); var at = new Transform3D(basis, Rise.Up(foot) + new Vector3(0, -sunk, 0));
                Put("stake_" + (1 + (int)(h % 3)), foot, at); if (!staked) Put("stake_far", foot, at);
            }
            if (run.Raised <= 0.9f) continue;
            int rails = Math.Max(1, Mathf.RoundToInt(length / 2)); var inward = new Basis(Vector3.Up, way) * new Vector3(0, 0, -0.33f);
            foreach (float high in new[] { 0.95f, 2.25f }) for (int k = 0; k < rails; k++)
            {
                // Each rail goes from the height of the ground at one end of it to that at the other.
                Vector3 p = Rise.Up(from + along * ((float)k / rails)), q = Rise.Up(from + along * ((k + 1f) / rails)), d = (q - p) / 2; float off = (Pal.Unit(Mix(r * 17 + k, 11)) - 0.5f) * 0.10f;
                Put("rail", p, new Transform3D(new Basis(d, Vector3.Up, new Basis(Vector3.Up, way) * Vector3.Back), (p + q) / 2 + inward + new Vector3(0, high + off, 0)));
            }
        }
        foreach (var gate in _gatesShown) { if (gate.Stone) continue; var at = Main.V(gate.At, 0); Put("gateway", at, new Transform3D(new Basis(Vector3.Up, (float)gate.Facing), Rise.Up(at))); }
        Stand(_wall, all);
    }

    static void Put(Dictionary<(int X, int Z, string Of), List<Transform3D>> all, string of, Vector3 near, Transform3D at)
    {
        var key = (Mathf.FloorToInt(near.X / Stretch), Mathf.FloorToInt(near.Z / Stretch), of); if (!all.TryGetValue(key, out var list)) all[key] = list = new(); list.Add(at);
    }

    void Stand(Node3D under, Dictionary<(int X, int Z, string Of), List<Transform3D>> all)
    {
        foreach (var ((_, _, of), list) in all)
        {
            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Woods.Of(of), InstanceCount = list.Count }; for (int i = 0; i < list.Count; i++) many.SetInstanceTransform(i, list[i]);
            var node = new MultiMeshInstance3D { Multimesh = many, MaterialOverride = _growthLooks[0] };
            if (of == "stake_far") { node.VisibilityRangeBegin = StakesWhole; node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; } else if (of.StartsWith("stake") || of == "rail") node.VisibilityRangeEnd = StakesWhole;
            under.AddChild(node);
        }
    }

    /// <summary>Bridges: planks on logs, a railing to either side, piles down into the bed. The planks lie where people walk.</summary>
    void Bridges()
    {
        foreach (var old in _bridges.GetChildren()) old.QueueFree();
        var all = new Dictionary<(int X, int Z, string Of), List<Transform3D>>();
        foreach (var over in _crossingsShown)
        {
            // Drawn a step on to either bank, the length for which the ground is levelled.
            Vector3 a = Main.V(over.A, 0), b = Main.V(over.B, 0), flat = b - a; float length = flat.Length(); if (length < 1) continue; flat /= length; var (from, to) = Rise.Banks(over);
            a += -flat + new Vector3(0, from + 0.03f, 0); b += flat + new Vector3(0, to + 0.03f, 0); length = a.DistanceTo(b); var way = (b - a) / length; var side = way.Cross(Vector3.Up).Normalized(); var up = side.Cross(way);
            int parts = Math.Max(2, Mathf.RoundToInt(length / 2)); float each = length / parts; var along = new Basis(way, up, side); var back = new Basis(-way, up, -side); var upright = new Basis(flat, Vector3.Up, side);
            for (int k = 0; k < parts; k++)
            {
                var at = a + way * (k + 0.5f) * each; var stretch = new Vector3(each / 2, 1, 1); bool turned = (Mix(k, 5) & 1) == 0;
                Put(all, "bridge_deck", at, new Transform3D((turned ? back : along) * Basis.FromScale(stretch), at));
                Put(all, "bridge_rail", at, new Transform3D(along * Basis.FromScale(stretch), at - side * 1.72f)); Put(all, "bridge_rail", at, new Transform3D(back * Basis.FromScale(stretch), at + side * 1.72f));
                if (k % 2 == 1 && k < parts - 1) { var foot = a + way * (k + 1) * each; Put(all, "bridge_piles", foot, new Transform3D(upright, foot)); }
            }
            Put(all, "bridge_end", a, new Transform3D(upright, a)); Put(all, "bridge_end", b, new Transform3D(upright.Rotated(Vector3.Up, Mathf.Pi), b));
        }
        Stand(_bridges, all);
    }
}
