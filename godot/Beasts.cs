using Godot;
using System.Collections.Generic;
namespace LivingWorld.View;

/// <summary>Draws wolves and boar. Each is put in every frame, and then all are shown at once.</summary>
public partial class Beasts : Node3D
{
    readonly MultiMesh[] _mesh = new MultiMesh[2]; readonly List<float>[] _all = { new(), new() };
    public Moves Moves { get; private set; } = null!;
    public Beasts()
    {
        TopLevel = true; var everywhere = new Aabb(new Vector3(-40000, -50, -40000), new Vector3(80000, 300, 80000));
        for (int i = 0; i < 2; i++)
        {
            var figure = Figures.Load(Figures.Jointed, i == 0 ? "wolf" : "boar", 1f); Moves = figure.Moves;
            _mesh[i] = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = figure.Mesh, CustomAabb = everywhere };
            AddChild(new MultiMeshInstance3D { TopLevel = true, Multimesh = _mesh[i], MaterialOverride = figure.Material, CustomAabb = everywhere });
        }
    }
    public void Put(bool wolf, Vector3 v, float facing, float size, Clip clip, float phase, float shade)
    {
        var m = new Basis(Vector3.Up, facing).Scaled(Vector3.One * size);
        _all[wolf ? 0 : 1].AddRange(new[] { m.X.X, m.Y.X, m.Z.X, v.X, m.X.Y, m.Y.Y, m.Z.Y, v.Y, m.X.Z, m.Y.Z, m.Z.Z, v.Z, shade, shade, shade, 1, (int)clip, phase, 0, 0 });
    }
    public void Draw()
    {
        for (int i = 0; i < 2; i++) { int n = _all[i].Count / 20; if (_mesh[i].InstanceCount != n) _mesh[i].InstanceCount = n; if (n > 0) _mesh[i].Buffer = _all[i].ToArray(); _all[i].Clear(); }
    }
}

/// <summary>Eyes grow used to the dark: at night whoever is on foot makes out what is close about them, and no more.</summary>
public partial class NightEyes : OmniLight3D
{
    public NightEyes() { TopLevel = true; OmniRange = 26; OmniAttenuation = 0.7f; LightColor = new Color(0.55f, 0.66f, 0.9f); ShadowEnabled = false; LightSpecular = 0; }
    public void Look(Vector3 at, float hour, Land land)
    {
        float h = hour, dark = Mathf.Clamp(h > 12 ? (h - 18.5f) / 2 : (6.5f - h) / 2, 0, 1); Visible = dark > 0; land.Eyes(at, dark * 0.6f); LightEnergy = 1.6f * dark; GlobalPosition = Rise.Up(at + new Vector3(0, 9, 0));
    }
}
