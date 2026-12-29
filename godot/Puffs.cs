using Godot;
using System.Collections.Generic;
namespace LivingWorld.View;

/// <summary>Bursts of something small: blood, chips of wood, leaves. A few of them are made once and used over and over.</summary>
public partial class Puffs : Node3D
{
    readonly Queue<CpuParticles3D> _all = new();
    public void Burst(Vector3 at, Color colour, int count, Vector3 toward, float size, float seconds, float wide = 0.1f)
    {
        CpuParticles3D p; if (_all.Count < 10) AddChild(p = new CpuParticles3D { OneShot = true, Emitting = false, Explosiveness = 0.95f, LocalCoords = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Gravity = new Vector3(0, -11, 0), Spread = 32, EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, Mesh = new BoxMesh { Size = Vector3.One, Material = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.6f } } }); else p = _all.Dequeue();
        _all.Enqueue(p); p.GlobalPosition = Rise.Up(at); p.Amount = count; p.Lifetime = seconds; p.Color = colour; p.EmissionSphereRadius = wide; p.Direction = toward.Normalized(); p.InitialVelocityMin = toward.Length() * 0.5f; p.InitialVelocityMax = toward.Length() * 1.4f; p.ScaleAmountMin = size * 0.5f; p.ScaleAmountMax = size * 1.3f; p.Restart();
    }
    /// <summary>What flies up where a tree strikes the ground.</summary>
    public void Leaves(Vector3 at) => Burst(at, new Color(0.24f, 0.27f, 0.13f), 40, Vector3.Up * 2.5f, 0.12f, 1.2f, 3);
    /// <summary>What an axe strikes out of a tree, towards whoever swings it.</summary>
    public void Chips(StandingTree tree, Vector3 from, bool clean) { var toward = (from - tree.At).Normalized(); Burst(tree.At + toward * 0.35f * tree.Size + new Vector3(0, 0.9f, 0), new Color(0.72f, 0.55f, 0.33f), clean ? 20 : 8, toward * 2.6f + Vector3.Up * 2, 0.075f, 0.8f); }
}
