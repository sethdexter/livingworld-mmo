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
        _hud.Visible = false; var land = _visit.Land; const int side = LivingWorld.Sim.Land.Side, cell = LivingWorld.Sim.Land.Cell; const float corner = LivingWorld.Sim.Land.Corner;
        // The nearest spot that has what is asked for in its own square, and open ground on the camera's side of it.
        Vector3? Find(Func<int, bool> so, bool edge)
        {
            Vector3? best = null; double least = 1e9; for (int y = 3; y < side - 3; y++) for (int x = 3; x < side - 3; x++) { int c = y * side + x; if (!so(c) || land.Kind[c] is Terrain.Sea or Terrain.River || edge && (land.Trees[c - side] > 25 || land.Trees[c - 2 * side] > 25 || land.Trees[c + side] < 90 || land.Kind[c - side] is Terrain.Sea or Terrain.River)) continue; var p = new Point(corner + (x + 0.5) * cell, corner + (y + (edge ? 0.1 : 0.5)) * cell); double far = Map.Distance(p, MyPoint); if (far < least) (least, best) = (far, Main.V(p)); }
            return best;
        }
        bool Bare(int c) { var p = new Point(corner + (c % side + 0.5) * cell, corner + (c / side + 0.5) * cell); return land.Kind[c] is not (Terrain.Rock or Terrain.Forest) && Rise.Steepness((float)p.X, -(float)p.Y) < 0.3f && _frame!.Homes.All(h => Map.Distance(h.Place.At, p) > 220); }
        var broad = Find(c => land.Trees[c] > 110 && land.Cold[c] < 115, true); var pines = Find(c => land.Trees[c] > 110 && land.Cold[c] > 180, true); var downs = Find(c => land.BiomeOf(c) == Biome.Downs && land.Trees[c] < 8 && Bare(c), false); var fen = Find(c => land.BiomeOf(c) == Biome.Fen && land.Trees[c] < 8 && Bare(c), false);
        _rig.Yaw = 0; async Task Shows(Vector3? at, string name, float dist, float pitch, int season = 1) { if (at is not { } p) { GD.PrintErr($"woods: nothing for {name}"); return; } _tour = p + Vector3.Up * 1.5f; _rig.GoalDist = dist; _rig.Pitch = pitch; Seasoned(season); await wait(2.5); await snap(name); }
        await Shows(broad, "1-edge-of-a-wood", 26, 24); await Shows(broad, "2-from-above", 60, 45); await Shows(pines, "3-pinewood", 26, 24); await Shows(downs, "4-downs", 13, 26); await Shows(fen, "5-fen", 13, 26); await Shows(broad, "6-far", 170, 30);
        if (broad is { } wood && land.Trees.Length > 0 && _land.TreeNear(wood, 25) is { } tree) { Seasoned(1); _tour = tree.At + Vector3.Up * 2; _rig.GoalDist = 30; await wait(1.5); _land.Topple(tree, tree.At + new Vector3(-1, 0, -1)); await wait(1.2); await snap("6b-falling"); await wait(2); await snap("6c-down"); }
        await Shows(broad, "7-spring", 26, 24, 0); await Shows(broad, "8-autumn", 26, 24, 2); await Shows(broad, "9-winter", 26, 24, 3);
    }
    partial void Seasoned(int season);
}
