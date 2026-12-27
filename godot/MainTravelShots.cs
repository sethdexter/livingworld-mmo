using Godot;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// Travellers on the road and people moving about their work, where they can be seen: --fixed-fps 20 -- --travel-shots <dir> [--seed n]
public partial class RealmMain
{
    async void RunTravelShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir); int bad = 0; _asked = false;
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task Snap(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(6); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        async Task To(Point p, float dist) { _me.Teleport(Main.V(p)); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); _rig.Jump(_me.Feet, dist, _rig.Yaw, false); await Frames(6); }
        void Hour() { Take(_frames.Next()); _hourPart = 0.5; }
        RenderingServer.RenderLoopEnabled = false;
        try
        {
            _shots = null; Opening(false); await Frames(3); _card!.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == "Begin a new life").EmitSignal(BaseButton.SignalName.Pressed); while (_growTo >= 0) await Frames(1); _shots = dir;
            await Frames(30); _realm.Coaches = true;
            // People at work in the fields, mid-morning: whoever is on the move with most others on the move near them.
            while (_frame.Hour != 10) Hour(); await Frames(3);
            var moving = Enumerable.Range(0, _frame.Count).Select(i => _frame.Walkers[i]).Where(w => w.Works && w.Path != null && w.At(Part, out _, out _, out _)).Select(w => { w.At(Part, out var q, out _, out _); return q; }).ToList();
            GD.Print($"travel --   10:00: {moving.Count} people at work are walking this hour");
            if (moving.Count > 0) { var mid = moving.OrderByDescending(q => moving.Count(o => Map.Distance(o, q) < 40)).First(); await To(mid, 34); await Snap("00-at-work-and-moving"); }
            // Somebody on the road between markets at midday.
            int days = 0; (Point At, int N)? seen = null;
            for (; days < 200 && seen == null; days++)
            {
                do Hour(); while (_frame.Hour != 12);
                var on = Enumerable.Range(0, _frame.Count).Select(i => _frame.Walkers[i]).Where(w => _realm.TrodToday(w.Id) != null && w.At(Part, out _, out _, out _)).Select(w => { w.At(Part, out var q, out _, out _); return q; }).ToList();
                if (on.Count > 0) { var best = on.OrderByDescending(q => on.Count(o => Map.Distance(o, q) < 30)).First(); seen = (best, on.Count(o => Map.Distance(o, best) < 30)); }
            }
            GD.Print($"travel {(seen != null ? "ok  " : "FAIL")} somebody on the road at midday after {days} days{(seen is { } s ? $", {s.N} together" : "")}"); if (seen == null) bad++;
            if (seen is { } there) { await To(there.At, 16); await Snap("01-on-the-road"); _rig.Jump(Main.V(there.At), 40, _rig.Yaw, false); await Frames(4); await Snap("02-the-same-from-further-off"); }
        }
        catch (Exception e) { GD.PrintErr(e); bad++; }
        finally { RenderingServer.RenderLoopEnabled = true; GD.Print($"travel done, {bad} failing"); GetTree().Quit(bad == 0 ? 0 : 1); }
    }
}
