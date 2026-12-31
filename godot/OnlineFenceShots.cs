using Godot;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// For looking at fences without hands: a village's palisade and gateway, near and far, in summer and in snow, and every fence of the build panel put up side by side (the host needs --free-building yes). Only the picture run does this.
public partial class OnlineMain
{
    async Task ByTheFence(Func<double, Task> wait, Func<string, Task> snap)
    {
        _hud.Visible = false; double year = _frame!.Day / World.DaysPerYear * World.DaysPerYear * 24.0; var here = MyPoint;
        double? When(double from, double to) { for (double h = year + from * 24; h < year + to * 24; h += 0.5) if (h % 24 is > 9 and < 15 && LivingWorld.Sim.Sky.At(_visit.Seed, here, h) is { Cloud: < 0.4f, Rain: 0, Drought: 0 }) return h; return null; }
        async Task Shows(Vector3 at, string name, float dist, float pitch, double? hour, float yaw) { if (hour is not { } h) { GD.PrintErr($"fences: no hour for {name}"); return; } _tour = at + Vector3.Up * 1.4f; _rig.Yaw = yaw; _rig.GoalDist = dist; _rig.Pitch = pitch; _poseSky = h; _wet = 0; _land.Shown = (int)(h / 24) % World.DaysPerYear / 30; await wait(2.2); await snap(name); }
        var summer = When(35, 60); var winter = When(108, 120) ?? When(100, 120);
        // The five fences and a gate, in a row on the nearest ground that will take them.
        bool rest = !OS.GetCmdlineUserArgs().Contains("--bridge");
        string[] row = { "fence_plank", "fence_plank", "fence_rail", "fence_rail", "fence_gate", "fence_wattle", "fence_wattle", "palisade_log" }; int Stands() => _visit.Built.Values.Sum(b => b.Lot.Pieces.Count); Vector3? yard = null;
        for (int ring = 2; rest && ring <= 5 && yard == null; ring++) foreach (var (dx, dy) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
        {
            double cx = Math.Floor(here.X / 2) * 2 + 1 + dx * ring * 2 - 8, z = Math.Floor(here.Y / 2) * 2 + dy * ring * 2; int had = Stands();
            for (int i = 0; i < row.Length; i++) { _visit.PutUp(_visit.Who, row[i], (float)(cx + 2 * i), (float)-z, 0, 0); await wait(0.12); } await wait(0.6);
            GD.PrintErr($"fences: {Stands() - had} of {row.Length} up, told '{_told.LastOrDefault()}'"); if (Stands() - had >= 4) { yard = new Vector3((float)cx + 7, 0, (float)-z); break; }
        }
        if (yard is { } at) { await Shows(at, "1-yard-fences", 13, 20, summer, 0); await Shows(at + new Vector3(-3, -0.6f, 0), "2-yard-fences-close", 6.5f, 14, summer, 0.3f); await Shows(at, "3-from-behind", 13, 20, summer, Mathf.Pi); }
        if (rest) if (_frame.Gates.OrderByDescending(g => g.Stone).ThenBy(g => Map.Distance(g.At, here)).Select(g => (Gate?)g).FirstOrDefault() is { } gate)
        {
            var g = Main.V(gate.At); float yaw = (float)gate.Facing + Mathf.Pi / 2; await Shows(g, "4-gateway", 17, 16, summer, yaw + 0.5f); await Shows(g, "5-gateway-other-side", 17, 16, summer, yaw + Mathf.Pi + 0.4f); await Shows(g, "6-wall-from-above", 75, 40, summer, yaw + 0.5f); await Shows(g, "7-wall-in-snow", 26, 24, winter, yaw + 0.5f);
        }
        else GD.PrintErr("fences: no village has a wall yet");
        if (_frame.Crossings.Length == 0) { GD.PrintErr("fences: no bridge yet"); return; }
        var over = _frame.Crossings.MinBy(b => Map.Distance(b.A, here)); Vector3 from = Main.V(over.A), to = Main.V(over.B), mid = (from + to) / 2, step = (to - from).Normalized(); float along = Mathf.Atan2(-step.X, -step.Z);
        for (int i = 0; i < 3; i++) _poseThings.Add(new Crowd.Extra(900 + i, Look.Commoner, Job.None, mid + step * (i * 2.2f - 2) + new Vector3(step.Z, 0, -step.X) * (i - 1) * 0.8f, along, Clip.Walk, i * 0.3f));
        await Shows(from, "c-bridge-near-bank", 16, 22, summer, along + 0.7f); await Shows(to, "d-bridge-far-bank", 16, 22, summer, along + Mathf.Pi + 0.7f);
        await Shows(mid, "8-bridge", 19, 18, summer, along + 1.1f); await Shows(mid, "9-bridge-end-on", 9, 14, summer, along + 0.25f); await Shows(mid, "a-bridge-low", 24, 11, summer, along + Mathf.Pi / 2); await Shows(mid, "b-bridge-in-snow", 30, 28, winter, along + 0.8f); _poseThings.Clear();
    }
}
