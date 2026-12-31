using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
namespace LivingWorld.View;

/// <summary>Where on a body a thing is held or worn.</summary>
public enum Where { Right, Left, Pole, PoleDown, Palm, Hip, Pack, Strap, Belt, Pouch, Quiver, Back, BackOther, BackPole, BackPoleOther, BackShield, Shoulder, Face, Wrists, Band, Morsel }

/// <summary>One thing on somebody: which model, and where.</summary>
public readonly record struct Has(string Thing, Where Where);

/// <summary>
/// Every item and tool of the game as a model, out of one file (godot/things, made by assets/v1/folk/things.py, whose head says how each is laid).
/// A thing on a body is drawn by the shader of the people, as one more piece of the arm or the back it is on, so it goes exactly where that goes.
/// </summary>
public static class Things
{
    sealed record Shape(Vector3[] V, Vector3[] N, Vector2[] Uv, int[] I);
    static Dictionary<string, Shape>? _shapes; static Texture2D _atlas = null!, _mask = null!; static Shader _paint = null!;
    static readonly Dictionary<string, Mesh> _lying = new(); static readonly Dictionary<(Color, Color), ShaderMaterial> _paints = new();

    static Dictionary<string, Shape> Shapes()
    {
        if (_shapes != null) return _shapes; var all = new Dictionary<string, Shape>(); var root = GD.Load<PackedScene>("res://things/things.gltf").Instantiate(); var found = new List<(MeshInstance3D Node, Transform3D Xf)>(); Kit.Shape.Meshes(root, Transform3D.Identity, found);
        foreach (var (node, _) in found) { var a = node.Mesh.SurfaceGetArrays(0); all[node.Name] = new(a[(int)Mesh.ArrayType.Vertex].AsVector3Array(), a[(int)Mesh.ArrayType.Normal].AsVector3Array(), a[(int)Mesh.ArrayType.TexUV].AsVector2Array(), a[(int)Mesh.ArrayType.Index].AsInt32Array()); }
        root.Free(); _atlas = GD.Load<Texture2D>("res://things/things_atlas.webp"); _mask = GD.Load<Texture2D>("res://things/things_mask.png"); _paint = GD.Load<Shader>("res://things.gdshader");
        // The string of a bow, from tip to tip, and drawn back by a step at a time with an arrow on it. It lies in the bow's own space: the stave along z, the archer on the +y side.
        var cord = all["rope_wrists"]; var spot = cord.Uv[cord.I[0]]; var arrow = all["arrow"];
        foreach (var bow in new[] { "bow", "bow_long" })
        {
            var tip = Vector3.Zero; var foot = Vector3.Zero; foreach (var v in all[bow].V) { if (v.Z > tip.Z) tip = v; if (v.Z < foot.Z) foot = v; } tip.X = foot.X = 0;
            for (int s = 0; s < Pulls; s++)
            {
                List<Vector3> V = new(), N = new(); List<Vector2> U = new(); List<int> I = new(); var nock = (tip + foot) / 2; nock.Y += Drawn * s / (Pulls - 1);
                foreach (var (a, b) in new[] { (tip, nock), (nock, foot) }) for (int k = 0; k < 2; k++) { var side = (k == 0 ? Vector3.Right : (b - a).Normalized().Cross(Vector3.Right)) * 0.006f; int f = V.Count; V.AddRange(new[] { a - side, a + side, b + side, b - side }); for (int i = 0; i < 4; i++) { N.Add(Vector3.Up); U.Add(spot); } I.AddRange(new[] { f, f + 1, f + 2, f, f + 2, f + 3 }); }
                if (s > 0) { int f = V.Count; float back = float.MaxValue; foreach (var v in arrow.V) back = Math.Min(back, v.Z); foreach (var v in arrow.V) V.Add(new Vector3(v.X, nock.Y - (v.Z - back), nock.Z + v.Y)); foreach (var n in arrow.N) N.Add(new Vector3(n.X, -n.Z, n.Y)); U.AddRange(arrow.Uv); foreach (int i in arrow.I) I.Add(f + i); }
                all[$"{bow}_string{s}"] = new(V.ToArray(), N.ToArray(), U.ToArray(), I.ToArray());
            }
        }
        return _shapes = all;
    }
    /// <summary>In how many steps a bowstring comes back, and how far, in metres.</summary>
    public const int Pulls = 6; const float Drawn = 0.42f;
    public static bool Known(string thing) => Shapes().ContainsKey(thing);

