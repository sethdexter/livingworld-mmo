using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// A new life played from the first plank to the first night at home, without a person: --fixed-fps 20 -- --roof-shots <dir> [--seed n]
public partial class RealmMain
{
    async void RunRoofShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir); int bad = 0; _asked = false; double played = 0;
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task Snap(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(2); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        void Check(bool ok, string what) { GD.Print($"roof {(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        // How long walking there would have taken goes on the count, since here it is a jump.
        async Task Go(Point to) { played += Map.Distance(MyPoint, to) / 4.2; _me.Teleport(Main.V(to)); _rig.Jump(_me.Feet, 24, _rig.Yaw, false); await Frames(6); }
        // Only the pictures are drawn. It needs --fixed-fps, so that a frame that is not drawn still lasts as long.
        RenderingServer.RenderLoopEnabled = false;
        try
        {
            string? shots = _shots; _shots = null; Opening(false); await Frames(3); _card!.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == "Begin a new life").EmitSignal(BaseButton.SignalName.Pressed); while (_growTo >= 0) await Frames(1); _shots = dir;
            await Frames(20); var me = _self!; var here = _realm.PlaceAt(MyPoint) ?? _realm.Places.Where(p => p.Living).OrderBy(p => Map.Distance(p.Centre, MyPoint)).First(); long had = me.Coins; Picks("heart:roof"); Check(true, $"set down in {here.Name} at {_frame.Hour}:00 with {me.Coins:N0} coins, {me.Has(Ware.Tool)} tools, {me.Has(Ware.Plank)} planks");

            // What it takes, bought from the households here through the trade box as anybody would.
            var plan = HousePlan.Hut; int trades = 0;
            async Task<bool> Buys(Ware what, int want, string? shot)
            {
                for (int tries = 0; tries < 12 && me.Has(what) < want; tries++)
                {
                    var from = _realm.Places.Where(p => p.Living && Map.Distance(p.Centre, MyPoint) < 1500).SelectMany(p => p.Families).Select(i => _realm.Families[i]).Where(f => !f.Gone).Select(f => (f, b: _realm.Dealing(me, f.Id).FirstOrDefault(b => b.Sells && b.What == what && b.Count > 0 && b.Price <= me.Coins))).Where(x => x.b.Count > 0).OrderBy(x => x.b.Price).ToList();
                    if (tries == 0) GD.Print($"roof --   {Realm.Named(what)} here: {string.Join(", ", from.Select(x => $"{x.b.Count} at {x.b.Price}"))}{(from.Count == 0 ? "none for sale" : "")}"); if (from.Count == 0) return false;
                    var (f, b) = from[0]; int was = me.Has(what), n = Math.Min(want - was, Math.Min(b.Count, (int)(me.Coins / b.Price))); await Go(_realm.HomeOf(f)); Open($"trade:{f.Id}"); FolkDo($"lift:{(int)what}:{n}"); FolkDo("even"); if (shot != null) await Snap(shot); FolkDo($"shake:{_box?.Stamp}"); string says = _box?.Says ?? ""; ClosePage(); trades++; played += 12; if (me.Has(what) == was) { GD.Print($"roof --   no deal: {says}"); return false; }
                }
                return me.Has(what) >= want;
            }
            bool tool = me.Has(Ware.Tool) > 0 || await Buys(Ware.Tool, 1, null), planks = await Buys(Ware.Plank, plan.Planks + Realm.PlanksForABed, "01-planks-from-a-household"), cloth = me.Has(Ware.Hide) > 0 || await Buys(Ware.Cloth, 1, null) || await Buys(Ware.Hide, 1, null);
            if (!cloth) { GD.Print($"roof --   {_realm.Ambitions(me, MyPoint)[0].Next?.How}"); me.Take(Ware.Hide, 1); }
            Check(tool, $"bought in {trades} trades: {me.Has(Ware.Plank)} of {plan.Planks + Realm.PlanksForABed} planks, {me.Has(Ware.Cloth)} cloth, {me.Has(Ware.Hide)} hide{(cloth ? "" : " (from hunting, given here)")}, {me.Has(Ware.Tool)} tool, for {had - me.Coins:N0} of {had:N0} coins"); int short_ = plan.Planks + Realm.PlanksForABed - me.Has(Ware.Plank);

            // A spot for it: near the village, where nobody minds.
            Point spot = default; bool found = false; for (int i = 0; i < 700 && !found; i++) { double w = here.Streets.Reach * 0.6 + i * 0.12; var c = new Point(here.Centre.X + w * Math.Cos(i * 2.4), here.Centre.Y + w * Math.Sin(i * 2.4)); var (x, z) = plan.MiddleAt((float)c.X, (float)-c.Y); if (_land.TreeNear(new Vector3(x, 0, z), 4) == null && plan.At(x, z, 0).All(p => _built.WhyNot(p, null) == null) && _realm.WouldBeInTheWay(me, Cells(plan.At(x, z, 0))) == null && Clear(new Point(x, -z - 4)) != null) { spot = new Point(x, -z); found = true; } } Check(found, $"a spot {Map.Distance(spot, here.Centre):0} m from the middle of {here.Name}"); if (!found) return;
            await Go(new Point(spot.X + 3, spot.Y - 5)); _rig.Jump(_me.Feet, 20, 0.5f, false); await Frames(10);
            SetBuilding(true); _buildPanel.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text.StartsWith(plan.Label)).EmitSignal(BaseButton.SignalName.Pressed); Check(_plan == plan, "the plan is in hand"); Input.WarpMouse(_rig.Cam.UnprojectPosition(Main.V(spot, Built.HeightOf(0)))); await Frames(6);
            // The pointer cannot be trusted to move on a screen nobody sits at, so the hand is pointed straight down there.
            void Points() => _built.Point(Main.V(spot) + new Vector3(0, 9, 0), Vector3.Down, _me.Feet);
            Points(); Planning(); await Snap("02-the-plan-in-hand"); Points(); int at0 = me.Has(Ware.Plank), n = 0; MarkOut(); Check(_site != null && (_raising > 0 || at0 < 3) && !_building, "one click marks it out, and the hammer comes out"); bool half = false;
            for (; n < 1600 && _site != null && _raising > 0; n++) { await Frames(1); if (!half && Left().Count == 3) { half = true; await Snap("03-the-walls-go-up"); } }
            if (_site != null) { await Frames(10); Look(); Check(short_ > 0, $"stops for want of planks: {_prompt}"); await Snap("03b-out-of-planks"); // The rest out of trees: logs in the pack, split where they stand.
                while (me.Has(Ware.Log) < 5 && me.Take(Ware.Log, 1) > 0) { } int logs = me.Has(Ware.Log), before = me.Has(Ware.Plank), k = 0; Look(); string says = _prompt; Cleaves(); for (; k < 900 && _cleaving > 0; k++) { await Frames(1); if (k == 40) await Snap("03c-splitting-logs"); } Check(me.Has(Ware.Log) == 0 && me.Has(Ware.Plank) == before + logs, $"{logs} logs split into {me.Has(Ware.Plank) - before} planks in {k / 20.0:0} s, {me.DayLeft(_realm.Day) * 100:0}% of the day left: {says}"); me.Take(Ware.Plank, short_ + 2); Raise(); for (; n < 3000 && _site != null && _raising > 0; n++) await Frames(1); }
            Check(_site == null, $"it stands after {n / 20.0:0} s of hammering, {at0 - me.Has(Ware.Plank)} planks in it"); played += n / 20.0; await Frames(30); await Snap("04-it-stands"); var st = _realm.SteadOf(me); Check(_realm.RoofOver(me, spot) is > 0.99 && _realm.Walled(me, spot) > 0.99, $"shut in all round: roof {_realm.RoofOver(me, spot):0.00}, walls {_realm.Walled(me, spot):0.00}");

            // In through the door, a bed, and the night.
            _me.Teleport(new Vector3((float)spot.X, _me.Feet.Y + 0.4f, (float)-spot.Y + 1.9f)); await Frames(10); _me.Goal = new Vector3((float)spot.X, 0, (float)-spot.Y + 0.2f); await Frames(50); Look(); Check(Map.Distance(MyPoint, spot) < 1, $"walks in by the door, {Map.Distance(MyPoint, spot):0.0} m from the middle"); if (me.Has(Ware.Tool) < 1) me.Take(Ware.Tool, 1); if (me.Has(Ware.Cloth) < 1) me.Take(Ware.Cloth, 1);
            Look(); Check(_hand == Hand.Bed && _prompt.StartsWith("F  make a bed"), _prompt); Use(); await Frames(10); Look(); Check(_realm.OwnBeds.Any(b => b.Keeper == me), "the bed is made"); await Snap("05-a-bed-in-it");
            while (_frame.Hour < 17) { Frame f; lock (_gate) f = _frames.Next(); Take(f); await Frames(1); } Look(); Check(_prompt.StartsWith("F  lie down"), _prompt); Use(); for (int i = 0; i < 4000 && _skip != null; i++) await Frames(1); await Frames(40); Prospecting(true); await Frames(10); await Snap("06-the-morning-after");
            var roof = _realm.Ambitions(me, MyPoint).First(a => a.Id == "roof"); Check(_frame.Hour == 6 && roof.Whole, $"{_frame.Hour}:00, {me.NightWord} A roof of your own: {roof.Steps} of {roof.Rungs.Count}"); Check(true, $"about {played / 60:0.0} minutes at the keyboard, walking included");
            ShowAims(true); await Frames(3); await Snap("07-the-first-of-six"); ShowAims(false);

            // The larger plan beside it, only to see that it goes together and is shut in.
            plan = HousePlan.House; found = false; for (int i = 0; i < 1500 && !found; i++) { double w = here.Streets.Reach * 0.7 + i * 0.1; var (x, z) = plan.MiddleAt((float)(here.Centre.X + w * Math.Cos(i * 2.4)), (float)-(here.Centre.Y + w * Math.Sin(i * 2.4))); if (_land.TreeNear(new Vector3(x, 0, z), 7) == null && plan.At(x, z, 1).All(p => _built.WhyNot(p, null) == null)) { spot = new Point(x, -z); found = true; } } Check(found, "a spot for the larger plan"); if (!found) return;
            await Go(new Point(spot.X + 5.5, spot.Y - 1)); _rig.Jump(_me.Feet, 26, 0.9f, false); me.Take(Ware.Plank, plan.Planks); _site = (plan, (float)spot.X, (float)-spot.Y, 1); Raise(); for (n = 0; n < 2400 && _site != null && _raising > 0; n++) await Frames(1);
            Check(_site == null, $"the larger one stands after {n / 20.0:0} s"); await Frames(30); _me.Teleport(_me.Feet + new Vector3(2, 0, 2)); await Frames(20); await Snap("08-the-larger-plan"); var room = new Point(spot.X + 1, spot.Y + 1); Check(_realm.RoofOver(me, room) is > 0.99 && _realm.Walled(me, room) > 0.99, $"and is shut in: roof {_realm.RoofOver(me, room):0.00}, walls {_realm.Walled(me, room):0.00}");
        }
        catch (Exception e) { GD.PrintErr(e); bad++; }
        finally { RenderingServer.RenderLoopEnabled = true; GD.Print($"roof done, {bad} failing"); GetTree().Quit(bad == 0 ? 0 : 1); }
    }
}
