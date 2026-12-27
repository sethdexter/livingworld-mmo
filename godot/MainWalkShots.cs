using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// The feet: weight in setting off and stopping, and a click that finds its way round houses: --fixed-fps 20 -- --walk-shots <dir> [--seed n]
public partial class RealmMain
{
    async void RunWalkShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir); int bad = 0; _asked = false;
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task Snap(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(6); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        void Check(bool ok, string what) { GD.Print($"walk {(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        async Task To(Point p, float dist) { _me.Teleport(Main.V(p)); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); _rig.Jump(_me.Feet, dist, _rig.Yaw, false); await Frames(6); }
        RenderingServer.RenderLoopEnabled = false;
        try
        {
            _shots = null; Opening(false); await Frames(3); _card!.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == "Begin a new life").EmitSignal(BaseButton.SignalName.Pressed); while (_growTo >= 0) await Frames(1); _shots = dir;
            await Frames(30); var here = _realm.PlaceAt(MyPoint, 400) ?? _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).First();
            // Weight, on open ground: a moment to gather way, and a stop on the spot.
            Point open = here.Centre; for (int k = 0; k < 400; k++) { var q = new Point(here.Centre.X + here.Streets.Reach + 30 + k, here.Centre.Y); if (!_realm.Land.Wet(q) && !_realm.Land.Wet(new Point(q.X + 12, q.Y))) { open = q; break; } }
            await To(open, 20); var from = _me.Feet; var spot = from + new Vector3(8, 0, 0); _me.Sent = spot; var paces = new List<float>(); float top = 0, past = 0; var was = _me.Feet;
            for (int i = 0; i < 80; i++) { await Frames(1); float pace = was.DistanceTo(_me.Feet) * 20; paces.Add(pace); top = Math.Max(top, pace); past = Math.Max(past, _me.Feet.X - spot.X); was = _me.Feet; }
            Check(paces[0] > 0.2f && paces[0] < Player.WalkSpeed * 0.6f && paces[3] > Player.WalkSpeed * 0.9f, $"sets off with weight: {paces[0]:0.0}, {paces[1]:0.0}, {paces[2]:0.0}, {paces[3]:0.0} m/s in the first four frames");
            Check(top <= Player.WalkSpeed * 1.01f, $"never faster than a walk: {top:0.00} of {Player.WalkSpeed} m/s");
            Check(_me.Feet.DistanceTo(spot) < 0.25f && past < 0.1f, $"and stops on the spot: {_me.Feet.DistanceTo(spot):0.00} m off, {Math.Max(0, past):0.00} m past it");
            // Round the houses: sent from one side of a house to the other, with the house between.
            int tried = 0, there = 0; double longest = 0; bool shot = false;
            foreach (var h in _realm.Houses.Where(h => h.Stage == House.Finished && Map.Distance(h.Pitch.Middle, here.Centre) < here.Streets.Reach + 40).OrderBy(h => Map.Distance(h.Pitch.Middle, here.Centre)))
            {
                if (tried >= 14) break; var mid = h.Pitch.Middle; Point? a = null, b = null;
                for (int k = 0; k < 8 && (a == null || b == null); k++) { double w = k * Math.PI / 4; Point p = new(mid.X + 10 * Math.Cos(w), mid.Y + 10 * Math.Sin(w)), q = new(mid.X - 10 * Math.Cos(w), mid.Y - 10 * Math.Sin(w)); if (here.Streets.Open(p) && here.Streets.Open(q) && !_realm.Land.Wet(p) && !_realm.Land.Wet(q)) { a = p; b = q; } }
                if (a == null || b == null) continue; tried++; await To(a.Value, 30); _rig.Jump(Main.V(mid), 34, _rig.Yaw, false); WalkTo(Main.V(b.Value)); double walked = 0; var last = _me.Feet; int i = 0;
                for (; i < 500 && Map.Distance(MyPoint, b.Value) > 0.4 && (_me.Goal != null || i < 3); i++) { await Frames(1); _houses.SetPlayer(_me.Feet); walked += last.DistanceTo(_me.Feet); last = _me.Feet; if (i % 20 == 0 && OS.GetCmdlineUserArgs().Contains("--trace")) GD.Print($"trace {tried} {MyPoint.X - mid.X:0.0},{MyPoint.Y - mid.Y:0.0} goal {(_me.Goal is { } gg ? $"{gg.X - mid.X:0.0},{-gg.Z - mid.Y:0.0}" : "none")} to {b.Value.X - mid.X:0.0},{b.Value.Y - mid.Y:0.0}"); if (!shot && i == 40) { shot = true; await Snap("01-on-the-way-round-a-house"); } }
                bool ok = Map.Distance(MyPoint, b.Value) < 0.6; if (ok) { there++; longest = Math.Max(longest, walked); }
                GD.Print($"walk --   round the {(h.Household >= 0 ? _realm.NameOf(_realm.Families[h.Household]) + " family's" : "empty")} house: {(ok ? "there" : $"stopped {Map.Distance(MyPoint, b.Value):0.0} m short")} after {walked:0} m in {i / 20.0:0.0} s (20 m as the crow flies)");
                if (!ok && bad == 0 && tried - there == 1) { _rig.Jump(_me.Feet, 26, _rig.Yaw, false); await Snap("02-where-it-stopped"); }
            }
            Check(tried >= 4 && there >= tried - 1, $"sent to the far side of {tried} houses, the feet got there {there} times (longest way {longest:0} m)");
            await Snap("03-there");
        }
        catch (Exception e) { GD.PrintErr(e); bad++; }
        finally { RenderingServer.RenderLoopEnabled = true; GD.Print($"walk done, {bad} failing"); GetTree().Quit(bad == 0 ? 0 : 1); }
    }
}
