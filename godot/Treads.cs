using Godot;
namespace LivingWorld.View;

/// <summary>
/// The prints feet leave behind them: whoever is seen walking, player or not, leaves one at every step. Each viewer draws them from what
/// they see, so nothing is sent for them. They are clear in bare earth, faint in grass, and gone after a while or once there are too many.
/// </summary>
public partial class Treads : MultiMeshInstance3D
{
    const int Most = 4096; const float Near = 45;
    /// <summary>How long one is to be seen, in seconds.</summary>
    const float Lasts = 150;
    int _next; double _now; public readonly ShaderMaterial Paint = new() { Shader = GD.Load<Shader>("res://treads.gdshader") };
    /// <summary>Where somebody last set a foot down, and which.</summary>
    public struct Trail { public Vector3 At; public bool Begun, Left; }

    public Treads()
    {
        TopLevel = true; CastShadow = ShadowCastingSetting.Off; ExtraCullMargin = 16000; MaterialOverride = Paint; Paint.SetShaderParameter("lasts", Lasts);
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new PlaneMesh { Size = Vector2.One }, InstanceCount = Most, VisibleInstanceCount = 0 };
    }
    public override void _Process(double delta) { _now += delta; Paint.SetShaderParameter("now", (float)_now); }

    /// <summary>Somebody is here now, going this way: once they have come a step further, a print is left.</summary>
    public void Goes(ref Trail trail, Vector3 at, Vector3 watcher, float step = Crowd.WalkStride / 2, float size = 1)
    {
        if (at.Y > 0.25f || !trail.Begun) { trail.Begun = at.Y <= 0.25f; trail.At = at; return; }
        var went = new Vector3(at.X - trail.At.X, 0, at.Z - trail.At.Z); float far = went.Length(); if (far < step * size) return;
        trail.At = at; if (far > step * size * 4 || at.DistanceSquaredTo(watcher) > Near * Near) return;       // set down somewhere else, or too far off to be made out
        trail.Left = !trail.Left; var way = went / far; var side = new Vector3(way.Z, 0, -way.X) * (trail.Left ? 0.13f : -0.13f) * size;
        // Across, up and along the foot, toes the way it went and turned out a little.
        var basis = new Basis(Vector3.Up, Mathf.Atan2(way.X, way.Z) + (trail.Left ? 0.12f : -0.12f))* Basis.FromScale(new Vector3(0.2f, 1, 0.4f) * new Vector3(size, 1, size));
        Multimesh.SetInstanceTransform(_next, new Transform3D(basis, new Vector3(at.X, 0, at.Z) + side)); Multimesh.SetInstanceCustomData(_next, new Color((float)_now, trail.Left ? 1 : 0, size > 1.2f ? 1 : 0));
        _next = (_next + 1) % Most; Multimesh.VisibleInstanceCount = Mathf.Max(Multimesh.VisibleInstanceCount, _next == 0 ? Most : _next);
    }
}
