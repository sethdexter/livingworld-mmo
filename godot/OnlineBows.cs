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
    readonly Dictionary<int, BowSeen> _bows = new(); readonly List<(Node3D Arrow, Vector3 Way, float Left)> _arrows = new();
    const int MyBow = int.MinValue; const float ArrowSpeed = 45, LooseAt = 0.6f;
    static StandardMaterial3D? _wood, _cord;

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
        if (!_bows.TryGetValue(id, out var b) || b.Long != longbow) { b?.Bow.QueueFree(); _bows[id] = b = MakeBow(longbow); }
        b.Frame = Engine.GetProcessFrames(); var way = new Vector3(Mathf.Cos(facing), 0, Mathf.Sin(facing)); var side = new Vector3(-way.Z, 0, way.X);
        b.Bow.Visible = true; b.Bow.Rotation = new Vector3(0, -facing, shooting ? 0 : 0.5f);
        b.Bow.Position = shooting ? feet + way * 0.55f + Vector3.Up * 1.25f : feet - side * 0.32f + way * 0.1f + Vector3.Up * 0.85f;
        // Drawn, the string comes back to the cheek; loosed, it snaps straight.
        float pull = shooting && phase < LooseAt ? Mathf.Clamp(phase / LooseAt, 0, 1) * 0.3f : 0; b.String.Position = new Vector3(-pull, 0, 0);
        if (shooting && b.Last < LooseAt && phase >= LooseAt) Loose(feet + way * 0.6f + Vector3.Up * 1.3f, way, reach);
        b.Last = shooting ? phase : 0;
    }

    void Loose(Vector3 from, Vector3 way, float reach)
    {
        _wood ??= new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.24f, 0.13f), Roughness = 0.9f };
        var arrow = new Node3D(); arrow.AddChild(Stick(new Vector3(-0.35f, 0, 0), new Vector3(0.35f, 0, 0), 0.02f, _wood)); AddChild(arrow);
        arrow.Position = from; arrow.Rotation = new Vector3(0, -Mathf.Atan2(way.Z, way.X), 0); _arrows.Add((arrow, way, reach));
    }

    readonly Dictionary<int, (Node3D Thing, Palm What, ulong Frame)> _palmed = new(); static StandardMaterial3D? _sheet, _gold, _glass;
    /// <summary>Shows the small thing somebody holds out this frame: a paper, a few coins, a vial.</summary>
    void ShowInHand(int id, Palm what, Vector3 feet, float facing)
    {
        if (!_palmed.TryGetValue(id, out var p) || p.What != what)
        {
            p.Thing?.QueueFree(); _sheet ??= new StandardMaterial3D { AlbedoColor = new Color(0.93f, 0.89f, 0.76f), Roughness = 1 }; _gold ??= new StandardMaterial3D { AlbedoColor = new Color(0.9f, 0.72f, 0.2f), Metallic = 0.8f, Roughness = 0.4f }; _glass ??= new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.5f, 0.3f), Roughness = 0.2f };
            var size = what switch { Palm.Paper => new Vector3(0.34f, 0.02f, 0.26f), Palm.Coins => new Vector3(0.12f, 0.05f, 0.12f), _ => new Vector3(0.07f, 0.16f, 0.07f) };
            var thing = new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = what switch { Palm.Paper => _sheet, Palm.Coins => _gold, _ => _glass } }; AddChild(thing); p = (thing, what, 0);
        }
        var way = new Vector3(Mathf.Cos(facing), 0, Mathf.Sin(facing)); p.Thing.Position = feet + way * 0.8f + Vector3.Up * 1.2f; p.Thing.Rotation = new Vector3(0, -facing, 0.5f);
        _palmed[id] = (p.Thing, what, Engine.GetProcessFrames());
    }

    /// <summary>Once a frame: arrows fly on, and the bows of those no longer seen with one are put away.</summary>
    void BowsAndArrows(float delta)
    {
        for (int i = _arrows.Count - 1; i >= 0; i--)
        {
            var (arrow, way, left) = _arrows[i]; float goes = Math.Min(left, ArrowSpeed * delta); arrow.Position += way * goes - Vector3.Up * 0.012f * goes; left -= goes;
            if (left <= 0) { arrow.QueueFree(); _arrows.RemoveAt(i); } else _arrows[i] = (arrow, way, left);
        }
        ulong now = Engine.GetProcessFrames(); List<int>? gone = null;
        foreach (var (id, b) in _bows) if (b.Frame + 1 < now) { b.Bow.QueueFree(); (gone ??= new()).Add(id); }
        if (gone != null) foreach (int id in gone) _bows.Remove(id);
        gone = null; foreach (var (id, p) in _palmed) if (p.Frame + 1 < now) { p.Thing.QueueFree(); (gone ??= new()).Add(id); }
        if (gone != null) foreach (int id in gone) _palmed.Remove(id);
    }
}
