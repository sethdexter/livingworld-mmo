using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// What makes one part of the island look unlike another close by: boulders in the fells, reeds in the fen, gorse and long pale grass
// on the downs, bracken under pines, flowers in the lowland. It is only drawn: nothing stops at it and nobody can pick it.
public partial class Land
{
    const int GrowsWithin = 9;      // cells
    MultiMesh[] _growth = Array.Empty<MultiMesh>(); Vector3 _grownAt = new(1e9f, 0, 0); int _grownOn = -1;
    enum Grows { Boulder, Bush, Gorse, Reeds, Grass, Bracken, Flowers }

    readonly List<ShaderMaterial> _growthLooks = new();
    void Undergrowth()
    {
        MeshBuilder Blades(int count, float high, float lean, float wide, Color low, Color tip)
        {
            var b = new MeshBuilder(); for (int i = 0; i < count; i++) { uint h = Pal.Hash((uint)i * 31 + 9); float a = Mathf.Tau * (i + 0.6f * Pal.Unit(h)) / count, r = wide * Pal.Unit(h >> 9), up = high * (0.65f + 0.5f * Pal.Unit(h >> 17)); var foot = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); var side = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * 0.055f; b.Tri(foot - side, foot + side, foot + new Vector3(Mathf.Cos(a) * lean, up, Mathf.Sin(a) * lean), low.Lerp(tip, Pal.Unit(h >> 4))); }
            return b;
        }
        MeshBuilder Lump(Color col, params (float R, float Y)[] rings) { var b = new MeshBuilder(); b.Lathe(new Vector3(0, -0.15f, 0), 6, col, rings); return b; }
        var boulder = Lump(new Color(0.31f, 0.31f, 0.3f), (0.95f, 0), (0.85f, 0.55f), (0.45f, 0.95f), (0, 1.05f)); boulder.Lathe(new Vector3(0.9f, -0.1f, 0.35f), 5, new Color(0.27f, 0.27f, 0.265f), (0.5f, 0), (0.38f, 0.4f), (0, 0.55f));
        var gorse = Lump(new Color(0.17f, 0.24f, 0.1f), (0.7f, 0), (0.95f, 0.45f), (0.55f, 0.95f), (0, 1.1f)); for (int i = 0; i < 14; i++) { uint h = Pal.Hash((uint)i * 7 + 3); float a = Mathf.Tau * Pal.Unit(h), y = 0.35f + 0.5f * Pal.Unit(h >> 9), r = 0.95f - 0.45f * (y - 0.35f); gorse.Box(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), Vector3.One * 0.13f, new Color(0.75f, 0.6f, 0.12f)); }
        var flowers = Blades(9, 0.34f, 0.12f, 0.6f, new Color(0.2f, 0.32f, 0.12f), new Color(0.28f, 0.4f, 0.16f)); for (int i = 0; i < 7; i++) { uint h = Pal.Hash((uint)i * 13 + 1); flowers.Box(new Vector3((Pal.Unit(h) - 0.5f) * 1.2f, 0.26f + 0.12f * Pal.Unit(h >> 8), (Pal.Unit(h >> 16) - 0.5f) * 1.2f), Vector3.One * 0.075f, i % 3 == 0 ? new Color(0.72f, 0.66f, 0.3f) : new Color(0.72f, 0.7f, 0.68f)); }
        var all = new[]
        {
            boulder, Lump(new Color(0.15f, 0.23f, 0.1f), (0.6f, 0), (0.9f, 0.5f), (0.6f, 1.05f), (0, 1.3f)), gorse, Blades(16, 1.7f, 0.22f, 0.65f, new Color(0.3f, 0.33f, 0.15f), new Color(0.47f, 0.41f, 0.22f)),
            Blades(14, 0.6f, 0.3f, 0.5f, new Color(0.42f, 0.38f, 0.17f), new Color(0.56f, 0.48f, 0.25f)), Blades(12, 0.55f, 0.55f, 0.25f, new Color(0.2f, 0.27f, 0.1f), new Color(0.36f, 0.27f, 0.12f)), flowers,
        };
        // Each stands whole on its own spot, as the trees do, and is not bent over the slope.
        var look = (ShaderMaterial)_solid.Duplicate(); look.SetShaderParameter("rises", 0f); _growthLooks.Add(look);
        _growth = all.Select(b =>
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = b.Build() };
            AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = look, ExtraCullMargin = Rise.Most, CastShadow = b == boulder || b == gorse ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off }); return mm;
        }).ToArray();
    }

    /// <summary>Sets out what grows about the view, always the same on the same ground. Roads, houses and ploughland are left clear.</summary>
    void Scatter(Vector3 goal)
    {
        if (!_map.Island || goal.DistanceTo(_grownAt) < 50 && _grownOn == Rise.Version) return; _grownAt = goal; _grownOn = Rise.Version;
        const int side = LivingWorld.Sim.Land.Side, cell = LivingWorld.Sim.Land.Cell; const float corner = LivingWorld.Sim.Land.Corner;
        int cx = (int)((goal.X - corner) / cell), cy = (int)((-goal.Z - corner) / cell); var into = _growth.Select(_ => new List<float>()).ToArray();
        var tilled = _frame.Commons.Where(c => c.Edge.Length > 2 && Map.Distance(c.Edge[0], new Point(goal.X, -goal.Z)) < 900).Select(c => c.Edge).ToArray();
        for (int y = Math.Max(0, cy - GrowsWithin); y <= Math.Min(side - 1, cy + GrowsWithin); y++) for (int x = Math.Max(0, cx - GrowsWithin); x <= Math.Min(side - 1, cx + GrowsWithin); x++)
        {
            int c = y * side + x; var kind = _map.Kind[c]; if (kind is Terrain.Sea or Terrain.River) continue; uint h = Pal.Hash(Mix(x, y) + 4711u); var part = About(x, y, h);
            int count = kind switch { Terrain.Marsh => 12, Terrain.Brook => 5, Terrain.Forest => 5, _ => part switch { Biome.Downs => 11, Biome.Fen => 9, Biome.Fells => 5, _ => 6 } };
            for (int k = 0; k < count; k++)
            {
                h = Pal.Hash(h + 977u * (uint)(k + 1)); part = About(x, y, Pal.Hash(h)); float px = corner + (x + Pal.Unit(h)) * cell, py = corner + (y + Pal.Unit(h >> 9)) * cell, die = Pal.Unit(h >> 5);
                var what = kind switch
                {
                    Terrain.Rock => Grows.Boulder, Terrain.Marsh or Terrain.Brook => Grows.Reeds, Terrain.Forest => part == Biome.Pinewood ? Grows.Bracken : die < 0.4f ? Grows.Bush : Grows.Bracken,
                    _ => part switch
                    {
                        Biome.Fells => die < 0.6f ? Grows.Boulder : Grows.Grass, Biome.Pinewood => die < 0.12f ? Grows.Boulder : die < 0.7f ? Grows.Bracken : Grows.Grass, Biome.Downs => die < 0.16f ? Grows.Gorse : Grows.Grass,
                        Biome.Fen => die < 0.55f ? Grows.Reeds : die < 0.7f ? Grows.Bush : Grows.Flowers, _ => die < 0.14f ? Grows.Bush : Grows.Flowers,
                    },
                };
                if (Rise.Taken(px, -py) || Trodden(px, py) > 24 || Rise.Steepness(px, -py) > (what == Grows.Boulder ? 0.75f : 0.6f) || tilled.Any(e => Within(e, px, py))) continue;
                float size = (what == Grows.Boulder ? 0.35f + 1.5f * Mathf.Pow(Pal.Unit(h >> 13), 2.5f) : 0.7f + 0.6f * Pal.Unit(h >> 13)), turn = Pal.Unit(h >> 3) * Mathf.Tau, cs = Mathf.Cos(turn) * size, sn = Mathf.Sin(turn) * size;
                into[(int)what].AddRange(new[] { cs, 0, sn, px, 0, size, 0, Rise.At(px, -py), -sn, 0, cs, -py });
            }
        }
        for (int i = 0; i < _growth.Length; i++) { _growth[i].InstanceCount = into[i].Count / 12; if (into[i].Count > 0) _growth[i].Buffer = into[i].ToArray(); }
    }
    /// <summary>The kind of country a plant takes after: that of some spot within a hundred and sixty metres, so that where two meet, the plants of both stand mixed.</summary>
    Biome About(int x, int y, uint h)
    {
        const int side = LivingWorld.Sim.Land.Side; int near = Math.Clamp(y + (int)(h % 17) - 8, 0, side - 1) * side + Math.Clamp(x + (int)((h >> 8) % 17) - 8, 0, side - 1); return _map.Kind[near] == Terrain.Sea ? _map.BiomeOf(y * side + x) : _map.BiomeOf(near);
    }
    /// <summary>How worn the ground is at a spot, 0 to 255.</summary>
    byte Trodden(float x, float north)
    {
        const int metres = 128; float u = x - LivingWorld.Sim.Land.Corner, v = north - LivingWorld.Sim.Land.Corner; int tx = (int)(u / metres), ty = (int)(v / metres);
        return u >= 0 && v >= 0 && _tiles.TryGetValue((tx, ty), out var t) ? t.Cells[(int)((v - ty * metres) / NearCell) * 64 + (int)((u - tx * metres) / NearCell)] : (byte)0;
    }
    static bool Within(Point[] edge, float x, float y)
    {
        bool inside = false; for (int i = 0, j = edge.Length - 1; i < edge.Length; j = i++) if (edge[i].Y > y != edge[j].Y > y && x < (edge[j].X - edge[i].X) * (y - edge[i].Y) / (edge[j].Y - edge[i].Y) + edge[i].X) inside = !inside; return inside;
    }
}
