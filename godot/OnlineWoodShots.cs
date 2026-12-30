using Godot;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// For looking at trees and bushes without hands: the edge of a wood, a pinewood, the downs and the fen, near and far, and the same wood in every season. Only the picture run does this.
public partial class OnlineMain
{
    async Task InTheWoods(Func<double, Task> wait, Func<string, Task> snap)
    {
        double noon = _frame!.Day * 24.0; for (double h = noon; h < noon + 24 * World.DaysPerYear && _poseSky == null; h += 0.5) { var sky = LivingWorld.Sim.Sky.At(_visit.Seed, MyPoint, h); if (h % 24 is > 9 and < 15 && sky.Cloud < 0.1 && sky.Frost == 0 && sky.Drought == 0 && sky.Rain == 0) { _poseSky = h; _wet = 0; } }
        _hud.Visible = false; var land = _visit.Land;
        var broad = Nearest(c => land.Trees[c] > 110 && land.Cold[c] < 115, true); var pines = Nearest(c => land.Trees[c] > 110 && land.Cold[c] > 180, true); var downs = Nearest(c => land.BiomeOf(c) == Biome.Downs && land.Trees[c] < 8 && Bare(c), false); var fen = Nearest(c => land.BiomeOf(c) == Biome.Fen && land.Trees[c] < 8 && Bare(c), false);
        _rig.Yaw = 0; async Task Shows(Vector3? at, string name, float dist, float pitch, int season = 1) { if (at is not { } p) { GD.PrintErr($"woods: nothing for {name}"); return; } _tour = p + Vector3.Up * 1.5f; _rig.GoalDist = dist; _rig.Pitch = pitch; Seasoned(season); await wait(2.5); await snap(name); }
        await Shows(broad, "1-edge-of-a-wood", 26, 24); await Shows(broad, "2-from-above", 60, 45); await Shows(pines, "3-pinewood", 26, 24); await Shows(downs, "4-downs", 13, 26); await Shows(fen, "5-fen", 13, 26); await Shows(broad, "6-far", 170, 30);
        if (broad is { } wood && land.Trees.Length > 0 && _land.TreeNear(wood, 25) is { } tree) { Seasoned(1); _tour = tree.At + Vector3.Up * 2; _rig.GoalDist = 30; await wait(1.5); _land.Topple(tree, tree.At + new Vector3(-1, 0, -1)); await wait(1.2); await snap("6b-falling"); await wait(2); await snap("6c-down"); }
        await Shows(broad, "7-spring", 26, 24, 0); await Shows(broad, "8-autumn", 26, 24, 2); await Shows(broad, "9-winter", 26, 24, 3);
    }
    void Seasoned(int season) => _land.Shown = season;
    /// <summary>The nearest square of the land that has what is asked for, with open ground on the camera's side of it if it is the edge of a wood.</summary>
    Vector3? Nearest(Func<int, bool> so, bool edge)
    {
        var land = _visit.Land; const int side = LivingWorld.Sim.Land.Side, cell = LivingWorld.Sim.Land.Cell; const float corner = LivingWorld.Sim.Land.Corner; Vector3? best = null; double least = 1e9;
        for (int y = 3; y < side - 3; y++) for (int x = 3; x < side - 3; x++) { int c = y * side + x; if (!so(c) || land.Kind[c] is Terrain.Sea or Terrain.River || edge && (land.Trees[c - side] > 25 || land.Trees[c - 2 * side] > 25 || land.Trees[c + side] < 90 || land.Kind[c - side] is Terrain.Sea or Terrain.River)) continue; var p = new Point(corner + (x + 0.5) * cell, corner + (y + (edge ? 0.1 : 0.5)) * cell); double far = Map.Distance(p, MyPoint); if (far < least) (least, best) = (far, Main.V(p)); }
        return best;
    }
    bool Bare(int c) { const int side = LivingWorld.Sim.Land.Side, cell = LivingWorld.Sim.Land.Cell; const float corner = LivingWorld.Sim.Land.Corner; var p = new Point(corner + (c % side + 0.5) * cell, corner + (c / side + 0.5) * cell); return _visit.Land.Kind[c] is not (Terrain.Rock or Terrain.Forest) && Rise.Steepness((float)p.X, -(float)p.Y) < 0.3f && _frame!.Homes.All(h => Map.Distance(h.Place.At, p) > 220); }

