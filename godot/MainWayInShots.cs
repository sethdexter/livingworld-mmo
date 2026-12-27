using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// Whoever walks at a house's door gets in and on into the room: --fixed-fps 20 -- --wayin-shots <dir> [--seed n]
public partial class RealmMain
{
    async void RunWayInShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir); int bad = 0; _asked = false;
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task Snap(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(2); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        void Check(bool ok, string what) { GD.Print($"wayin {(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        RenderingServer.RenderLoopEnabled = false;
        try
        {
            _shots = null; Opening(false); await Frames(3); _card!.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == "Begin a new life").EmitSignal(BaseButton.SignalName.Pressed); while (_growTo >= 0) await Frames(1); _shots = dir;
            await Frames(30); while (_frame.Hour != 11) { Take(_frames.Next()); _hourPart = 0.5; } await Frames(3);
            var all = new List<House>(); Ask(() => all = _realm.Houses.Where(h => h is { Household: >= 0, Stage: House.Finished }).ToList(), wait: true);
            int tried = 0, stuckAtDoor = 0, stuckInside = 0, shots = 0; int step = Math.Max(1, all.Count / 45);
            for (int k = 0; k < all.Count; k += step)
            {
                var h = all[k]; var d = h.Design; var (x, front, inside) = Architect.WayIn(d); Point outside = h.Pitch.On(x, front + 2.2), cell = h.Pitch.On(x, inside), deeper = h.Pitch.On(x, inside - 1.2);
                _me.Teleport(Main.V(outside)); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); _rig.Jump(_me.Feet, 14, _rig.Yaw, false); await Frames(8);
                async Task<float> Walk(Point to, int frames) { var goal = Main.V(to); goal.Y = _me.Feet.Y; _me.Goal = goal; for (int i = 0; i < frames && _me.Goal != null && new Vector2(_me.Feet.X - goal.X, _me.Feet.Z - goal.Z).Length() > 0.35f; i++) { await Frames(1); _houses.SetPlayer(_me.Feet); } var off = new Vector2(_me.Feet.X - goal.X, _me.Feet.Z - goal.Z).Length(); _me.Goal = null; return off; }
                tried++; float a = await Walk(cell, 90); float b = a < 0.6f ? await Walk(deeper, 60) : 9;
                string what = $"house {k} of the {_realm.NameOf(_realm.Families[h.Household])} family in {_realm.Places[_realm.Families[h.Household].Place].Name} ({d.Wide} wide, {d.Storeys} storeys, {d.Behind}, comfort {d.Comfort}, {d.Trade})";
                if (a >= 0.6f) { stuckAtDoor++; GD.Print($"wayin --   stopped {a:0.0} m short of the cell inside the door: {what}"); if (shots < 4) await Snap($"stuck-{++shots:00}-at-door-{k}"); }
                else if (b >= 0.6f) { stuckInside++; GD.Print($"wayin --   in at the door, then stopped {b:0.0} m short going on into the room: {what}"); if (shots < 4) await Snap($"stuck-{++shots:00}-inside-{k}"); }
                else if (k == 0) await Snap("01-in-at-a-door");
            }
            // Nobody may set anything down before a household's door, nor a loose thing in a doorway of their own.
            { var h = all[0]; var (x, front, _) = Architect.WayIn(h.Design); string? no = null; Ask(() => no = _realm.WhyNotBuild(_self!, h.Pitch.On(x, front + 1.2)), wait: true); Check(no != null && no.Contains("way in"), $"building before a door is refused: {no}");
              var lots = new Lots(); lots.Put(lots.AimAt(Lots.PartOf("wall_timber_door")!, 1, 0.2f, 0, 0), true); string? bed = lots.Refusal(lots.AimAt(Lots.PartOf("bed")!, 1, 0.6f, 0, 0)), far = lots.Refusal(lots.AimAt(Lots.PartOf("bed")!, 1, 3f, 0, 0)); Check(bed != null && far == null, $"a bed in one's own doorway is refused ({bed}), two metres in it is not"); }
            Check(stuckAtDoor == 0, $"{tried} houses walked into at the door, {stuckAtDoor} where something stops you in the doorway");
            Check(stuckInside == 0, $"{stuckInside} where something stands in the way just inside");
        }
        catch (Exception e) { GD.PrintErr(e); bad++; }
        finally { RenderingServer.RenderLoopEnabled = true; GD.Print($"wayin done, {bad} failing"); GetTree().Quit(bad == 0 ? 0 : 1); }
    }
}
