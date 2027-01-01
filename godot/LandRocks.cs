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
        if (_map.Excavations.Count > 0)
        {
            var voidMat = new StandardMaterial3D { AlbedoColor = new Color(0.11f, 0.09f, 0.08f), Roughness = 0.98f };
            var earthMat = new StandardMaterial3D { AlbedoColor = new Color(0.32f, 0.23f, 0.16f), Roughness = 0.95f };
            var timberMat = new StandardMaterial3D { AlbedoColor = new Color(0.44f, 0.30f, 0.17f), Roughness = 0.88f };
            var waterMat = new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.29f, 0.36f, 0.88f), Roughness = 0.18f, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
            var gasMat = new StandardMaterial3D { AlbedoColor = new Color(0.48f, 0.55f, 0.32f, 0.34f), Roughness = 1.0f, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };

            var postMesh = new BoxMesh { Size = new Vector3(0.18f, 1.85f, 0.18f), Material = timberMat };
            var capMesh = new BoxMesh { Size = new Vector3(2.2f, 0.20f, 0.22f), Material = timberMat };
            var bermMesh = new CylinderMesh { TopRadius = 2.4f, BottomRadius = 2.9f, Height = 0.32f, Material = earthMat };

            for (int i = 0; i < _map.Excavations.Count; i++)
            {
                var ex = _map.Excavations[i];
                if (ex.Depth <= 0) continue;
                var centre = Main.V(ex.At);
                var ground = Rise.Up(centre);
                var root = new Node3D();
                AddChild(root);
                _monoliths.Add(root);

                float yaw = Pal.Unit(Mix(3000 + ex.Id, 11)) * Mathf.Tau;
                float len = 2.4f + 0.35f * ex.Depth;
                var trenchMesh = new BoxMesh { Size = new Vector3(2.0f, 0.18f, len), Material = voidMat };
                root.AddChild(new MeshInstance3D { Mesh = bermMesh, Position = ground + new Vector3(0, 0.08f, 0) });
                root.AddChild(new MeshInstance3D
                {
                    Mesh = trenchMesh,
                    Position = ground + new Vector3(0, 0.19f, 0),
                    Rotation = new Vector3(0, yaw, 0)
                });

                // Spoil lumps around the rim.
                int lumps = 4 + ex.Depth;
                for (int j = 0; j < lumps; j++)
                {
                    float a = yaw + j * Mathf.Tau / lumps + 0.25f;
                    Put("ore_lump", centre + Vector3.Right.Rotated(Vector3.Up, a) * 2.5f, 4000 + i, j);
                }

                // Timber pit-props: posts and crossbeam frames along the trench opening.
                if (ex.Props > 0 && !ex.Collapsed)
                {
                    int frames = Math.Min(ex.Props, 4);
                    for (int f = 0; f < frames; f++)
                    {
                        float along = frames == 1 ? 0f : -0.4f * len + 0.8f * len * f / (frames - 1f);
                        var forward = Vector3.Forward.Rotated(Vector3.Up, yaw) * along;
                        var side = Vector3.Right.Rotated(Vector3.Up, yaw) * 0.96f;
                        root.AddChild(new MeshInstance3D { Mesh = postMesh, Position = ground + forward - side + new Vector3(0, 0.95f, 0), Rotation = new Vector3(0, yaw, 0.04f) });
                        root.AddChild(new MeshInstance3D { Mesh = postMesh, Position = ground + forward + side + new Vector3(0, 0.95f, 0), Rotation = new Vector3(0, yaw, -0.04f) });
                        root.AddChild(new MeshInstance3D { Mesh = capMesh, Position = ground + forward + new Vector3(0, 1.82f, 0), Rotation = new Vector3(0, yaw, 0) });
                    }
                }

                if (ex.Flooded && !ex.Collapsed)
                {
                    var waterDisc = new CylinderMesh { TopRadius = 1.15f, BottomRadius = 1.15f, Height = 0.08f, Material = waterMat };
                    root.AddChild(new MeshInstance3D { Mesh = waterDisc, Position = ground + new Vector3(0, 0.26f, 0) });
                }

                if (ex.BadAir && !ex.Collapsed)
                {
                    var hazeMesh = new CylinderMesh { TopRadius = 1.1f, BottomRadius = 1.3f, Height = 0.55f, Material = gasMat };
                    root.AddChild(new MeshInstance3D { Mesh = hazeMesh, Position = ground + new Vector3(0, 0.45f, 0) });
                }

                // Timber-framed horizontal tunnel portal arch when linked to another excavation.
                if (ex.TunnelToId != 0 && !ex.Collapsed)
                {
                    var portalVoid = new BoxMesh { Size = new Vector3(1.15f, 1.35f, 0.25f), Material = voidMat };
                    var portalPost = new BoxMesh { Size = new Vector3(0.16f, 1.45f, 0.28f), Material = timberMat };
                    var portalCap = new BoxMesh { Size = new Vector3(1.5f, 0.18f, 0.30f), Material = timberMat };
                    var back = Vector3.Forward.Rotated(Vector3.Up, yaw) * (0.45f * len);
                    var pSide = Vector3.Right.Rotated(Vector3.Up, yaw) * 0.62f;
                    root.AddChild(new MeshInstance3D { Mesh = portalVoid, Position = ground + back + new Vector3(0, 0.72f, 0), Rotation = new Vector3(0, yaw, 0) });
                    root.AddChild(new MeshInstance3D { Mesh = portalPost, Position = ground + back - pSide + new Vector3(0, 0.75f, 0), Rotation = new Vector3(0, yaw, 0) });
                    root.AddChild(new MeshInstance3D { Mesh = portalPost, Position = ground + back + pSide + new Vector3(0, 0.75f, 0), Rotation = new Vector3(0, yaw, 0) });
                    root.AddChild(new MeshInstance3D { Mesh = portalCap, Position = ground + back + new Vector3(0, 1.50f, 0), Rotation = new Vector3(0, yaw, 0) });
                }

                if (ex.Collapsed)
                {
                    for (int j = 0; j < 4; j++)
                    {
                        float a = yaw + j * Mathf.Pi * 0.5f;
                        Put(stone, centre + Vector3.Right.Rotated(Vector3.Up, a) * (0.45f + 0.2f * (j % 2)), 5000 + i, j);
                    }
                }
            }
        }
        foreach (var batch in batches.Values) batch.Upload();
    }
}
