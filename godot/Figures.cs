using Godot;
using System;
using System.Collections.Generic;
namespace LivingWorld.View;

/// <summary>One kind of person or troll, ready to be drawn many times.</summary>
/// <param name="Shoulder">Where the right arm turns, in the figure's own space, facing +X.</param>
/// <param name="Hand">Where the right hand is when the arm hangs down.</param>
public sealed record Figure(ArrayMesh Mesh, ShaderMaterial Material, int Triangles, Vector3 Shoulder, Vector3 Hand);

/// <summary>
/// The people and trolls from the art files in res://figures. Each has a body, a head, two arms and two legs and no
/// skeleton. A figure is baked into one mesh facing +X in which every corner remembers which limb it belongs to,
/// and the figure shader swings the limbs about their joints.
/// </summary>
public static class Figures
{
    /// <summary>The order the figure shader numbers the parts in.</summary>
    static readonly string[] Parts = { "body", "head", "arm_l", "arm_r", "leg_l", "leg_r" };

    static Shader? _shader;
    static Texture2D? _atlas;

    /// <param name="clothGain">Clothes are painted grey and take each person's colour; this brightens them.</param>
    public static Figure Load(string name, float clothGain)
    {
        _shader ??= GD.Load<Shader>("res://figure.gdshader");
        _atlas ??= GD.Load<Texture2D>("res://figures/figures_atlas.png") ?? throw new InvalidOperationException("The figures' texture is missing.");
        string file = $"res://figures/figure_{name}.gltf";
        var scene = GD.Load<PackedScene>(file) ?? throw new InvalidOperationException($"The figure file {file} is missing.");
        var root = scene.Instantiate();
        try
        {
            var found = new List<(MeshInstance3D Node, Transform3D Xf)>();
            Kit.Shape.Meshes(root, Transform3D.Identity, found);
            if (found.Count == 0) throw new InvalidOperationException($"The figure file {file} has no mesh in it.");
            var face = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2), Vector3.Zero);      // the art faces +Z, everyone in the view faces +X
            var pivots = new Vector3[Parts.Length];
            float handAt = float.MaxValue;
            List<Vector3> corners = new(), normals = new();
            List<Vector2> uv = new(), limb = new();
            var index = new List<int>();
            foreach (var (node, xf) in found)
            {
                // A tool or a club belongs to the hand that holds it.
                int part = -1;
                for (Node? n = node; n != null && part < 0; n = n.GetParent()) part = Array.IndexOf(Parts, n.Name.ToString());
                if (part < 0) throw new InvalidOperationException($"{file} has a part called {node.Name}, which is neither a body, a head, an arm nor a leg.");
                if (node.Name.ToString() == Parts[part]) pivots[part] = face * xf.Origin;
                var to = face * xf;
                var square = to.Basis.Inverse().Transposed();       // keeps normals square to their faces if a part is stretched
                bool mirrored = to.Basis.Determinant() < 0;
                for (int s = 0; s < node.Mesh.GetSurfaceCount(); s++)
                {
                    var arrays = node.Mesh.SurfaceGetArrays(s);
                    var v = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                    var n = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                    var t = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                    var c = arrays[(int)Mesh.ArrayType.Color].VariantType == Variant.Type.Nil ? Array.Empty<Color>() : arrays[(int)Mesh.ArrayType.Color].AsColorArray();
                    if (n.Length != v.Length || t.Length != v.Length) throw new InvalidOperationException($"{file} lacks normals or texture coordinates.");
                    int first = corners.Count;
                    for (int i = 0; i < v.Length; i++)
                    {
                        if (node.Name.ToString() == "arm_r") handAt = Mathf.Min(handAt, (to * v[i]).Y);
                        corners.Add(to * v[i]);
                        normals.Add((square * n[i]).Normalized());
                        uv.Add(t[i]);
                        limb.Add(new Vector2(part, i < c.Length ? c[i].R : 0));     // white marks cloth that takes the person's own colour
                    }
                    var order = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                    for (int i = 0; i + 2 < order.Length; i += 3)
                    {
                        index.Add(first + order[i]);
                        index.Add(first + order[mirrored ? i + 2 : i + 1]);
                        index.Add(first + order[mirrored ? i + 1 : i + 2]);
                    }
                }
            }
            var built = new Godot.Collections.Array();
            built.Resize((int)Mesh.ArrayType.Max);
            built[(int)Mesh.ArrayType.Vertex] = corners.ToArray();
            built[(int)Mesh.ArrayType.Normal] = normals.ToArray();
            built[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
            built[(int)Mesh.ArrayType.TexUV2] = limb.ToArray();
            built[(int)Mesh.ArrayType.Index] = index.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, built);
            var material = new ShaderMaterial { Shader = _shader };
            material.SetShaderParameter("atlas", _atlas);
            material.SetShaderParameter("pivot", pivots);
            material.SetShaderParameter("cloth_gain", clothGain);
            var shoulder = pivots[3];
            return new Figure(mesh, material, index.Count / 3, shoulder, handAt == float.MaxValue ? shoulder + new Vector3(0, -0.55f, 0) : new Vector3(shoulder.X, handAt + 0.06f, shoulder.Z));
        }
        finally { root.Free(); }
    }
}
