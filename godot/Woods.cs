using Godot;
using System.Collections.Generic;
namespace LivingWorld.View;

/// <summary>The trees, bushes and undergrowth as models, out of one file (godot/woods, made by assets/v1/folk/woods.py), and the paint for them.</summary>
public static class Woods
{
    static Dictionary<string, Mesh>? _all;
    public static Mesh Of(string name)
    {
        if (_all == null)
        {
            _all = new(); var root = GD.Load<PackedScene>("res://woods/woods.gltf").Instantiate(); var found = new List<(MeshInstance3D Node, Transform3D Xf)>(); Kit.Shape.Meshes(root, Transform3D.Identity, found);
            foreach (var (node, _) in found) { var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, node.Mesh.SurfaceGetArrays(0)); _all[node.Name] = mesh; }
            root.Free();
        }
        return _all[name];
    }
    public static ShaderMaterial Paint() { var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://woods.gdshader") }; m.SetShaderParameter("atlas", GD.Load<Texture2D>("res://woods/woods_atlas.webp")); return m; }

    /// <summary>Which of Land.WoodNames a tree is: close by (0), at a middling distance (1) or far off (2). One tree in five that is no pine is a birch; the same tree is the same kind from everywhere.</summary>
    public static int Which(bool pine, float turn, int off)
    {
        float own = turn * 97.3f % 1; bool birch = own < 0.2f;
        return off switch { 0 => pine ? own < 0.5f ? 3 : 4 : birch ? 2 : own < 0.6f ? 0 : 1, 1 => pine ? 7 : birch ? 6 : 5, _ => pine ? 9 : 8 };
    }
}
