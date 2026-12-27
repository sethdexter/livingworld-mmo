using Godot;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// A bed that is paid for is gone to and slept in: --fixed-fps 20 -- --bed-shots <dir> [--seed n]
public partial class RealmMain
{
    async void RunBedShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir); int bad = 0; _asked = false;
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task Snap(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(2); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        void Check(bool ok, string what) { GD.Print($"bed {(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        async Task To(Point p) { _me.Teleport(Main.V(p)); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); _rig.Jump(_me.Feet, 22, _rig.Yaw, false); await Frames(6); Look(); }
        async Task Until(int hour) { int h = (hour - _frame.Hour + 24) % 24; if (h > 0) { StartSkip(h); while (_skip != null) await Frames(1); await Frames(5); } }
        RenderingServer.RenderLoopEnabled = false;
        try
        {
            _shots = null; Opening(false); await Frames(3); _card!.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == "Begin a new life").EmitSignal(BaseButton.SignalName.Pressed); while (_growTo >= 0) await Frames(1); _shots = dir;
            await Frames(30); var me = _self!; var s = _realm.PlaceAt(MyPoint, 400)!; var bed = _realm.Beds(me, s.Id).FirstOrDefault(b => b.Price <= me.Coins / 4);
            Check(bed.Price > 0, $"a bed is to be had in {s.Name}: {bed.Price} a night"); if (bed.Price <= 0) return; var host = _realm.Families[bed.Family]; var door = DoorOf(host);
            await To(door); Check(Agree($"trade:{bed.Family}", t => t.Id == $"bed.{bed.Family}") && me.Bed == bed.Family, $"taken with the {_realm.NameOf(host)} family"); ClosePage();
            // Hurt, at noon, a way off: the page about oneself knows the way, and it is too early.
            _realm.Hurt(me, 40); await Until(12); await To(new Point(door.X + 40, door.Y + 25)); Open("mine"); await Frames(3); await Snap("01-the-bed-on-your-own-page"); FolkDo("folk:sleep"); await Frames(3); Prospecting(true);
            Check(_toward != null && Map.Distance(_toward.At, door) < 1 && _skip == null, $"from {Map.Distance(door, MyPoint):0} m off the arrow leads to their door"); await Snap("02-the-way-to-bed");
            await To(door); Check((_prompt ?? "").Contains("where your bed is"), $"at the door: {_prompt}"); Use(); await Frames(3); int day = _frame.Day; FolkDo("folk:sleep"); await Frames(3); Check(_skip == null && _frame.Day == day, "at noon nobody lies down");
            // In the evening: in at the door, and it is morning.
            ClosePage(); await Until(19); await To(door); Use(); await Frames(3); await Snap("03-at-their-door-in-the-evening"); int health = me.Health; long coins = me.Coins; day = _frame.Day; FolkDo("folk:sleep"); await Frames(2); Check(_skip != null && _page == "", "in the evening they go in and lie down"); while (_skip != null) await Frames(1); await Frames(30);
            Check(_frame.Day == day + 1 && _frame.Hour == 6, $"and it is {_frame.Hour}:00 the next day"); Check(me.Slept == Night.Bed && me.Health > health && me.Coins == coins - me.BedCosts, $"slept in the bed: health {health} to {me.Health}, {coins - me.Coins} coins for the night"); await Snap("04-morning");
        }
        catch (Exception e) { GD.PrintErr(e); bad++; }
        finally { RenderingServer.RenderLoopEnabled = true; GD.Print($"bed done, {bad} failing"); GetTree().Quit(bad == 0 ? 0 : 1); }
    }
}
