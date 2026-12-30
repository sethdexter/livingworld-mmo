using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using Looks = LivingWorld.Net.Figure;
namespace LivingWorld.View;

/// <summary>Arrows as things to see, each on its way and stuck where it struck. The bow itself is in the hand with everything else held (Things.Of).</summary>
public partial class OnlineMain
{
    readonly Dictionary<int, float> _drew = new(); readonly List<(Node3D Arrow, Vector3 Way, float Left, bool Sticks)> _arrows = new(); readonly List<(Node3D Arrow, float Left)> _stuck = new();
    const int MyBow = int.MinValue; const float ArrowSpeed = 45, LooseAt = 0.6f;
    /// <summary>The way somebody faces, as a step on the ground. The angle runs from east round by north, and north is -Z here, as in Player.Face.</summary>
    static Vector3 WayOf(float facing) => new(Mathf.Cos(facing), 0, -Mathf.Sin(facing));

    /// <summary>A thing out of the game's file of things, as it lies: painted as the people are.</summary>
    static MeshInstance3D Item(string thing, Vector3 at, float turned = 0, float size = 1, Color? tint = null, float glow = 0) => new() { Mesh = Things.Lying(thing), MaterialOverride = Things.Paint(tint, glow), Position = at, Rotation = new Vector3(0, turned, 0), Scale = Vector3.One * size };

    /// <summary>How far somebody's bow is drawn this frame, 0 to 1. An arrow leaves it at the moment of loosing. One first seen when the arrow has already gone does not loose it again.</summary>
    float Draws(int id, Vector3 feet, float facing, bool shooting, float phase, float reach)
    {
        if (!_drew.TryGetValue(id, out float last)) last = shooting ? phase : 0; var way = WayOf(facing);
        if (shooting && last < LooseAt && phase >= LooseAt) Loose(id, feet + way * 0.6f + Vector3.Up * 1.3f, way, reach);
        _drew[id] = shooting ? phase : 0; return shooting && phase < LooseAt ? Mathf.Clamp(phase / LooseAt, 0.05f, 1) : 0;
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
        var arrow = new Node3D(); arrow.AddChild(Item("arrow", Vector3.Zero, Mathf.Pi / 2)); AddChild(arrow);
        arrow.Position = Rise.Up(from); arrow.Rotation = new Vector3(0, Mathf.Atan2(-way.Z, way.X), 0); _arrows.Add((arrow, way, flies, sticks));
    }

    /// <summary>Once a frame: arrows fly on and those stuck fast are taken away in time.</summary>
    void BowsAndArrows(float delta)
    {
        for (int i = _arrows.Count - 1; i >= 0; i--)
        {
            var (arrow, way, left, sticks) = _arrows[i]; float goes = Math.Min(left, ArrowSpeed * delta); float ground = Rise.At(arrow.Position); arrow.Position += way * goes - Vector3.Up * 0.012f * goes; arrow.Position += Vector3.Up * (Rise.At(arrow.Position) - ground); left -= goes;
            if (left > 0) _arrows[i] = (arrow, way, left, sticks); else { _arrows.RemoveAt(i); if (sticks) _stuck.Add((arrow, 8)); else arrow.QueueFree(); }
        }
        // One that struck wood or stone stays in it for a few breaths.
        for (int i = _stuck.Count - 1; i >= 0; i--) { var (arrow, left) = _stuck[i]; if (left - delta > 0) _stuck[i] = (arrow, left - delta); else { arrow.QueueFree(); _stuck.RemoveAt(i); } }
    }
}
