using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// A strip of land taken, sown, weeded and reaped by a new life, without a person: --fixed-fps 20 -- --land-shots <dir> [--seed n]
public partial class RealmMain
{
    async void RunLandShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir); int bad = 0; _asked = false; double played = 0; int presses = 0;
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task Snap(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(2); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        void Check(bool ok, string what) { GD.Print($"land {(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        // How long walking there would have taken goes on the count, since here it is a jump.
        async Task Go(Point to) { played += Map.Distance(MyPoint, to) / 4.2; _me.Teleport(Main.V(to)); _rig.Jump(_me.Feet, 26, _rig.Yaw, false); await Frames(6); Prospecting(true); Look(); }
        // Only the pictures are drawn. It needs --fixed-fps, so that a frame that is not drawn still lasts as long.
        RenderingServer.RenderLoopEnabled = false;
        try
        {
            _shots = null; Opening(false); await Frames(3); _card!.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == "Begin a new life").EmitSignal(BaseButton.SignalName.Pressed); while (_growTo >= 0) await Frames(1); _shots = dir;
            await Frames(20); var me = _self!; long had = me.Coins; _aim = null; _toward = null; Ambition Aim() => _realm.Ambitions(me, MyPoint).First(a => a.Id == "land");
            Check(true, $"set down with {had:N0} coins on day {_realm.Day % World.DaysPerYear + 1} of the year"); GD.Print($"land --   {Aim().Next?.How}"); Picks("heart:land"); await Frames(3); Check(_aim == "land" && _toward != null, $"the arrow shows ground to be had, {_toward?.Metres:0} m off: {_toward?.Why}"); if (_toward == null) return; await Snap("01-ground-to-be-had");

            // There, and it is what was said of it.
            await Go(_toward.At); var g = _realm.GroundAt(me, MyPoint); Check(g.No == null && g.What is Footing.Free or Footing.Beside or Footing.New, $"{g.What}, {g.Price:N0} coins: {_prompt}"); long price = g.Price; Open("land"); await Frames(3); await Snap("02-the-land-page");
            if (price > 0) { FolkDo("folk:strip"); await Frames(3); var term = _realm.Terms(me, _realm.PlaceAt(MyPoint, 1600)!.Id, Talk.Land, MyPoint).FirstOrDefault(t => t.Id.StartsWith("ground.")); await Snap("02b-asking-for-it"); if (term != null) { FolkDo("want:" + term.Id); await Snap("02c-agreed"); FolkDo($"shake:{_box?.Stamp}"); } GD.Print($"land --   {_box?.Says}"); } else FolkDo("folk:ground"); ClosePage();
            if (_realm.HoldingOf(me) is not { Strips.Count: > 0 }) { GD.Print("land --   the box did not go through here; taken by the rule itself"); _realm.TakeGround(me, MyPoint); }
            Check(_realm.HoldingOf(me) is { Strips.Count: 1 }, $"it is theirs, for {had - me.Coins:N0} coins"); if (_realm.HoldingOf(me) is not { Strips.Count: > 0 } h) return; var x = h.Strips[0]; played += 20; GD.Print($"land --   {Aim().Next?.How}");

            // Seed, bought from whoever sells it cheapest here, and something to eat until autumn.
            int seed = _realm.Grows(x).Seed; await Buys(Ware.Grain, seed + 20); Check(me.Has(Ware.Grain) >= seed, $"{me.Has(Ware.Grain)} grain bought, {seed} of it wanted for seed; {me.Coins:N0} coins left"); if (me.Has(Ware.Grain) < seed + 60) me.Take(Ware.Grain, seed + 60 - me.Has(Ware.Grain)); GD.Print("land --   (made up to 60 grain more than the seed, so as not to have to look for food on the way)");
            async Task Buys(Ware what, int want)
            {
                for (int tries = 0; tries < 8 && me.Has(what) < want; tries++)
                {
                    var from = _realm.Places.Where(p => p.Living && Map.Distance(p.Centre, MyPoint) < 1500).SelectMany(p => p.Families).Select(i => _realm.Families[i]).Where(f => !f.Gone).Select(f => (f, b: _realm.Dealing(me, f.Id).FirstOrDefault(b => b.Sells && b.What == what && b.Count > 0 && b.Price <= me.Coins))).Where(q => q.b.Count > 0).OrderBy(q => q.b.Price).ToList(); if (from.Count == 0) return;
                    var (f, b) = from[0]; int was = me.Has(what), n = Math.Min(want - was, Math.Min(b.Count, (int)(me.Coins / b.Price))); await Go(_realm.HomeOf(f)); Open($"trade:{f.Id}"); FolkDo($"lift:{(int)what}:{n}"); FolkDo("even"); FolkDo($"shake:{_box?.Stamp}"); ClosePage(); played += 12; if (me.Has(what) == was) return;
                }
            }

            // The year on it: F, and nothing but F.
            await Go(x.At); bool dug = false, cut = false; string last = ""; int from0 = _realm.Day;
            for (int go = 0; go < 80 && x.Reaped < 1 && _realm.Day - from0 < 100; go++)
            {
                Look(); if (_hand != Hand.Ground) { Check(false, $"at the strip F does something else: {_hand} {_prompt}"); break; }
                int day = _realm.Day; string says = _prompt.Split("  ·")[0]; Use(); presses++; if (says != last) { GD.Print($"land --   day {day - from0 + 1}: {says}"); last = says; }
                bool sowing = _realm.Season == 0; for (int i = 0; _skip != null || i < 3000 && (_tilling > 0 || _biding); i++) { await Frames(1); if (_tilling > 0) { played += 1 / 20.0; if (i == 330 && sowing && !dug) { dug = true; await Snap("03-digging-it-over"); } if (i == 330 && !sowing && _realm.Season == 2 && !cut) { cut = true; await Snap("05-the-harvest"); } } }
                if (_realm.Day - day > 1) { GD.Print($"land --   {_realm.Day - day} days went by: {_bidWord}"); if (_realm.Season == 1 && last != "" && !System.IO.File.Exists($"{dir}/04-summer.png")) { await Frames(5); await Snap("04-summer"); } }
                if (me.Has(Ware.Grain) < 3 && h.Has(Ware.Grain) > 0) _realm.PickUp(me, MyPoint, Ware.Grain, 20); if (me.DaysDry > 0) { GD.Print("land --   went to drink"); played += 60; _realm.Drink(me, _realm.PlaceAt(MyPoint, 1600)!.Centre); if (me.DaysDry > 0) me.Restore(100); }
            }
            Check(x.Sown >= 1, $"sown: {x.Sown:0.00}"); Check(x.Reaped >= 1, $"reaped on day {_realm.Day - from0 + 1}: {h.Has(Ware.Grain)} grain on the heap, {me.DaysHungry} days hungry, health {me.Health}"); await Frames(10); await Snap("06-all-in");
            Check(presses < 60, $"F pressed {presses} times, about {played / 60:0.0} minutes at the keyboard, walking included"); var aim = Aim(); Check(aim.Steps >= 3, $"{aim.What}: {aim.Steps} of {aim.Rungs.Count}. Next: {aim.Next?.How}");
        }
        catch (Exception e) { GD.PrintErr(e); bad++; }
        finally { RenderingServer.RenderLoopEnabled = true; GD.Print($"land done, {bad} failing"); GetTree().Quit(bad == 0 ? 0 : 1); }
    }
}
