using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
namespace LivingWorld.View;

// For looking over the models of the dark things without hands: they stand in the open and move, beside people and a wolf for size.
// Only the picture run does this; nothing in the game puts one there yet.
public partial class OnlineMain
{
    async Task DarkThings(Func<double, Task> wait, Func<string, Task> snap)
    {
        RenderingServer.RenderLoopEnabled = false; _hud.Visible = false; double noon = _frame!.Day * 24.0; for (double h = noon; h < noon + 24 * World.DaysPerYear && _poseSky == null; h += 0.5) { var sky = LivingWorld.Sim.Sky.At(_visit.Seed, MyPoint, h); if (h % 24 is > 9 and < 15 && sky.Cloud < 0.15 && sky.Rain <= 0 && sky.Frost <= 0) _poseSky = h; }
        var spot = MyPoint; double best = -1; for (int i = 0; i < 4000; i++) { double round = i * 2.4, off = 2.2 * Math.Sqrt(i); var p = new Point(MyPoint.X + Math.Cos(round) * off, MyPoint.Y + Math.Sin(round) * off); double free = 60; foreach (var h in _frame.Homes) free = Math.Min(free, Map.Distance(h.Place.At, p) - 3); if (free > best) { best = free; spot = p; } if (best >= 45) break; }
        var stage = Main.V(spot); _tour = stage + Vector3.Up * 0.9f; _rig.Pitch = 22; _rig.GoalDist = 12.5f; await wait(2);
        var right = new Vector3(Mathf.Cos(_rig.Yaw), 0, -Mathf.Sin(_rig.Yaw)); var back = new Vector3(Mathf.Sin(_rig.Yaw), 0, Mathf.Cos(_rig.Yaw)); float toUs = Mathf.Atan2(-back.Z, back.X);
        var up = new List<Node3D>();
        void Stands(string set, string name, float x, float z, float turned, Clip clip, float phase, float frost = 0, float size = 1)
        {
            var f = Figures.Load(set, name, 1); if (frost > 0) f.Material.SetShaderParameter("frost", frost);
            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = f.Mesh, InstanceCount = 1 };
            many.SetInstanceTransform(0, new Transform3D(new Basis(Vector3.Up, toUs + turned).Scaled(Vector3.One * size), stage + right * x - back * z));
            many.SetInstanceColor(0, new Color(0.45f, 0.34f, 0.25f)); var moving = Crowd.Moving(clip, phase); many.SetInstanceCustomData(0, new Color(moving.X, moving.Y, moving.Z, moving.W));
            var on = new MultiMeshInstance3D { Multimesh = many, MaterialOverride = f.Material, ExtraCullMargin = 3 + Rise.Most }; AddChild(on); up.Add(on);
        }
        async Task Shot(string name) { await wait(0.4); await snap(name); foreach (var n in up) n.QueueFree(); up.Clear(); }
        foreach (var (turned, name) in new[] { (-0.35f, "1-standing"), (1.35f, "2-from-the-side") })
        {
            Stands(Figures.Folk, "townsman", -4.3f, 0, turned, Clip.Idle, 0); Stands(Figures.Dark, "goblin", -3.1f, 0, turned, Clip.Idle, 0); Stands(Figures.Dark, "goblin_2", -2.1f, 0, turned, Clip.Idle, 0.4f); Stands(Figures.Dark, "goblin_3", -1.1f, 0, turned, Clip.Idle, 0.7f);
            Stands(Figures.Dark, "vampire", 0.2f, 0, turned, Clip.Idle, 0); Stands(Figures.Dark, "vampire_woman", 1.4f, 0, turned, Clip.Idle, 0.5f); Stands(Figures.Dark, "werewolf", 2.9f, 0, turned, Clip.Idle, 0); Stands(Figures.Dark, "bear", 4.8f, 0.4f, turned, Clip.Idle, 0);
            Stands(Figures.Jointed, "wolf", 3.9f, -1.4f, turned, Clip.Idle, 0);
            await Shot(name);
        }
        Stands(Figures.Dark, "goblin", -3.4f, 0, 1.3f, Clip.Run, 0.2f); Stands(Figures.Dark, "goblin_2", -2.0f, 0, 1.3f, Clip.Attack, 0.5f); Stands(Figures.Dark, "vampire", -0.5f, 0, 1.3f, Clip.Walk, 0.25f); Stands(Figures.Dark, "werewolf", 1.3f, 0, 1.3f, Clip.Run, 0.3f); Stands(Figures.Dark, "bear", 3.8f, 0, 1.45f, Clip.Walk, 0.3f); await Shot("3-moving");
        _rig.GoalDist = 6f; await wait(1.5);
        Stands(Figures.Dark, "goblin", -1.9f, 0, -0.3f, Clip.Idle, 0); Stands(Figures.Dark, "vampire", -0.7f, 0, -0.2f, Clip.Idle, 0); Stands(Figures.Dark, "werewolf", 0.8f, 0, -0.2f, Clip.Idle, 0); Stands(Figures.Dark, "bear", 2.6f, 0.3f, -0.7f, Clip.Idle, 0); await Shot("4-close");
        Stands(Figures.Folk, "townsman", -1.4f, 0, -0.3f, Clip.Idle, 0); Stands(Figures.Folk, "townsman", 0, 0, -0.3f, Clip.Idle, 0, 0.55f); Stands(Figures.Folk, "townsman", 1.4f, 0, -0.3f, Clip.Idle, 0, 1f); await Shot("5-freezing");
        _tour = null; _poseSky = null;
    }
}
