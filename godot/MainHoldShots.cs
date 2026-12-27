using Godot;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// One of everything that holds goods on a floor of the player's own, and what each takes: --fixed-fps 20 -- --hold-shots <dir> [--seed n]
public partial class RealmMain
{
    async void RunHoldShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir); int bad = 0; _asked = false;
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task Snap(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(6); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        void Say(bool ok, string what) { GD.Print($"hold {(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        RenderingServer.RenderLoopEnabled = false;
        try
        {
            _shots = null; Opening(false); await Frames(3); _card!.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == "Begin a new life").EmitSignal(BaseButton.SignalName.Pressed); while (_growTo >= 0) await Frames(1); _shots = dir;
            await Frames(30); var me = _self!; while (me.DayLeft(_realm.Day) < 0.9 || _frame.Hour != 11) Take(_frames.Next());
            var place = _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).First();
            Point[] Nine(Point p) => Enumerable.Range(0, 9).Select(k => new Point(Math.Floor(p.X / 2) * 2 + 1 + 2 * (k % 3 - 1), Math.Floor(p.Y / 2) * 2 + 1 + 2 * (k / 3 - 1))).ToArray();
            Point[]? patch = null; for (int i = 0; i < 900 && patch == null; i++) { var all = Nine(new Point(place.Centre.X + (10 + i * 0.2) * Math.Cos(i * 2.4), place.Centre.Y + (10 + i * 0.2) * Math.Sin(i * 2.4))); if (all.All(c => _realm.WhyNotBuild(me, c) == null) && _realm.WouldBeInTheWay(me, all) == null) patch = all; }
            Say(patch != null, "there is room for nine squares in the village"); if (patch == null) return;
            foreach (var c in patch) _built.PutUp(new Planned("floor_plank", (float)c.X, (float)-c.Y)); _realm.SetBuilt(me, patch); me.Take(Ware.Plank, 40); me.Take(Ware.Cloth, 2); me.Take(Ware.Tool, 2); me.Take(Ware.Bread, 12); me.Take(Ware.Ale, 6); me.Take(Ware.Log, 8);
            // One of each in a row along the back of the floor, a metre apart, each made on its own day so that the day is long enough.
            var mid = patch[4]; int made = 0;
            for (int k = 0; k < Holder.All.Length; k++)
            {
                var at = k == 0 ? patch[8] : k == 7 ? new Point(mid.X + 2.2, mid.Y - 0.5) : new Point(mid.X - 3.3 + 0.75 * k, mid.Y + 2.5 - (k % 2) * 1.1); while (me.DayLeft(_realm.Day) < 0.3) Take(_frames.Next());
                string? why = _realm.WhyNoChest(me, at, (Vessel)k); var c = _realm.MakeChest(me, at, (Vessel)k); if (c != null) made++; Say(c != null, $"a {Holder.All[k].Name} made of {Holder.All[k].Costs}{(why != null ? ": " + why : "")}");
            }
            var barrel = _realm.Chests.First(c => c.Kind == Vessel.Barrel); var crate = _realm.Chests.First(c => c.Kind == Vessel.Crate); var sack = _realm.Chests.First(c => c.Kind == Vessel.Sack);
            Say(_realm.PutIn(barrel, me, Ware.Bread, 12) == 12 && _realm.PutIn(barrel, me, Ware.Ale, 6) == 6 && _realm.PutIn(barrel, me, Ware.Log, 1) == 0, "bread and ale go into the barrel, a log does not");
            int logs = _realm.PutIn(crate, me, Ware.Log, 8); Say(logs > 0 && crate.Weight <= crate.Room + 0.01 && _realm.MoveCoins(crate, me, 1) == 0, $"{logs} logs go into the crate, {crate.Weight:0} of {crate.Room:0} kg; coins do not");
            int fits = _realm.PutIn(sack, me, Ware.Plank, 1000); Say(sack.Weight <= sack.Room + 0.01 && fits < me.Has(Ware.Plank) + fits, $"the sack takes {fits} planks, {sack.Weight:0} of {sack.Room:0} kg, and no more");
            while (_frame.Hour != 12) Take(_frames.Next()); _me.Teleport(Main.V(new Point(mid.X, mid.Y - 1))); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); _chestsAt = -9; await Frames(30); _hud.Visible = false; _rig.Jump(Main.V(new Point(mid.X, mid.Y + 1)), 8, _rig.Yaw, false); await Frames(8); await Snap("01-things-that-hold-things");
            _hud.Visible = true; _me.Teleport(Main.V(new Point(barrel.At.X, barrel.At.Y - 0.7))); await Frames(6); Open("mine"); await Frames(20); await Snap("02-your-barrel");
            // A fireplace on the same floor: it holds the logs put in it, and burns those and nothing else.
            me.Take(Stuff.Block, Realm.BlocksForAHearth); me.Take(Ware.Log, 4); while (me.DayLeft(_realm.Day) < 0.5) Take(_frames.Next()); string? no = _realm.WhyNoHearth(me, patch[0]); var hearth = _realm.MakeHearth(me, patch[0]); Say(hearth != null, "a hearth laid" + (no != null ? ": " + no : ""));
            if (hearth != null)
            {
                double hour = _frame.Hour + _hourPart; bool cold = !_realm.Burns(hearth, hour); int put = _realm.FeedHearth(me, hearth, hour, 2); Say(cold && put == 2 && _realm.Burns(hearth, hour) && _realm.LogsIn(hearth, hour) == 2, $"cold until two logs are put in. {_realm.HearthSays(hearth, hour)}");
                _homeAt = -9; _me.Teleport(Main.V(new Point(patch[0].X + 1.1, patch[0].Y - 0.9))); await Frames(30); Open("mine"); await Frames(20); await Snap("03-your-fireplace");
            }
        }
        catch (Exception e) { GD.PrintErr(e); bad++; }
        finally { RenderingServer.RenderLoopEnabled = true; GD.Print($"hold done, {bad} failing"); GetTree().Quit(bad == 0 ? 0 : 1); }
    }
}
