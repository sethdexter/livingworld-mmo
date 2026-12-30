using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using Looks = LivingWorld.Net.Figure;
namespace LivingWorld.View;

/// <summary>
/// Bows and arrows as things to see: the bow in the hand of whoever carries one, the player or anybody in sight, and each arrow on
/// its way.
/// shortcut: the bow is a shape made here and stands before the body, not in the fingers; give the figures a bow of their own (a tool_l
/// node) when the art has one, and take the arrow's end from where the host says it struck.
/// </summary>
public partial class OnlineMain
{
    sealed class BowSeen { public Node3D Bow = null!; public MeshInstance3D String = null!; public ulong Frame; public float Last; public bool Long; }
    readonly Dictionary<int, BowSeen> _bows = new(); readonly List<(Node3D Arrow, Vector3 Way, float Left, bool Sticks)> _arrows = new(); readonly List<(Node3D Arrow, float Left)> _stuck = new();
    const int MyBow = int.MinValue; const float ArrowSpeed = 45, LooseAt = 0.6f;
    static StandardMaterial3D? _wood, _cord;
    /// <summary>The way somebody faces, as a step on the ground. The angle runs from east round by north, and north is -Z here, as in Player.Face.</summary>
    static Vector3 WayOf(float facing) => new(Mathf.Cos(facing), 0, -Mathf.Sin(facing));

