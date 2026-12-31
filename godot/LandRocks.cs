using System;
using Godot;
using LivingWorld.Sim;
using System.Collections.Generic;
namespace LivingWorld.View;

public partial class Land
{
    readonly Dictionary<string, KitBatch> _rocks = new();

    public void Rocks()
    {
        var batches = _rocks;
        bool first = batches.Count == 0;
        foreach (var batch in batches.Values) batch.Clear();
        float scale = 1;
        void Put(string name, Vector3 at, int i, int j)
        {
            if (!batches.TryGetValue(name, out var batch))
                batches[name] = batch = new KitBatch(this, _kit.Pieces[_kit.PieceId(name)].Mesh, 16000);
            uint seed = Mix(i, j);
            batch.Put(new Transform3D(new Basis(Vector3.Up, Pal.Unit(seed) * Mathf.Tau).Scaled(Vector3.One * scale), at), seed % Wonk.Seeds, 34, Kit.AllBuilt, 2);
        }

        string stone = _kit.Has("quarry_boulder") ? "quarry_boulder" : "boulder_mossy";
        string ore = _kit.Has("ore_boulder") ? "ore_boulder" : stone;
        string low = _kit.Has("ore_seam_low") ? "ore_seam_low" : "ore_lump";
        for (int i = 0; i < _map.Seams.Count; i++)
        {
            var seam = _map.Seams[i]; var at = Main.V(seam.At);
            if (seam.Left <= 0) continue;
            scale = seam.Initial > 0 ? Mathf.Pow((float)Math.Min(1, seam.Left / seam.Initial), 1f / 3) : 1;
            Put(seam.Ore ? "ore_outcrop" : "rock_outcrop", at, i, 0);
            for (int j = 0; j < 3; j++)
            {
                float angle = Mathf.Tau * (Pal.Unit(Mix(i, 5)) + j / 3f);
                var offset = Vector3.Right.Rotated(Vector3.Up, angle) * (3 + 2 * Pal.Unit(Mix(i, j + 1)));
                Put(!seam.Ore ? stone : j == 2 ? low : ore, at + offset * scale, i, j + 1);
            }
        }
        scale = 1;
        if (_map.Pits is { Count: > 0 } pits)
        {
            var clay = new CylinderMesh { Height = 0.1f, TopRadius = 3, BottomRadius = 3,
                Material = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.26f, 0.16f) } };
            for (int i = 0; i < pits.Count; i++)
            {
                var at = Main.V(pits[i]);
                if (first) AddChild(new MeshInstance3D { Mesh = clay, Position = Rise.Up(at) });
                for (int j = 0; j < 8; j++)
                {
                    float angle = Mathf.Tau * (Pal.Unit(Mix(i, 9)) + j / 8f);
                    Put("ore_lump", at + Vector3.Right.Rotated(Vector3.Up, angle) * 2.6f, i, j);
                }
            }
        }
        foreach (var batch in batches.Values) batch.Upload();
    }
}
