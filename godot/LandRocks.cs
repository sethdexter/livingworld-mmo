using System;
using Godot;
using LivingWorld.Sim;
using System.Collections.Generic;
namespace LivingWorld.View;

public partial class Land
{
    readonly Dictionary<string, KitBatch> _rocks = new();
    readonly List<Node3D> _monoliths = new();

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
        foreach (var node in _monoliths) node.QueueFree();
        _monoliths.Clear();
        if (_map.StandingStones.Count + _map.RitualStones.Count > 0)
        {
            var stoneMat = new StandardMaterial3D { AlbedoColor = new Color(0.42f, 0.43f, 0.40f), Roughness = 0.94f };
            var tallMesh = new BoxMesh { Size = new Vector3(0.85f, 3.6f, 0.55f), Material = stoneMat };
            var ringMesh = new BoxMesh { Size = new Vector3(0.62f, 2.0f, 0.42f), Material = stoneMat };
            void DrawStoneRing(Point pt, int seedKey, bool fullRing)
            {
                var centre = Main.V(pt);
                var root = new Node3D();
                AddChild(root);
                _monoliths.Add(root);
                float tilt = (Pal.Unit(Mix(seedKey, 31)) - 0.5f) * 0.08f;
                float yaw = Pal.Unit(Mix(seedKey, 32)) * Mathf.Tau;
                root.AddChild(new MeshInstance3D
                {
                    Mesh = tallMesh,
                    Position = Rise.Up(centre) + new Vector3(0, 1.65f, 0),
                    Rotation = new Vector3(tilt, yaw, -tilt * 0.6f)
                });
                int ringCount = fullRing ? 4 + (int)(Mix(seedKey, 33) % 2) : 3;
                float radius = fullRing ? 2.8f : 1.7f;
                for (int j = 0; j < ringCount; j++)
                {
                    float a = yaw + j * Mathf.Tau / ringCount + (Pal.Unit(Mix(seedKey, 40 + j)) - 0.5f) * 0.2f;
                    var rim = centre + Vector3.Right.Rotated(Vector3.Up, a) * radius;
                    float hScale = (fullRing ? 0.85f : 0.6f) + 0.3f * Pal.Unit(Mix(seedKey, 50 + j));
                    root.AddChild(new MeshInstance3D
                    {
                        Mesh = ringMesh,
                        Position = Rise.Up(rim) + new Vector3(0, 0.85f * hScale, 0),
                        Rotation = new Vector3((Pal.Unit(Mix(seedKey, 60 + j)) - 0.5f) * 0.1f, a + Mathf.Pi / 2, 0),
                        Scale = new Vector3(1f, hScale, 1f)
                    });
                }
            }
            for (int i = 0; i < _map.StandingStones.Count; i++)
            {
                if (_map.RemovedStandingStones.Contains(i)) continue;
                DrawStoneRing(_map.StandingStones[i], 1000 + i, fullRing: true);
            }
            for (int i = 0; i < _map.RitualStones.Count; i++)
                DrawStoneRing(_map.RitualStones[i], 2000 + i, fullRing: false);
        }
        foreach (var batch in batches.Values) batch.Upload();
    }
}