    /// <summary>For looking at winter without hands: the village, a wood and open ground under the snow that really lies at that hour of the year, snow falling, and the thaw; and the stones in summer and winter.</summary>
    async Task InTheSnow(Func<double, Task> wait, Func<string, Task> snap)
    {
        _hud.Visible = false; var land = _visit.Land; double year = _frame!.Day / World.DaysPerYear * World.DaysPerYear * 24.0; var here = MyPoint;
        double? When(double from, double to, Func<Skies, double, bool> so) { for (double h = year + from * 24; h < year + to * 24; h += 0.5) if (h % 24 is > 9 and < 15 && so(LivingWorld.Sim.Sky.At(_visit.Seed, here, h), LivingWorld.Sim.Sky.Snow(_visit.Seed, here, h))) return h; return null; }
        async Task Shows(Vector3? at, string name, float dist, float pitch, double? hour, float yaw = 0) { if (at is not { } p || hour is not { } h) { GD.PrintErr($"snow: nothing for {name}"); return; } _tour = p + Vector3.Up * 1.5f; _rig.Yaw = yaw; _rig.GoalDist = dist; _rig.Pitch = pitch; _poseSky = h; _wet = 0; _land.Shown = (int)(h / 24) % World.DaysPerYear / 30; await wait(2.5); await snap(name); GD.PrintErr($"snow: {name} day {(int)(h / 24) % World.DaysPerYear} lies {_snow:0.00}"); }
        var home = _frame.Places.OrderBy(p => Map.Distance(p.Centre, here)).First().Centre; Vector3? town = Main.V(home), wood = Nearest(c => land.Trees[c] > 110 && land.Cold[c] < 150, true), stones = Nearest(c => land.BiomeOf(c) == Biome.Fells && land.Trees[c] < 8 && Bare(c), false);
        var clear = When(108, 120, (s, d) => s.Cloud < 0.3 && s.Rain == 0); clear ??= When(100, 120, (s, d) => s.Rain == 0); var falls = When(95, 120, (s, d) => s.Rain > 0.6); var summer = When(35, 60, (s, d) => s.Cloud < 0.1 && s.Drought == 0);
        await Shows(town, "1-village", 45, 32, clear, 0.5f); await Shows(town, "2-village-close", 20, 26, clear, 2.2f); await Shows(town, "3-snow-falling", 26, 26, falls, 0.5f); await Shows(wood, "4-wood", 26, 24, clear); await Shows(wood, "5-from-above", 90, 38, clear);
        await Shows(town, "6-first-days", 45, 32, When(91.4, 94, (s, d) => d < 0.35), 0.5f); if (wood is { } among && _land.TreeNear(among, 25) is { } felled) { _land.Topple(felled, felled.At + new Vector3(-1, 0, -1)); await wait(6); await Shows(felled.At, "6d-stump", 7, 38, summer, 0.8f + Mathf.Pi); await Shows(felled.At, "6e-stump-in-snow", 7, 38, clear, 0.8f + Mathf.Pi); }
        await Shows(stones, "7-stones", 12, 28, summer); await Shows(stones, "8-stones-in-snow", 12, 28, clear); await Shows(town, "9-summer", 45, 32, summer, 0.5f);
        // The tops of the pines against the sky, near and far.
        var firs = Nearest(c => land.Trees[c] > 110 && land.Cold[c] > 180, true); await Shows(firs, "a-pine-tops", 30, 3, summer); await Shows(firs, "b-pine-tops-far", 160, 3, summer); await Shows(firs, "c-pine-tops-in-snow", 30, 3, clear);
    }
}
