using Godot;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// For looking at water without hands: a river, a brook, a quick stream in the hills and the sea, near and far, twice over so that it can be seen to move, and in winter. Only the picture run does this.
public partial class OnlineMain
{
    async Task ByTheWater(Func<double, Task> wait, Func<string, Task> snap)
    {
        _hud.Visible = false; var land = _visit.Land; double year = _frame!.Day / World.DaysPerYear * World.DaysPerYear * 24.0; var here = MyPoint; const int side = LivingWorld.Sim.Land.Side;
        double? When(double from, double to) { for (double h = year + from * 24; h < year + to * 24; h += 0.5) if (h % 24 is > 9 and < 15 && LivingWorld.Sim.Sky.At(_visit.Seed, here, h) is { Cloud: < 0.3f, Rain: 0, Drought: 0 }) return h; return null; }
        Vector3? Wet(Terrain kind, Func<int, bool> so)
        {
            const int cell = LivingWorld.Sim.Land.Cell; const float corner = LivingWorld.Sim.Land.Corner; Vector3? best = null; double least = 1e9;
            for (int y = 5; y < side - 5; y++) for (int x = 5; x < side - 5; x++) { int c = y * side + x; if (land.Kind[c] != kind || !so(c)) continue; var p = new Point(corner + (x + 0.5) * cell, corner + (y + 0.5) * cell); double far = Map.Distance(p, here); if (far < least) (least, best) = (far, Main.V(p)); }
            return best;
        }
        bool Open(int c) => Enumerable.Range(1, 3).All(k => land.Trees[c - k * side] < 40);
        async Task Shows(Vector3? at, string name, float dist, float pitch, double? hour, float yaw = 0) { if (at is not { } p || hour is not { } h) { GD.PrintErr($"water: nothing for {name}"); return; } _tour = p + Vector3.Up; _rig.Yaw = yaw; _rig.GoalDist = dist; _rig.Pitch = pitch; _poseSky = h; _wet = 0; _land.Shown = (int)(h / 24) % World.DaysPerYear / 30; await wait(2.5); await snap(name); }
        var river = Wet(Terrain.River, Open); var brook = Wet(Terrain.Brook, Open); var quick = Wet(Terrain.Brook, c => Math.Abs(land.Height[c + side] - land.Height[c - side]) + Math.Abs(land.Height[c + 1] - land.Height[c - 1]) > 8 && Enumerable.Range(1, 3).All(k => land.Trees[c - k * side] < 15));
        var coast = Wet(Terrain.Sea, c => land.Kind[c + side] != Terrain.Sea && land.Height[c + 3 * side] < 9 && Enumerable.Range(1, 5).All(k => land.Kind[c - k * side] == Terrain.Sea) && Enumerable.Range(1, 4).All(k => land.Trees[c + k * side] < 40)); var summer = When(35, 60); var winter = When(108, 120) ?? When(100, 120);
        await Shows(river, "1-river", 26, 30, summer); await Shows(river, "2-river-moved-on", 26, 30, summer); await Shows(river, "3-river-from-above", 90, 50, summer); await Shows(river, "4-river-low", 24, 8, summer, 0.8f);
        await Shows(brook, "5-brook", 18, 32, summer); await Shows(quick, "6-quick-brook", 26, 28, summer); await Shows(coast, "7-shore", 30, 30, summer); await Shows(coast, "8-shore-from-above", 110, 40, summer, 0.6f); await Shows(coast, "9-out-to-sea", 40, 8, summer, Mathf.Pi);
        if (brook is { } ford) { for (int i = 0; i < 3; i++) _poseThings.Add(new Crowd.Extra(900 + i, Look.Commoner, Job.None, ford + new Vector3(i * 1.5f - 1.5f, 0.02f, i * 0.8f), 0.6f + i, Clip.Walk, i * 0.3f)); await Shows(ford, "b-wading", 9, 20, summer); _poseThings.Clear(); }
        if (_frame.Crossings.OrderBy(b => Map.Distance(b.A, here)).FirstOrDefault() is var over && over.A != over.B) await Shows((Main.V(over.A) + Main.V(over.B)) / 2, "c-bridge", 30, 28, summer, 0.6f);
        await Shows(river, "a-river-in-winter", 26, 30, winter);
    }
}
