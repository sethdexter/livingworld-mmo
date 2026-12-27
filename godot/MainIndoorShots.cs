using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// Everybody under a roof at a place of their own there, at what they are doing that hour: --fixed-fps 20 -- --indoor-shots <dir> [--seed n]
public partial class RealmMain
{
    async void RunIndoorShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir); int bad = 0; _asked = false;
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task Snap(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(6); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        void Hour() { Take(_frames.Next()); _hourPart = 0.5; }
        void Say(bool ok, string what) { GD.Print($"indoor {(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        RenderingServer.RenderLoopEnabled = false;
        try
        {
            _shots = null; Opening(false); await Frames(3); _card!.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == "Begin a new life").EmitSignal(BaseButton.SignalName.Pressed); while (_growTo >= 0) await Frames(1); _shots = dir;
            await Frames(30);
            // The view sets a planned building off the middle of its plot, and the rules must put people inside it by the same measure.
            foreach (var (name, plan) in Kit.Shared.Plans) if (Rooms.OfPlan(name) != null) { Rooms.Shift.TryGetValue(name, out var by); Say(Math.Abs(by.X - plan.Shift.X) < 0.05 && Math.Abs(by.Z - plan.Shift.Z) < 0.05, $"{name} stands {plan.Shift.X:0.00} across and {plan.Shift.Z:0.00} forward of its plot's middle; the rules have {by.X:0.00} and {by.Z:0.00}"); }
            // An hour: everybody out of sight in it is at a place of their own, and a look into the fullest room of those asked for.
            async Task Shot(int hour, string name, Func<Nook, bool> want)
            {
                while (_frame.Hour != hour) Hour(); await Frames(3);
                var under = new List<Nook>(); int hid = 0;
                for (int i = 0; i < _frame.Count; i++)
                {
                    var w = _frame.Walkers[i]; if (w.Look is Sim.Look.Troll or Sim.Look.TrollWarrior || w.At(Part, out _, out _, out _)) continue; hid++; if (w.Inside(Part, 0, out var n, out _)) { under.Add(n); continue; }
                    var p = _realm.Souls[w.Id]; var fam = _realm.Families[p.Family]; GD.Print($"indoor --   no place at {hour:00}:00: age {p.Years(_frame.Day)}, {p.Doing}, {w.Job}, hidden at {w.To}; their family of {fam.Members.Count} is {(Realm.Roofed(fam) ? "roofed" : "not roofed")}, lodges with {fam.LodgesWith}, home at {_realm.HomeOf(fam)}");
                }
                int heaped = 0; for (int i = 0; i < under.Count; i++) for (int k = i + 1; k < under.Count; k++) if (Math.Abs(under[i].Up - under[k].Up) < 1 && Map.Distance(under[i].At, under[k].At) < 0.3) heaped++;
                Say(under.Count == hid && heaped == 0, $"{hour:00}:00: {hid} people out of sight, {under.Count} of them at a place of their own under a roof, {heaped} pairs on top of each other: {string.Join(", ", under.GroupBy(n => n.Works ? "at work" : n.Pose.ToString()).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()} {g.Key}"))}");
                var some = under.Where(n => n.Up < 2 && want(n)).ToList(); if (some.Count == 0) { Say(false, $"{hour:00}:00: nobody downstairs to show for {name}"); return; }
                var best = some.OrderByDescending(n => some.Count(o => Map.Distance(o.At, n.At) < 4)).First(); var room = under.Where(o => o.Up < 2 && Map.Distance(o.At, best.At) < 4).ToList();
                // The player stands in the room, a step from its middle, and the camera comes close.
                var mid = new Point(room.Average(o => o.At.X), room.Average(o => o.At.Y)); _me.Teleport(Main.V(mid)); _me.Visible = false; _hud.Visible = false; _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); _rig.Jump(_me.Feet, 10, _rig.Yaw, false); await Frames(8);
                GD.Print($"indoor --   {name}: {room.Count} in the room, {string.Join(", ", room.GroupBy(n => n.Works ? "at work" : n.Pose.ToString()).Select(g => $"{g.Count()} {g.Key}"))}; the player is {(_houses.Inside >= 0 ? "inside a house" : "not inside a house")}");
                await Snap(name);
            }
            await Shot(2, "01-abed-at-night", n => n.Pose == Pose.Sleeps);
            await Shot(10, "02-at-the-bench", n => n.Works);
            await Shot(18, "03-at-table", n => n.Pose == Pose.Dines);
            // Whoever sits there can be spoken to by somebody who steps up to them, through the same box as anybody.
            { _me.Visible = true; _hud.Visible = true; var who = _crowd.Indoors.OrderBy(o => o.At.DistanceTo(_me.Feet)).Cast<(int Id, Vector3 At)?>().FirstOrDefault();
              if (who is { } w) { _me.Teleport(w.At + new Vector3(0.7f, 0, 0)); await Frames(4); Look(); Say(_hand == Hand.Person && _handId == w.Id, $"standing by {_realm.Souls[w.Id].Name} at table: '{_prompt}'"); Open("person:" + w.Id); await Frames(40); Say(_page == "person:" + w.Id, "their page opens and stays open"); await Snap("05-speaking-to-somebody-at-table"); ClosePage(); await Frames(2); }
              else Say(false, "nobody awake under this roof to speak to"); }
            await Shot(19, "04-evening-at-home", n => n.Pose is Pose.Seated or Pose.Chats);
        }
        catch (Exception e) { GD.PrintErr(e); bad++; }
        finally { RenderingServer.RenderLoopEnabled = true; GD.Print($"indoor done, {bad} failing"); GetTree().Quit(bad == 0 ? 0 : 1); }
    }
}
