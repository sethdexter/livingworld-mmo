using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

/// <summary>For pictures of the land itself, taken with --island: where the player stands, then one spot of every kind of country, the coast, a bridge and the whole island.</summary>
public partial class OnlineMain
{
    /// <summary>What the camera looks at in place of the player, while pictures of the land are taken.</summary>
    Vector3? _tour;
    async Task Touring(Func<double, Task> wait, Func<string, Task> snap)
    {
        // "--only" and the beginnings of names, with commas, takes just those pictures, so that several games can share the work.
        var args = OS.GetCmdlineUserArgs(); int only = Array.IndexOf(args, "--only"); var wanted = only >= 0 && only + 1 < args.Length ? args[only + 1].Split(',') : null;
        async Task Shoot(string name, Point at, float dist, bool own = false, float pitch = 50, float yaw = 0.5f)
        {
            if (wanted != null && !wanted.Any(name.StartsWith)) return;
            RenderingServer.RenderLoopEnabled = false; _tour = own ? null : Main.V(at); _rig.Pitch = pitch; _rig.Jump(Main.V(at) + new Vector3(0, 1.1f, 0), dist, yaw, false); await wait(0.4);
            RenderingServer.RenderLoopEnabled = true; for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await snap(name); GD.PrintErr($"island: {name} at {at.X:0},{at.Y:0}, ground {Rise.At(Main.V(at)):0.0} m, {_houses.NearCount} houses");
        }
        var land = _visit.Land; var from = MyPoint; await Shoot("01-where-i-stand", from, 24, true); if (wanted == null || !wanted.Contains("01")) _hud.Visible = false;
        await Shoot("02-from-further-back", from, 70, true); await Shoot("03-as-far-as-it-goes", from, 160, true);
        Point Middle(Func<int, bool> is_, int about, double most) => Enumerable.Range(0, 4000).Select(i => (int)(Pal.Hash((uint)i * 77 + 5) % (uint)land.Kind.Length)).Where(is_).OrderByDescending(c => Math.Min(most, LivingWorld.Sim.Land.Round(LivingWorld.Sim.Land.Middle(c), about).Average(k => is_(k) ? 1.0 : 0))).Select(LivingWorld.Sim.Land.Middle).FirstOrDefault();
        foreach (var kind in Enum.GetValues<Biome>()) await Shoot($"1{(int)kind}-{kind}".ToLowerInvariant(), Middle(c => land.Kind[c] > Terrain.Brook && land.BiomeOf(c) == kind && land.Trees[c] < 130, 140, 1), 160);
        await Shoot("20-coast", Middle(c => land.Kind[c] > Terrain.Brook && land.Height[c] < 6 && land.Trees[c] < 20, 100, 0.35), 160);
        await Shoot("21-river", Middle(c => land.Kind[c] == Terrain.River && land.Height[c] > 8, 60, 1), 110);
        if (_frame!.Crossings.Length > 0) { var b = _frame.Crossings[0]; await Shoot("22-bridge", Map.Between(b.A, b.B, 0.5), 60); }
        foreach (var place in _frame.Places.OrderByDescending(p => p.People).Take(3)) await Shoot($"3-{place.Name}", place.Centre, 130);
        if (_frame.Commons.Length > 0) await Shoot("40-field", _frame.Commons.OrderByDescending(c => c.Strips.Length).First().At, 120);
        // The mountains, from their foot, from a pass and from below the highest top, with the camera tilted low.
        int top = Enumerable.Range(0, land.Height.Length).MaxBy(c => land.Height[c]); var peak = LivingWorld.Sim.Land.Middle(top);
        await Shoot("50-top", peak, 160, false, 24, 0.9f); await Shoot("51-top-from-above", peak, 160);
        for (int i = 0; i < 4; i++) { double way = 0.4 + i * Math.PI / 2, far = i == 3 ? 2600 : 900 + i * 500; float turn = (float)(way + Math.PI / 2); await Shoot($"6{i}-mountains", new Point(peak.X + Math.Cos(way) * far, peak.Y + Math.Sin(way) * far), 160, false, 12, turn); }
        for (int i = 0; i < 2; i++) { var home = _frame.Places[i].Centre; await Shoot($"7{i}-{_frame.Places[i].Name}-toward-the-mountains", home, 120, false, 14, (float)Math.Atan2(-(peak.X - home.X), peak.Y - home.Y)); }
        // Where one kind of country meets another.
        for (int i = 0; i < 3; i++) { var (one, two) = ((Biome)(i == 0 ? 0 : i), (Biome)(i == 0 ? 1 : i == 1 ? 4 : 0)); await Shoot($"8{i}-{one}-meets-{two}".ToLowerInvariant(), Middle(c => land.Kind[c] > Terrain.Brook && land.BiomeOf(c) == one && land.Trees[c] < 40 && LivingWorld.Sim.Land.Beside(c).Any(n => land.BiomeOf(n) == two), 20, 0.1), 160, false, 26); }
        _rig.Cam.Fov = 40; await Shoot("90-the-whole-island", new Point(0, -600), 21000);
    }
}