    static MeshInstance3D Stick(Vector3 from, Vector3 to, float thick, Material of)
    {
        var m = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(thick, (to - from).Length(), thick) }, MaterialOverride = of, CastShadow = GeometryInstance3D.ShadowCastingSetting.On };
        m.Position = (from + to) / 2; var up = (to - from).Normalized(); m.Basis = new Basis(new Quaternion(Vector3.Up, up)); return m;
    }

    BowSeen MakeBow(bool longbow)
    {
        _wood ??= new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.24f, 0.13f), Roughness = 0.9f }; _cord ??= new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.82f, 0.7f), Roughness = 1 };
        float half = longbow ? 0.85f : 0.55f, belly = longbow ? 0.22f : 0.18f; var bow = new Node3D();
        // The stave bends away from the archer (+X is the way they face); the string runs straight between its tips.
        Vector3 P(float t) => new(belly * (1 - t * t), t * half, 0);
        for (int i = -4; i < 4; i++) bow.AddChild(Stick(P(i / 4f), P((i + 1) / 4f), 0.05f, _wood));
        var cord = Stick(P(-1), P(1), 0.012f, _cord); bow.AddChild(cord); AddChild(bow); return new BowSeen { Bow = bow, String = cord, Long = longbow };
    }

    /// <summary>Shows somebody's bow this frame: held low at the side, or raised and drawn while they shoot. An arrow leaves it at the moment of loosing.</summary>
    void ShowBow(int id, bool longbow, Vector3 feet, float facing, bool shooting, float phase, float reach)
    {
        // One first seen when the arrow has already gone does not loose it again.
        if (!_bows.TryGetValue(id, out var b) || b.Long != longbow) { b?.Bow.QueueFree(); _bows[id] = b = MakeBow(longbow); b.Last = shooting ? phase : 0; }
        b.Frame = Engine.GetProcessFrames(); var way = WayOf(facing); var side = new Vector3(-way.Z, 0, way.X);
        b.Bow.Visible = true; b.Bow.Rotation = new Vector3(0, facing, shooting ? 0 : 0.5f);
        b.Bow.Position = shooting ? feet + way * 0.55f + Vector3.Up * 1.25f : feet - side * 0.32f + way * 0.1f + Vector3.Up * 0.85f; b.Bow.Position = Rise.Up(b.Bow.Position);
        // Drawn, the string comes back to the cheek; loosed, it snaps straight.
        float pull = shooting && phase < LooseAt ? Mathf.Clamp(phase / LooseAt, 0, 1) * 0.3f : 0; b.String.Position = new Vector3(-pull, 0, 0);
        if (shooting && b.Last < LooseAt && phase >= LooseAt) Loose(id, feet + way * 0.6f + Vector3.Up * 1.3f, way, reach);
        b.Last = shooting ? phase : 0;
    }

    /// <summary>
    /// An arrow leaves the bow. It flies until it meets a wall, a palisade or a stall, where it sticks for a while, or somebody
    /// standing in its line, or the end of its reach.
    /// shortcut: where it ends is worked out here from what this game sees, not told by the server, so two players can see it end
    /// a step apart and it never sticks in a body; send the end with the shot when that matters.
    /// </summary>
    void Loose(int by, Vector3 from, Vector3 way, float reach)
    {
        float flies = reach; bool sticks = false;
        var ray = PhysicsRayQueryParameters3D.Create(from, from + way * reach); ray.CollisionMask = Kit.WallLayer;
        if (GetWorld3D().DirectSpaceState.IntersectRay(ray) is { Count: > 0 } met) { flies = from.DistanceTo((Vector3)met["position"]); sticks = true; }
        void Meets(Vector3 at) { var to = at - from; to.Y = 0; float along = to.Dot(way); if (along > 0.3f && along < flies && (to - way * along).Length() < 0.45f) { flies = along; sticks = false; } }
        foreach (var (id, body) in _folkSeen) if (id != by && body.Is.Does is not (Does.Fall or Does.Down or Does.Sleep)) Meets(body.Shown);
        if (by != MyBow) Meets(_me.Feet);
        _wood ??= new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.24f, 0.13f), Roughness = 0.9f };
        var arrow = new Node3D(); arrow.AddChild(Stick(new Vector3(-0.35f, 0, 0), new Vector3(0.35f, 0, 0), 0.02f, _wood)); AddChild(arrow);
        arrow.Position = Rise.Up(from); arrow.Rotation = new Vector3(0, Mathf.Atan2(-way.Z, way.X), 0); _arrows.Add((arrow, way, flies, sticks));
    }

    readonly Dictionary<int, (Node3D Thing, Palm What, ulong Frame)> _palmed = new(); static StandardMaterial3D? _sheet, _gold, _glass;
    /// <summary>Shows the small thing somebody holds out this frame: a paper, a few coins, a vial.</summary>
    void ShowInHand(int id, Palm what, Vector3 feet, float facing)
    {
        if (!_palmed.TryGetValue(id, out var p) || p.What != what)
        {
            p.Thing?.QueueFree(); _sheet ??= new StandardMaterial3D { AlbedoColor = new Color(0.93f, 0.89f, 0.76f), Roughness = 1 }; _gold ??= new StandardMaterial3D { AlbedoColor = new Color(0.9f, 0.72f, 0.2f), Metallic = 0.8f, Roughness = 0.4f }; _glass ??= new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.5f, 0.3f), Roughness = 0.2f };
            if (what == Palm.Coins || what == Palm.Goods) { var held = what == Palm.Coins ? Coins() : Bundle(); AddChild(held); p = (held, what, 0); goto shown; }
            var size = what switch { Palm.Paper => new Vector3(0.34f, 0.02f, 0.26f), Palm.Coins => new Vector3(0.12f, 0.05f, 0.12f), _ => new Vector3(0.07f, 0.16f, 0.07f) };
            var thing = new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = what switch { Palm.Paper => _sheet, Palm.Coins => _gold, _ => _glass } }; AddChild(thing); p = (thing, what, 0); shown: ;
        }
        p.Thing.Position = Rise.Up(feet + WayOf(facing) * 0.8f + Vector3.Up * 1.2f); p.Thing.Rotation = new Vector3(0, facing, 0.5f);
        _palmed[id] = (p.Thing, what, Engine.GetProcessFrames());
    }

    static StandardMaterial3D? _silver, _cloth, _string;
    /// <summary>A palmful of struck silver: three small stacks and a loose one.</summary>
    static Node3D Coins()
    {
        _silver ??= new StandardMaterial3D { AlbedoColor = new Color(0.82f, 0.82f, 0.86f), Metallic = 0.7f, Roughness = 0.35f }; var all = new Node3D();
        foreach (var (x, z, n) in new[] { (0f, 0f, 5), (0.09f, 0.03f, 3), (0.02f, 0.1f, 4), (-0.09f, 0.04f, 1) }) for (int i = 0; i < n; i++) all.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.045f, BottomRadius = 0.045f, Height = 0.012f, RadialSegments = 12 }, MaterialOverride = _silver, Position = new Vector3(x + 0.004f * (i % 2), 0.016f * i, z) }); return all;
    }
    /// <summary>Goods handed over: a folded length of cloth, tied.</summary>
    static Node3D Bundle()
    {
        _cloth ??= new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.27f, 0.2f), Roughness = 1 }; _string ??= new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.72f, 0.5f), Roughness = 1 }; var all = new Node3D();
        void Box(Vector3 size, Vector3 at, StandardMaterial3D of) => all.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = of, Position = at });
        Box(new(0.42f, 0.07f, 0.3f), Vector3.Zero, _cloth); Box(new(0.4f, 0.06f, 0.28f), new(0.01f, 0.065f, 0), _cloth); Box(new(0.44f, 0.15f, 0.025f), new(0, 0.03f, 0), _string); Box(new(0.025f, 0.15f, 0.32f), new(0, 0.03f, 0), _string); return all;
    }

    /// <summary>Once a frame: arrows fly on and those stuck fast are taken away in time, and the bows of those no longer seen with one are put away.</summary>
    void BowsAndArrows(float delta)
    {
        for (int i = _arrows.Count - 1; i >= 0; i--)
        {
            var (arrow, way, left, sticks) = _arrows[i]; float goes = Math.Min(left, ArrowSpeed * delta); float ground = Rise.At(arrow.Position); arrow.Position += way * goes - Vector3.Up * 0.012f * goes; arrow.Position += Vector3.Up * (Rise.At(arrow.Position) - ground); left -= goes;
            if (left > 0) _arrows[i] = (arrow, way, left, sticks); else { _arrows.RemoveAt(i); if (sticks) _stuck.Add((arrow, 8)); else arrow.QueueFree(); }
        }
        // One that struck wood or stone stays in it for a few breaths.
        for (int i = _stuck.Count - 1; i >= 0; i--) { var (arrow, left) = _stuck[i]; if (left - delta > 0) _stuck[i] = (arrow, left - delta); else { arrow.QueueFree(); _stuck.RemoveAt(i); } }
        ulong now = Engine.GetProcessFrames(); List<int>? gone = null;
        foreach (var (id, b) in _bows) if (b.Frame + 1 < now) { b.Bow.QueueFree(); (gone ??= new()).Add(id); }
        if (gone != null) foreach (int id in gone) _bows.Remove(id);
        gone = null; foreach (var (id, p) in _palmed) if (p.Frame + 1 < now) { p.Thing.QueueFree(); (gone ??= new()).Add(id); }
        if (gone != null) foreach (int id in gone) _palmed.Remove(id);
    }
}
