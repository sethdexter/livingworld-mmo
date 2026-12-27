using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// Villagers' day where it can be seen: fires, smoke, people sitting and eating out of doors: --fixed-fps 20 -- --life-shots <dir> [--seed n]
public partial class RealmMain
{
    async void RunLifeShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir); int bad = 0; _asked = false;
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task Snap(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(6); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        void Check(bool ok, string what) { GD.Print($"life {(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        async Task To(Point p, float dist) { _me.Teleport(Main.V(p)); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); _rig.Jump(_me.Feet, dist, _rig.Yaw, false); await Frames(6); }
        void Hour() { Take(_frames.Next()); _hourPart = 0.5; }
        (int Out, int Posed) Seen(Point at, double within) { int n = 0, posed = 0; for (int i = 0; i < _frame.Count; i++) { var w = _frame.Walkers[i]; if (!w.At(Part, out var q, out _, out _) || Map.Distance(q, at) > within) continue; n++; if (w.PoseAt(Part) != Pose.None) posed++; } return (n, posed); }
        RenderingServer.RenderLoopEnabled = false;
        try
        {
            _shots = null; Opening(false); await Frames(3); _card!.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == "Begin a new life").EmitSignal(BaseButton.SignalName.Pressed); while (_growTo >= 0) await Frames(1); _shots = dir;
            await Frames(30); var here = _realm.PlaceAt(MyPoint, 400) ?? _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).First();
            foreach (int hour in new[] { 7, 12, 20 })
            {
                while (_frame.Hour != hour) Hour(); await Frames(3);
                int outdoors = 0, posed = 0, people = _realm.Souls.Count(p => p.Alive && p.Clan < 0); for (int i = 0; i < _frame.Count; i++) { var w = _frame.Walkers[i]; if (_realm.Souls[w.Id].Clan >= 0 || !w.At(Part, out _, out _, out _)) continue; outdoors++; if (w.PoseAt(Part) != Pose.None) posed++; }
                GD.Print($"life --   {hour}:00, {(new[] { "spring", "summer", "autumn", "winter" })[_frame.Season]}: {outdoors} of {people} people out of doors, {posed} of them sitting, eating, cooking or the like; {_frame.Fires.Length} fires out of doors ({_frame.Fires.Count(f => f.Family < 0)} on a green), {_frame.Smoke.Length} chimneys smoking of {_frame.Homes.Length}");
                if (hour == 12) { await To(here.Centre, 46); await Snap("01-noon-chimneys"); Check(_frame.Smoke.Length > 0, "at noon some chimneys smoke"); }
                if (hour == 7 && _frame.Fires.Length > 0) { var f = _frame.Fires.OrderByDescending(x => Seen(x.At, 5).Out).First(); await To(new Point(f.At.X + 3.5, f.At.Y + 1), 13); await Snap("00-breakfast-before-a-tent"); }
            }
            Check(_frame.Fires.Length > 0, $"at 20:00 fires burn out of doors: {_frame.Fires.Length}");
            if (_frame.Fires.Length > 0)
            {
                var best = _frame.Fires.OrderByDescending(x => Seen(x.At, 6).Out + (x.Family < 0 ? 3 : 0)).First(); var (n, posed) = Seen(best.At, 6);
                Check(n >= 2 && posed >= 1, $"{n} people within 6 m of {(best.Family < 0 ? "a fire on the green" : $"the {_realm.NameOf(_realm.Families[best.Family])} family's fire")}, {posed} of them seated or at the pot");
                await To(new Point(best.At.X + 2.2, best.At.Y + 0.6), 11); _rig.Jump(Main.V(best.At), 11, _rig.Yaw, false); await Frames(4); await Snap("02-evening-at-a-fire"); _rig.Jump(Main.V(best.At), 26, _rig.Yaw, false); await Frames(4); await Snap("03-the-same-from-further-off");
                var green = _frame.Fires.Where(x => x.Family < 0).OrderByDescending(x => Seen(x.At, 6).Out).Cast<Fire?>().FirstOrDefault();
                if (green is { } g && Map.Distance(g.At, best.At) > 3) { await To(new Point(g.At.X + 4, g.At.Y + 1.5), 14); await Snap("04-a-fire-on-the-green"); }
            }
        }
        catch (Exception e) { GD.PrintErr(e); bad++; }
        finally { RenderingServer.RenderLoopEnabled = true; GD.Print($"life done, {bad} failing"); GetTree().Quit(bad == 0 ? 0 : 1); }
    }
}
