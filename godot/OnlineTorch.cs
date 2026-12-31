using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// The light of torches: the player's own, and those of whoever is nearest. The torch itself is part of the figure (Figures.cs, figure.gdshader),
// so everybody's is seen however far off they are; only the nearest few light the ground.
public partial class OnlineMain
{
    const int TorchLights = 6; readonly List<OmniLight3D> _torchLights = new(); bool _lit; readonly List<(Vector3 At, int Id, float Far, bool Lantern)> _torchesLit = new();

    void Lights(Vector3 feet, float facing, int id, bool lantern = false)
    {
        var way = WayOf(facing); var left = new Vector3(-Mathf.Sin(facing), 0, -Mathf.Cos(facing));
        _torchesLit.Add((lantern ? feet + way * 0.35f + left * 0.6f + Vector3.Up * 1.2f : feet + way * 0.65f + left * 0.45f + Vector3.Up * 1.85f, id, id == MyBow ? -1 : feet.DistanceSquaredTo(_me.Feet), lantern));
    }
    /// <summary>Once a frame, when everybody in sight has been gone through.</summary>
    void Torches()
    {
        if (_lit) Lights(_me.Feet, _me.Facing, MyBow, _visit.Stands.Lantern); _torchesLit.Sort((a, b) => a.Far.CompareTo(b.Far)); int n = Math.Min(_torchesLit.Count, TorchLights);
        while (_torchLights.Count < n) { var l = new OmniLight3D { LightColor = new Color(1f, 0.56f, 0.24f), OmniAttenuation = 1.1f, LightSpecular = 0.2f, ShadowEnabled = false }; AddChild(l); _torchLights.Add(l); }
        for (int i = 0; i < _torchLights.Count; i++)
        {
            var l = _torchLights[i]; l.Visible = i < n; if (i >= n) continue; var (at, id, _, lantern) = _torchesLit[i]; float t = (float)_time * 9 + (id & 1023) * 1.7f, flicker = 1 + 0.07f * Mathf.Sin(t) + 0.05f * Mathf.Sin(t * 2.3f);
            l.Position = Rise.Up(at); l.OmniRange = lantern ? 13 : 16; l.LightColor = lantern ? new Color(1f, 0.68f, 0.36f) : new Color(1f, 0.56f, 0.24f); l.LightEnergy = (lantern ? 8f * (1 + (flicker - 1) * 0.25f) : 7f * flicker) * (1 - 0.85f * _rig.Day);      // a candle behind horn burns smaller than a torch, and steadier
        }
        _torchesLit.Clear();
    }

    /// <summary>For looking at it without hands: a torch lit in the dark, standing and walking, and whoever of the land goes about with one.</summary>
    async System.Threading.Tasks.Task ByTorchlight(Func<double, System.Threading.Tasks.Task> wait, Func<string, System.Threading.Tasks.Task> snap)
    {
        async System.Threading.Tasks.Task Shoot(string name) => await snap(name);
        RenderingServer.RenderLoopEnabled = false; _rig.Zoom(0.4f); await wait(1); await Shoot("1-dark"); _visit.Do("torch"); await wait(1.5); GD.Print($"torch: lit {_visit.Stands.Torch}, told '{string.Join(" / ", _told)}'"); await Shoot("2-lit"); _rig.Zoom(0.45f); await wait(0.6); await Shoot("2-near"); _rig.Zoom(1 / 0.45f);
        _me.Goal = _me.Feet + new Vector3(7, 0, 5); await wait(1.3); await Shoot("3-walking"); _me.Goal = null; _rig.Zoom(2.5f);
        // Up to whoever has one, as long as it takes to meet somebody.
        for (int i = 0, shot = 0; i < 500 && shot < 3; i++)
        {
            var near = _visit.About.Values.Where(q => q.Lit).OrderBy(q => q.Lantern ? 0 : 1).ThenBy(q => Map.Distance(new(q.X, q.Y), MyPoint)).Cast<Seen?>().FirstOrDefault(); if (i % 50 == 0) GD.Print($"torch: {_visit.About.Values.Count(q => q.Lit)} in sight carry a light, {_visit.About.Values.Count(q => q.Lantern)} of them a lantern, of {_visit.About.Count}");
            if (near is not { } to) { await wait(0.5); continue; } var at = new Point(to.X, to.Y); double far = Map.Distance(at, MyPoint); if (far < 7) { _me.Goal = null; await Shoot($"4-others-{++shot}"); await wait(1.5); continue; }
            var way = Round(MyPoint, at); _me.Goal = Main.V(way.Count == 0 || far < 6 ? at : way[0]); await wait(0.2);
        }
    }
}