    /// <summary>A thing as it lies on the ground, on a bench or in the air, and the paint for it.</summary>
    public static Mesh Lying(string thing)
    {
        if (_lying.TryGetValue(thing, out var m)) return m; var s = Shapes()[thing]; return _lying[thing] = Of(s.V, s.N, s.Uv, null, s.I);
    }
    public static ShaderMaterial Paint(Color? tint = null, float glow = 0)
    {
        Shapes(); var key = (tint ?? Colors.White, new Color(1, 0.35f + 0.4f * glow, 0.1f) * glow); if (_paints.TryGetValue(key, out var m)) return m; if (_paints.Count > 400) _paints.Clear();
        m = new ShaderMaterial { Shader = _paint }; m.SetShaderParameter("atlas", _atlas); m.SetShaderParameter("tint", key.Item1); m.SetShaderParameter("glow", key.Item2); return _paints[key] = m;
    }
    static ArrayMesh Of(Vector3[] v, Vector3[] n, Vector2[] uv, Vector2[]? tags, int[] i)
    {
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = v; a[(int)Mesh.ArrayType.Normal] = n; a[(int)Mesh.ArrayType.TexUV] = uv; if (tags != null) a[(int)Mesh.ArrayType.TexUV2] = tags; a[(int)Mesh.ArrayType.Index] = i;
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); return mesh;
    }

    // ---- on a body ----

    const int Body = 0, Head = 1, ForearmL = 6, ForearmR = 7;
    static readonly Dictionary<ShaderMaterial, int> _buildOf = new(); static readonly List<Vector3[]> _builds = new();
    /// <summary>Everybody whose joints are in the same places can bear the same mesh: which of those this body is.</summary>
    public static int BuildOf(ShaderMaterial body)
    {
        if (_buildOf.TryGetValue(body, out int b)) return b; var p = body.GetShaderParameter("pivot").AsVector3Array();
        b = _builds.FindIndex(q => { for (int i = 0; i < q.Length; i++) if (q[i].DistanceTo(p[i]) > 0.004f) return false; return true; }); if (b < 0) { b = _builds.Count; _builds.Add(p); } return _buildOf[body] = b;
    }
    static readonly Dictionary<(Has, int), (Mesh, ShaderMaterial)> _worn = new();
    /// <summary>A thing as a piece of a body of this build, to be drawn at the same place and with the same movement as the body.</summary>
    public static (Mesh Mesh, ShaderMaterial Paint) On(Has has, ShaderMaterial body)
    {
        var key = (has, BuildOf(body)); if (_worn.TryGetValue(key, out var made)) return made; var s = Shapes()[has.Thing]; var pivots = _builds[key.Item2]; float grown = pivots[1].Y > 1 ? 1 : 0.65f;
        var (part, place) = Placed(has, s); var face = new Basis(Vector3.Up, Mathf.Pi / 2); var to = new Transform3D(face, pivots[part]) * new Transform3D(place.Basis.Scaled(Vector3.One * grown), place.Origin * grown); var square = to.Basis.Inverse().Transposed();
        var v = new Vector3[s.V.Length]; var n = new Vector3[v.Length]; var tags = new Vector2[v.Length]; for (int i = 0; i < v.Length; i++) { v[i] = to * s.V[i]; n[i] = (square * s.N[i]).Normalized(); tags[i] = new Vector2(part, has.Thing == "lantern" ? 8 : 0); }
        var mesh = Of(v, n, s.Uv, tags, s.I); mesh.CustomAabb = new Aabb(new Vector3(-3, -3, -3), new Vector3(6, 6, 6));
        var paint = (ShaderMaterial)body.Duplicate(); paint.SetShaderParameter("atlas", _atlas); paint.SetShaderParameter("mask", _mask); paint.SetShaderParameter("masked", 1f); paint.SetShaderParameter("skirted", 0f); paint.SetShaderParameter("hood_wide", Vector3.Zero); paint.SetShaderParameter("dye_all", 0f);
        return _worn[key] = (mesh, paint);
    }

    /// <summary>Which part of the body bears it, and where from that part's joint, in the art's own space: x to the person's left, y up, z ahead, with the arms hanging.</summary>
    const float LanternHigh = 0.365f;
    static (int Part, Transform3D Place) Placed(Has has, Shape s)
    {
        static Basis Turn(float x, float y, float z) => Basis.FromEuler(new Vector3(Mathf.DegToRad(x), Mathf.DegToRad(y), Mathf.DegToRad(z)));
        // Slantwise over the back: what lies along z in the art goes up from one hip to the other shoulder, flat to the back.
        static Basis Across(float lean, bool down) { var along = new Vector3(Mathf.Sin(lean), Mathf.Cos(lean), 0) * (down ? -1 : 1); return new Basis(Vector3.Back, along.Cross(Vector3.Back).Normalized(), along); }
        float low = 0; foreach (var v in s.V) low = Math.Min(low, v.Y); bool sword = has.Thing is "sword" or "dagger";
        return has.Where switch
        {
            // A lantern stands in the art, and hangs by its handle here.
            Where.Left when has.Thing == "lantern" => (ForearmL, new(Basis.Identity.Scaled(Vector3.One * 1.25f), new(-0.02f, -0.355f - 1.25f * LanternHigh, 0))),
            Where.Right => (ForearmR, new(Basis.Identity, new(0.012f, -0.355f, 0))), Where.Left => (ForearmL, new(Basis.Identity, new(-0.012f, -0.355f, 0))),
            // Food is modelled as it lies on a table, a whole loaf or cheese: in the hand it is a piece of one.
            Where.Morsel => (ForearmR, new(Basis.Identity.Scaled(Vector3.One * 0.45f), new(0, -0.40f, 0.02f))),
            // A pole stands beside the hand with its foot on the ground, whichever end its head is at.
            Where.Pole => (ForearmR, new(Basis.Identity, new(-0.125f, -0.84f - low, 0.10f))), Where.PoleDown => (ForearmR, new(Turn(0, 0, 180), new(-0.125f, -0.1f, 0.10f))),
            Where.Palm => (ForearmR, new(Turn(140, 0, 0), new(0, -0.40f, 0.02f))),
            Where.Hip => (Body, new(Basis.Identity, new(0.43f, 0.80f, -0.02f))), Where.Pack => (Body, new(Basis.Identity, new(0, 1.08f, -0.30f))), Where.Strap => (Body, new(Basis.Identity.Scaled(new Vector3(1.08f, 1, 1.14f)), new(0, 0, 0.02f))),
            Where.Belt => (Body, new(new Basis(Vector3.Right, new Vector3(0, 0.34f, 0.94f), new Vector3(0, -0.94f, 0.34f)), new(-0.47f, 0.93f, 0.06f))), Where.Pouch => (Body, new(Turn(0, -28, 0), new(-0.24f, 0.83f, 0.27f))), Where.Quiver => (Body, new(Turn(0, 0, 18), new(-0.14f, 1.12f, -0.37f))),
            Where.Back => (Body, new(Across(-0.5f, sword), new Vector3(sword ? -0.27f : 0.14f, sword ? 1.36f : 0.86f, -0.36f))), Where.BackOther => (Body, new(Across(0.5f, sword), new Vector3(sword ? 0.27f : -0.14f, sword ? 1.36f : 0.86f, -0.42f))),
            Where.BackPole => (Body, new(Turn(0, 0, -6), new(-0.02f, 0.72f, -0.36f))), Where.BackPoleOther => (Body, new(Turn(0, 0, 14), new(0.10f, 0.72f, -0.42f))), Where.BackShield => (Body, new(new Basis(Vector3.Forward, Vector3.Up, Vector3.Right), new(0, 1.05f, -0.30f))),
            // On the right shoulder, beside the head: long things point ahead.
            Where.Shoulder => (Body, new(Turn(0, has.Thing is "plank" or "log" ? 90 : 0, 0).Scaled(Vector3.One * (has.Thing is "plank" or "log" ? 1.35f : 1f)), new(-0.35f, has.Thing is "grain" ? 1.25f : 1.30f, -0.04f))),
            Where.Face => (Head, new(Basis.Identity, Vector3.Zero)), Where.Wrists => (ForearmR, new(Basis.Identity, new(0.10f, -0.30f, 0))), _ => (2, new(Basis.Identity, new(0, -0.16f, 0))),
        };
    }

    // ---- who has what ----

    /// <summary>The model of a tool: "FishSpear" is fish_spear.</summary>
    static readonly string[] Named = Array.ConvertAll(Enum.GetNames<Hold>(), n => { var s = new System.Text.StringBuilder(); foreach (char c in n) { if (char.IsUpper(c) && s.Length > 0) s.Append('_'); s.Append(char.ToLowerInvariant(c)); } return s.ToString(); });
    public static string NameOf(Arm arm) => arm switch { Arm.Spear => "spear", Arm.SwordAndShield => "sword", Arm.Maul => "maul", Arm.Axe => "axe", Arm.Pick => "pick", Arm.Hammer => "hammer", Arm.Bow => "bow", Arm.Longbow => "bow_long", _ => "dagger" };
    public static string NameOf(Ware ware) => ware switch { Ware.Iron => "bar_iron", Ware.Clay => "ore", Ware.Knife => "knife_skinning", Ware.Rod => "fishing_rod", Ware.Shovel => "grain_shovel", Ware.Paddle => "mash_paddle", _ => ware.ToString().ToLowerInvariant() };
    static readonly List<Has> _has = new();
    /// <summary>Everything that shows on somebody. <paramref name="drawn"/>: how far their bow is drawn, 0 to 1, or less than nought once the arrow has gone.</summary>
    public static Has[] Of(Hold hold, Arm inHand, Slung slung, Palm shows, Does does, float drawn = 0, bool lit = false, bool lantern = false)
    {
        _has.Clear(); bool lies = does is Does.Sleep or Does.Fall or Does.Down or Does.Bound or Does.Stocks, sits = does is Does.Sit or Does.Seated or Does.Dine or Does.Chat or Does.Drink or Does.Eat or Does.Warm or Does.Play or Does.Cook;
        if (does == Does.Bound) _has.Add(new("rope_wrists", Where.Wrists)); if ((slung.Marks & Marks.Cloth) != 0) _has.Add(new("face_cloth", Where.Face)); if ((slung.Marks & Marks.Band) != 0) _has.Add(new("arm_band", Where.Band));
        if (shows != Palm.Nothing && !lies) _has.Add(new(shows switch { Palm.Paper => "paper", Palm.Coins => "coins", Palm.Vial => "dose", _ => "bundle" }, Where.Palm));
        if (lit && lantern && !lies) _has.Add(new("lantern", Where.Left));
        if (hold == Hold.TaxBag && !lies && !(lit && lantern)) _has.Add(new(Named[(int)hold], Where.Left));
        else if (hold is not (Hold.None or Hold.TaxBag) && !lies)
        {
            bool pole = hold is Hold.Hoe or Hold.Spade or Hold.Rake or Hold.Scythe or Hold.Crook or Hold.FishSpear or Hold.MashPaddle or Hold.GrainShovel or Hold.StaffLeader or Hold.Fork; bool works = does is Does.Fork or Does.Stab;
            _has.Add(new(Named[(int)hold], hold == Hold.Ledger && !(lit && lantern) ? Where.Left : hold == Hold.Ledger ? Where.Right : hold is >= Hold.Bread and < Hold.Pan ? Where.Morsel : pole ? works && hold is Hold.Fork or Hold.FishSpear && works ? Where.PoleDown : Where.Pole : Where.Right));
            string? other = lit ? null : hold switch { Hold.HammerSmith => "tongs", Hold.Mallet => "chisel", Hold.Quill => "ledger", Hold.KnifeTable => "bread", _ => null }; if (other is not (null or "bread")) _has.Add(new(other, Where.Left));
        }
        if (inHand is Arm.Bow or Arm.Longbow && !lies) { string bow = NameOf(inHand); _has.Add(new(bow, Where.Left)); _has.Add(new($"{bow}_string{(drawn > 0 ? Math.Clamp((int)(drawn * Pulls), 1, Pulls - 1) : 0)}", Where.Left)); _has.Add(new("quiver", Where.Quiver)); }
        if (lies || sits || slung == default) return _has.ToArray();
        if (slung.Bag is >= 1 and <= 5) _has.Add(new("pouch", Where.Pouch));
        if (slung.Bag is 3 or 4 or 7) { _has.Add(new(slung.Bag == 4 ? "backpack_full" : "backpack", Where.Pack)); _has.Add(new("backpack_straps", Where.Strap)); } else if (slung.Bag is 1 or 2 or 6) { _has.Add(new(slung.Bag == 2 ? "satchel_full" : "satchel", Where.Hip)); _has.Add(new("satchel_strap", Where.Strap)); }
        if (slung.Load != Shouldered.Nothing) _has.Add(new(slung.Load switch { Shouldered.Planks => "plank", Shouldered.Logs => "log", Shouldered.Stone => "stone", Shouldered.Blocks => "block", _ => "grain" }, Where.Shoulder));
        bool first = true;
        foreach (var arm in new[] { slung.Back, slung.Other })
        {
            if (arm == Arm.None) continue; if (arm == Arm.Dagger) { _has.Add(new("dagger", Where.Belt)); continue; }
            if (arm == Arm.SwordAndShield) _has.Add(new("shield", Where.BackShield)); if (arm is Arm.Bow or Arm.Longbow) { _has.Add(new(NameOf(arm) + "_string0", first ? Where.Back : Where.BackOther)); if (inHand is not (Arm.Bow or Arm.Longbow)) _has.Add(new("quiver", Where.Quiver)); }
            _has.Add(new(NameOf(arm), arm == Arm.Spear ? first ? Where.BackPole : Where.BackPoleOther : first ? Where.Back : Where.BackOther)); first = false;
        }
        return _has.ToArray();
    }
}
