using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using Looks = LivingWorld.Net.Figure;
namespace LivingWorld.View;

/// <summary>
/// Arrows on their way, and the small things people hold out. The bow itself is in the hand of whoever has one (<see cref="Crowd.Extra"/>).
/// shortcut: an arrow flies its reach; take its end from where the host says it struck.
/// </summary>
public partial class OnlineMain
{
    readonly Dictionary<int, float> _shot = new(); readonly List<(Node3D Arrow, Vector3 Way, float Left)> _arrows = new();
    const int Mine = int.MinValue; const float ArrowSpeed = 45, LooseAt = 0.6f;
    static StandardMaterial3D? _wood;
    /// <summary>The way somebody faces on the ground. Facing turns from +X towards -Z, as the figures do.</summary>
    static Vector3 WayOf(float facing) => new(Mathf.Cos(facing), 0, -Mathf.Sin(facing));

    static MeshInstance3D Stick(Vector3 from, Vector3 to, float thick, Material of)
    {
        var m = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(thick, (to - from).Length(), thick) }, MaterialOverride = of, CastShadow = GeometryInstance3D.ShadowCastingSetting.On };
        m.Position = (from + to) / 2; var up = (to - from).Normalized(); m.Basis = new Basis(new Quaternion(Vector3.Up, up)); return m;
    }

    /// <summary>Told each frame how far somebody with a bow is through a shot: an arrow leaves it at the moment of loosing.</summary>
    void Shoots(int id, Vector3 feet, float facing, float phase, float reach)
    {
        var way = WayOf(facing); if (phase >= LooseAt && _shot.GetValueOrDefault(id) is > 0 and < LooseAt) Loose(feet + way * 0.85f + Vector3.Up * 1.44f, way, reach);
        if (phase > 0) _shot[id] = phase; else _shot.Remove(id);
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
        var way = WayOf(facing); p.Thing.Position = feet + way * 0.66f + new Vector3(-way.Z, 0, way.X) * 0.1f + Vector3.Up * 1.17f; p.Thing.Rotation = new Vector3(0, facing, 0.3f);
        _palmed[id] = (p.Thing, what, Engine.GetProcessFrames());
    }

    /// <summary>Once a frame: arrows fly on, and what is no longer held out is put away.</summary>
    void BowsAndArrows(float delta)
    {
        for (int i = _arrows.Count - 1; i >= 0; i--)
        {
            var (arrow, way, left) = _arrows[i]; float goes = Math.Min(left, ArrowSpeed * delta); arrow.Position += way * goes - Vector3.Up * 0.012f * goes; left -= goes;
            if (left <= 0) { arrow.QueueFree(); _arrows.RemoveAt(i); } else _arrows[i] = (arrow, way, left);
        }
        ulong now = Engine.GetProcessFrames(); List<int>? gone = null;
        foreach (var (id, p) in _palmed) if (p.Frame + 1 < now) { p.Thing.QueueFree(); (gone ??= new()).Add(id); }
        if (gone != null) foreach (int id in gone) _palmed.Remove(id);
    }
}
