using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// For looking at market stalls and what goods are kept in without hands: the stalls villagers have out, and barrels, crates, sacks and the like of the build panel in a row (the host needs --free-building yes). Only the picture run does this.
public partial class OnlineMain
{
    async Task AtTheMarket(Func<double, Task> wait, Func<string, Task> snap)
    {
        _hud.Visible = false; var here = MyPoint; double year = _frame!.Day / World.DaysPerYear * World.DaysPerYear * 24.0;
        double? When(double from, double to) { for (double h = year + from * 24; h < year + to * 24; h += 0.5) if (h % 24 is > 9 and < 15 && LivingWorld.Sim.Sky.At(_visit.Seed, here, h) is { Cloud: < 0.4f, Rain: 0, Drought: 0 }) return h; return null; }
        async Task Shows(Vector3 at, string name, float dist, float pitch, double? hour, float yaw) { if (hour is not { } h) { GD.PrintErr($"market: no hour for {name}"); return; } _tour = at + Vector3.Up; _rig.Yaw = yaw; _rig.GoalDist = dist; _rig.Pitch = pitch; _poseSky = h; _wet = 0; _land.Shown = (int)(h / 24) % World.DaysPerYear / 30; await wait(1.6); await snap(name); }
        var summer = When(35, 60) ?? When(20, 80) ?? year + 45 * 24 + 12; var winter = When(108, 120) ?? When(100, 120);
        // What goods are kept in, stood in a row before the player's feet.
        string[] row = { "barrel", "crate", "sack", "pack_basket", "chest_ironbound", "market_scales", "bucket_water", "trough" }; var stood = new System.Collections.Generic.List<KitBatch>(); var at = Main.V(here) + new Vector3(0, 0, -2);
        for (int i = 0; i < row.Length; i++) { var one = new KitBatch(_land, _houses.Kit.Pieces[_houses.Kit.PieceId(row[i])].Mesh, 8); one.Put(new Transform3D(Basis.Identity, at + new Vector3(1.05f * i - 3.9f, row[i] == "pack_basket" ? 0.25f : 0, 0)), 3, 34, Kit.AllBuilt, 2); one.Upload(); stood.Add(one); }
        await Shows(at, "1-kept-in", 9, 20, summer, 0.15f); await Shows(at + new Vector3(-2.2f, -0.4f, 0), "2-kept-in-close", 4.6f, 20, summer, 0.25f); await Shows(at + new Vector3(2.0f, -0.4f, 0), "3-kept-in-close", 4.6f, 20, summer, -0.2f); foreach (var one in stood) { one.Clear(); one.Upload(); }
        // The stalls keep market hours, so wait for some of them to be out.
        for (int i = 0; i < 300 && _frame.Counters.Length < 12; i++) await wait(0.2);
        var stalls = _frame.Counters.ToArray(); GD.PrintErr($"market: {stalls.Length} stalls out, selling {string.Join(", ", stalls.Select(c => c.Sells))}"); if (stalls.Length == 0) return;
        var thick = stalls.OrderByDescending(c => stalls.Count(o => Map.Distance(o.At, c.At) < 14)).First(); float Front(Counter c) => (float)c.Facing + Mathf.Pi / 2; string pick = ""; int n = 0;
        await Shows(Main.V(thick.At), "4-market", 13, 24, summer, Front(thick) + 0.4f); await Shows(Main.V(thick.At), "5-market-from-above", 34, 48, summer, Front(thick) + 0.9f);
        foreach (var c in stalls.OrderBy(c => stalls.Count(o => o.Sells == c.Sells)).ThenBy(c => Map.Distance(c.At, thick.At)))
        {
            string kind = $"{(uint)c.Family % 5}"; if (pick.Contains(kind)) continue; pick += kind; await Shows(Main.V(c.At), $"{6 + n}-stall-{c.Sells}", 6.5f, 16, summer, Front(c) + 0.35f); if (++n == 4) break;
        }
        await Shows(Main.V(thick.At), "a-market-in-snow", 14, 24, winter, Front(thick) + 0.4f);
    }
}
