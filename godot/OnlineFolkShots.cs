using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// For looking at it without hands: the people of the land close up, oneself among them.
public partial class OnlineMain
{
    bool _poseHood;
    /// <summary>For the pictures only: people in each kind of armour beside whoever is played, drawn as the crowd draws everybody it is told of.</summary>
    void InArmour()
    {
        for (int i = 0; i < 6; i++) _extras.Add(new Crowd.Extra(900 + i, Look.Commoner, Job.None, _me.Feet + new Vector3(0, 0.02f, 0) + new Basis(Vector3.Up, _rig.Yaw) * new Vector3((i < 3 ? i - 3 : i - 2) * 1.25f, 0, 0), _me.Facing, Clip.Idle, i * 0.15f, Worn: Crowd.WornOf(i == 4 ? "Woodcutter" : i == 0 ? "MilitiaSword" : i % 2 == 0 ? "Townsman" : "Townswoman"), Armour: i % 3 + 1));
    }
    async Task AmongFolk(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Shoot(string name) { RenderingServer.RenderLoopEnabled = true; for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await snap(name); RenderingServer.RenderLoopEnabled = false; }
        RenderingServer.RenderLoopEnabled = false; _rig.Zoom(0.22f); await wait(1);
        _me.Face(_me.Feet + new Vector3(Mathf.Sin(_rig.Yaw), 0, Mathf.Cos(_rig.Yaw)) * 4); await wait(1); await Shoot("0-oneself"); GD.Print($"folk: looks {_visit.Stands.Looks} seed {_visit.Stands.Seed}");
        _poseHood = true; await wait(1); await Shoot("0-hood-up"); _rig.Yaw += 1.4f; await wait(1); await Shoot("0-hood-from-the-side"); _poseHood = false; if (OS.GetCmdlineUserArgs().Contains("--only")) return;
        if (OS.GetCmdlineUserArgs().Contains("--armed")) { _visit.Do("arm"); await wait(1.2); await Shoot($"1-armed-{_visit.Stands.Arm}"); _visit.Do("arm"); await wait(1); }
        _rig.Zoom(1.9f); var gone = new System.Collections.Generic.List<Vector3>();
        for (int stop = 0; stop < 3; stop++)
        {
            // To wherever the most people are together, by the lanes.
            if (stop == 0 && _frame!.Works.Where(w => w.Plan == "well").Select(w => w.Place.At).OrderBy(p => Map.Distance(p, MyPoint)).FirstOrDefault() is { X: not 0 } well)
                for (int i = 0; i < 900 && Map.Distance(well, MyPoint) > 5; i++) { if (i % 8 == 0) { var way = Round(MyPoint, well); _me.Goal = Main.V(way.Count == 0 ? well : way[Math.Min(way.Count - 1, 2)]); } await wait(0.1); }
            if (stop > 0) for (int i = 0; i < 700; i++)
            {
                var all = _folkSeen.Values.Where(b => b.Placed && !b.Is.Beast && !b.Is.Troll && b.Is.Up < 0.3 && b.Is.Does is (Does.Walk or Does.Fork or Does.Hammer or Does.Chop or Does.Talk or Does.Serve or Does.Stand) && b.Shown.DistanceTo(_me.Feet) > 0.5f && !gone.Any(g => g.DistanceTo(b.Shown) < 25)).Select(b => b.Shown).ToList(); if (all.Count == 0) { await wait(0.1); continue; }
                var to = all.OrderByDescending(a => all.Count(o => o.DistanceTo(a) < 14) * 6 - a.DistanceTo(_me.Feet) * 0.04f).First(); if (to.DistanceTo(_me.Feet) < 4) break;
                if (i % 8 == 0) { var way = Round(MyPoint, new Point(to.X, -to.Z)); _me.Goal = to.DistanceTo(_me.Feet) < 6 || way.Count == 0 ? to : Main.V(way[Math.Min(way.Count - 1, 2)]); }
                await wait(0.1);
            }
            _me.Goal = null; gone.Add(_me.Feet); await wait(0.6); await Shoot($"{2 + stop}-among-them"); _rig.Yaw += 1.6f; _hud.Visible = false; await wait(0.8); await Shoot($"{2 + stop}-from-the-side"); GD.Print($"folk: stop {stop}, {_folkSeen.Values.Count(b => b.Shown.DistanceTo(_me.Feet) < 12)} within 12 m");
        }
        GD.Print($"folk: {_folkSeen.Count} seen, {_crowd.RoundCount} near");
    }
}
