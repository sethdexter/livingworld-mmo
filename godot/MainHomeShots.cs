using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// A knock is answered only when somebody of the household is in; otherwise one is shown where they are: --fixed-fps 20 -- --home-shots <dir> [--seed n]
public partial class RealmMain
{
    async void RunHomeShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir); int bad = 0; _asked = false;
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task Snap(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(2); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        void Check(bool ok, string what) { GD.Print($"home {(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        async Task To(Point p) { _me.Teleport(Main.V(p)); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); _rig.Jump(_me.Feet, 22, _rig.Yaw, false); await Frames(6); Look(); }
        void Hour() { Take(_frames.Next()); _hourPart = 0.5; }
        RenderingServer.RenderLoopEnabled = false;
        try
        {
            _shots = null; Opening(false); await Frames(3); _card!.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == "Begin a new life").EmitSignal(BaseButton.SignalName.Pressed); while (_growTo >= 0) await Frames(1); _shots = dir;
            await Frames(30); var me = _self!; var live = _realm.Families.Where(f => f is { Gone: false, Members.Count: > 0 }).ToList();
            // How many households answer at different hours of a day.
            foreach (int hour in new[] { 7, 11, 15, 19, 22 }) { while (_frame.Hour != hour) Hour(); await Frames(2); int inn = live.Count(f => _frames.AtHome(f, Part, _frame) >= 0), seen = live.Count(f => _frames.AtHome(f, Part, _frame) < 0 && _frames.OutOfDoors(f, _realm.CalledAt(f), Part, _frame) != null); GD.Print($"home --   at {hour}:00 somebody is in at {inn} of {live.Count} households; of the rest {seen} have somebody to be seen out of doors"); }
            while (_frame.Hour != 11) Hour(); await Frames(3);
            Family? empty = null, full = null;
            foreach (var f in live.Where(f => Realm.Roofed(f) && f.Home is { Stage: House.Finished } && !_realm.Shuns(f, me)))
            {
                bool inn = _frames.AtHome(f, Part, _frame) >= 0; if (inn && full != null || !inn && (empty != null || _frames.OutOfDoors(f, f.Home!.Pitch.Door, Part, _frame) == null)) continue;
                await To(f.Home!.Pitch.Door); if (_hand != Hand.Door) continue; if (inn) full = f; else empty = f; if (full != null && empty != null) break;
            }
            Check(empty != null && full != null, $"at 11:00 the {(empty == null ? "?" : _realm.NameOf(empty))} family are all out and somebody of the {(full == null ? "?" : _realm.NameOf(full))} family is in"); if (empty == null || full == null) return;
            await To(full.Home!.Pitch.Door); Use(); await Frames(3); Check(_page == $"trade:{full.Id}" && _box != null, $"somebody in: the knock is answered and the box is there"); await Snap("01-somebody-is-in"); ClosePage();
            await To(empty.Home!.Pitch.Door); Use(); await Frames(3); Check(_page == $"trade:{empty.Id}" && _box == null, "nobody in: nobody answers, nothing to agree"); await Snap("02-nobody-answers");
            var o = _frames.OutOfDoors(empty, MyPoint, Part, _frame)!.Value; FolkDo($"folk:find:{o.Who}"); await Frames(3); Check(_toward != null && Map.Distance(_toward.At, o.At) < 2, $"\"Show me the way\" leads to {_realm.Souls[o.Who].Name}, {Map.Distance(o.At, MyPoint):0} m off"); await Snap("03-the-way-to-one-of-them");
            for (int i = 0; i < 40 && _hand != Hand.Person; i++) { if (_frames.Where(o.Who, Part, _frame) is { } now) await To(new Point(now.At.X + 1.2, now.At.Y)); await Frames(2); Look(); }
            Check(_hand == Hand.Person || _hand == Hand.Stall, $"where they are: {_prompt}"); Open("person:" + o.Who); await Frames(3); Check(_box != null, $"and there the same box is to be had{(_box != null ? $", {_box.Pledges.Count()} things to agree" : "")}"); await Snap("04-dealt-with-where-they-are"); ClosePage();
            // In the evening they are in.
            while (_frame.Hour != 21) Hour(); await Frames(3); await To(empty.Home!.Pitch.Door); Use(); await Frames(3); Check(_frames.AtHome(empty, Part, _frame) >= 0 && _box != null, "at 21:00 the same door is answered"); await Snap("05-in-by-evening"); ClosePage();
        }
        catch (Exception e) { GD.PrintErr(e); bad++; }
        finally { RenderingServer.RenderLoopEnabled = true; GD.Print($"home done, {bad} failing"); GetTree().Quit(bad == 0 ? 0 : 1); }
    }
}
