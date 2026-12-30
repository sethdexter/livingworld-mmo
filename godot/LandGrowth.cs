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
    enum Grows { Boulder, Bush, Thicket, Gorse, Reeds, Grass, Bracken, Flowers }
    static readonly string[] Plants = { "bush_1", "bush_2", "gorse", "reeds", "grass", "bracken", "flowers" };

    readonly List<ShaderMaterial> _growthLooks = new();
    void Undergrowth()
    {
        MeshBuilder Lump(Color col, params (float R, float Y)[] rings) { var b = new MeshBuilder(); b.Lathe(new Vector3(0, -0.15f, 0), 6, col, rings); return b; }
        var boulder = Lump(new Color(0.31f, 0.31f, 0.3f), (0.95f, 0), (0.85f, 0.55f), (0.45f, 0.95f), (0, 1.05f)); boulder.Lathe(new Vector3(0.9f, -0.1f, 0.35f), 5, new Color(0.27f, 0.27f, 0.265f), (0.5f, 0), (0.38f, 0.4f), (0, 0.55f));
        var all = new Mesh[] { boulder.Build() }.Concat(Plants.Select(Woods.Of)).ToArray();
        // Each stands whole on its own spot, as the trees do, and is not bent over the slope.
        var look = (ShaderMaterial)_solid.Duplicate(); look.SetShaderParameter("rises", 0f); var painted = Woods.Paint(); _growthLooks.Add(look); _growthLooks.Add(painted);
        _growth = all.Select(b =>
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = b };
            AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = b == all[0] ? look : painted, ExtraCullMargin = Rise.Most, CastShadow = Array.IndexOf(all, b) <= (int)Grows.Gorse ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off }); return mm;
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
                if (what == Grows.Bush && (h >> 21 & 1) == 0) what = Grows.Thicket;
                if (Rise.Taken(px, -py) || Trodden(px, py) > 24 || Rise.Steepness(px, -py) > (what == Grows.Boulder ? 0.75f : 0.6f) || tilled.Any(e => Within(e, px, py))) continue;
                float size = (what == Grows.Boulder ? 0.35f + 1.5f * Mathf.Pow(Pal.Unit(h >> 13), 2.5f) : (what is Grows.Bush or Grows.Thicket or Grows.Gorse ? 1.3f : 1) * (0.7f + 0.6f * Pal.Unit(h >> 13))), turn = Pal.Unit(h >> 3) * Mathf.Tau, cs = Mathf.Cos(turn) * size, sn = Mathf.Sin(turn) * size;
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
