using Godot;
using System.Collections.Generic;
namespace LivingWorld.View;

/// <summary>Builds low-poly, flat-shaded meshes from boxes, roofs and turned shapes, coloured per vertex.</summary>
public sealed class MeshBuilder
{
    readonly List<Vector3> _v = new(), _n = new();
    readonly List<Color> _c = new();
    readonly List<Vector2> _uv = new();
    public Transform3D Xf = Transform3D.Identity;
    /// <summary>1 marks faces that take the material's second colour (skin, steel) instead of the tint.</summary>
    public float Flag;
    /// <summary>1 marks faces that glow like embers whatever the light, such as eyes in the dark.</summary>
    public float Ember;
    /// <summary>Marks faces as leaves, which thin out round someone walking under them. Kept in the colour's alpha, which nothing else reads.</summary>
    public bool Leaf;

    public void Tri(Vector3 a, Vector3 b, Vector3 c, Color col)
    {
        a = Xf * a; b = Xf * b; c = Xf * c;
        var n = (c - a).Cross(b - a).Normalized();
        _v.Add(a); _v.Add(b); _v.Add(c);
        col.A = Leaf ? 0 : 1;
        for (int i = 0; i < 3; i++) { _n.Add(n); _c.Add(col); _uv.Add(new(Flag, Ember)); }
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col) { Tri(a, b, c, col); Tri(a, c, d, col); }

    /// <summary>A box standing on <paramref name="foot"/>. X is depth, Z is width. <paramref name="taper"/> narrows the top.</summary>
    public void Box(Vector3 foot, Vector3 size, Color col, float taper = 1)
    {
        float x = size.X / 2, z = size.Z / 2, h = size.Y, tx = x * taper, tz = z * taper;
        Vector3 a = foot + new Vector3(-x, 0, -z), b = foot + new Vector3(x, 0, -z), c = foot + new Vector3(x, 0, z), d = foot + new Vector3(-x, 0, z);
        Vector3 e = foot + new Vector3(-tx, h, -tz), f = foot + new Vector3(tx, h, -tz), g = foot + new Vector3(tx, h, tz), i = foot + new Vector3(-tx, h, tz);
        Quad(a, b, f, e, col); Quad(b, c, g, f, col); Quad(c, d, i, g, col); Quad(d, a, e, i, col); Quad(e, f, g, i, col);
    }

    /// <summary>A long low ridge along X, open below, in lengths short enough to follow a hill.</summary>
    public void Ridge(float from, float to, float z, float y, float high, float wide, Color col, float reach = 9)
    {
        int parts = Mathf.Max(1, Mathf.CeilToInt((to - from) / reach)); float a = z - wide / 2, b = z + wide / 2, top = y + high;
        for (int i = 0; i < parts; i++)
        {
            float p = Mathf.Lerp(from, to, (float)i / parts), q = Mathf.Lerp(from, to, (i + 1f) / parts);
            Quad(new(p, top, a), new(q, top, a), new(q, top, b), new(p, top, b), col);
            if (high > 0.05f) { Quad(new(p, y, a), new(q, y, a), new(q, top, a), new(p, top, a), col); Quad(new(q, y, b), new(p, y, b), new(p, top, b), new(q, top, b), col); }
        }
    }

    /// <summary>A pitched roof with its ridge along Z, sitting on <paramref name="foot"/>.</summary>
    public void Roof(Vector3 foot, float depth, float width, float height, Color col, Color gable)
    {
        float x = depth / 2, z = width / 2;
        Vector3 a = foot + new Vector3(-x, 0, -z), b = foot + new Vector3(x, 0, -z), c = foot + new Vector3(x, 0, z), d = foot + new Vector3(-x, 0, z);
        Vector3 r0 = foot + new Vector3(0, height, -z), r1 = foot + new Vector3(0, height, z);
        Quad(b, c, r1, r0, col); Quad(d, a, r0, r1, col);
        Tri(a, b, r0, gable); Tri(c, d, r1, gable);
    }

    /// <summary>A shape turned on a lathe: rings of (radius, height) joined bottom to top.</summary>
    public void Lathe(Vector3 foot, int sides, Color col, params (float R, float Y)[] rings)
    {
        for (int k = 0; k + 1 < rings.Length; k++)
            for (int s = 0; s < sides; s++)
            {
                float a0 = Mathf.Tau * s / sides, a1 = Mathf.Tau * (s + 1) / sides;
                Vector3 P(float r, float y, float a) => foot + new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
                var (r0, y0) = rings[k]; var (r1, y1) = rings[k + 1];
                if (r0 < 0.001f) Tri(P(0, y0, 0), P(r1, y1, a0), P(r1, y1, a1), col);
                else if (r1 < 0.001f) Tri(P(r0, y0, a0), P(r0, y0, a1), P(0, y1, 0), col);
                else Quad(P(r0, y0, a0), P(r0, y0, a1), P(r1, y1, a1), P(r1, y1, a0), col);
            }
    }

    public int Triangles => _v.Count / 3;

    public ArrayMesh Build()
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _v.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _n.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _c.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
        var mesh = new ArrayMesh();
        if (_v.Count > 0) mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
