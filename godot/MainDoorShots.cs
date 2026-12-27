using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// Every household can be called on: one still adding to its house, one that lodges, one in a tent; and whoever is shunned is told why at the door.
// --fixed-fps 20 -- --door-shots <dir> [--seed n]
public partial class RealmMain
{
    async void RunDoorShots(string dir)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir); int bad = 0; _asked = false;
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task Snap(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(2); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        void Check(bool ok, string what) { GD.Print($"door {(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        void Skip(string what) => GD.Print($"door SKIP {what}");
        async Task To(Point p) { _me.Teleport(Main.V(p)); _houses.SetPlayer(_me.Feet); _houses.MakeSolid(); _rig.Jump(_me.Feet, 22, _rig.Yaw, false); await Frames(6); Look(); }
        void Hour() { Take(_frames.Next()); _hourPart = 0.5; }
        RenderingServer.RenderLoopEnabled = false;
        try
        {
            _shots = null; Opening(false); await Frames(3); _card!.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == "Begin a new life").EmitSignal(BaseButton.SignalName.Pressed); while (_growTo >= 0) await Frames(1); _shots = dir;
            await Frames(30); var me = _self!; while (_frame.Hour != 11) Hour(); await Frames(3);
            var live = _realm.Families.Where(f => f is { Gone: false, Members.Count: > 0 }).ToList();
            // Every household's calling place answers to F, whatever state its house is in.
            int doors = 0, dumb = 0, adding = 0, lodgers = 0, tents = 0; Family? add = null, tent = null, lodger = null; var silent = new List<string>();
            foreach (var f in live)
            {
                var at = _realm.CalledAt(f); await To(at); bool ok = _hand == Hand.Door || _hand == Hand.Person || _hand == Hand.Stall; doors++; if (!ok) { dumb++; if (silent.Count < 5) silent.Add($"{_realm.NameOf(f)} of {_realm.Places[f.Place].Name} ({(string.IsNullOrEmpty(_prompt) ? "nothing" : _prompt)})"); }
                bool roofed = Realm.Roofed(f);
                if (roofed && f.Home is { Complete: false }) { adding++; if (_hand == Hand.Door) add ??= f; }
                if (!roofed && f.LodgesWith >= 0 && !_realm.Families[f.LodgesWith].Gone) { lodgers++; if (_hand == Hand.Door) lodger ??= f; }
                if (!roofed && (f.LodgesWith < 0 || _realm.Families[f.LodgesWith].Gone)) { tents++; if (_hand == Hand.Door) tent ??= f; }
            }
            Check(dumb == 0, $"{doors} households called on, {dumb} where F does nothing{(silent.Count > 0 ? ": " + string.Join("; ", silent) : "")} ({adding} adding to their house, {lodgers} lodging, {tents} in tents)");
            if (add != null) { await To(_realm.CalledAt(add)); Check(_hand == Hand.Door, $"a house being added to: {_prompt}"); Use(); await Frames(3); Check(_page == $"trade:{add.Id}", "and F opens their page"); await Snap("01-a-house-being-added-to"); ClosePage(); } else Skip("no household is adding to its house");
            if (lodger != null) { var host = _realm.Families[lodger.LodgesWith]; await To(_realm.CalledAt(lodger)); Check(_hand == Hand.Door && (_prompt ?? "").Contains(_realm.NameOf(host)), $"the {_realm.NameOf(lodger)} family lodge with the {_realm.NameOf(host)} family, and are sought at that door: {_prompt}"); await Snap("02-where-a-lodging-family-is-sought"); } else Skip("no household lodges");
            if (tent != null)
            {
                await To(tent.Tent.At); Check(_hand == Hand.Door && (_prompt ?? "").Contains("tent"), $"at a tent: {_prompt}"); await Snap("03-at-a-tent"); Use(); await Frames(3); Check(_page == $"trade:{tent.Id}", $"and F opens the {_realm.NameOf(tent)} family's page{(_box != null ? $", {_box.Pledges.Count()} things to agree" : "")}"); await Snap("04-a-family-in-a-tent"); ClosePage();
            }
            else Skip("no household lives in a tent");
            // A wrong done in the open: every door of that village is shut, and says what would open it.
            var town = _realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); int victim = -1; Bargain small = default; _realm.Bring(me, 3000);
            for (int h = 0; h < 60 && victim < 0; h++) { Hour(); if (_frame.Hour is < 9 or > 16) continue; for (int i = 0; i < _frame.Count; i++) if (_realm.Souls[_frame.Walkers[i].Id] is { Clan: < 0, Alive: true, Calling: not Job.Guard } p && p.Grown(_realm.Day) && _realm.Families[p.Family].Place == town.Id && _realm.Families[p.Family].Coins > 200 && _realm.TakesFrom(me, p.Id) && _frames.Where(p.Id, Part, _frame) is { Indoors: false } w && Map.Distance(w.At, town.Centre) < town.Streets.Reach && _realm.Trading(me, p.Family).Where(x => x.Sells && x.Count >= Justice.KnowsWell && x.Price * Justice.KnowsWell <= me.Coins && me.RoomFor(x.What) >= Justice.KnowsWell).OrderBy(x => x.Price).FirstOrDefault() is { Count: > 0 } cheap) { victim = p.Id; small = cheap; break; } }
            if (victim < 0) { Skip($"nobody in {town.Name} with a purse and something to sell was about"); return; }
            var harmed = _realm.Families[_realm.Souls[victim].Family]; await To(_frames.Where(victim, Part, _frame)!.Value.At); Open("person:" + victim);
            for (int k = 0; k < Justice.KnowsWell; k++) { FolkDo($"lift:{(int)small.What}:1"); FolkDo("even"); FolkDo($"shake:{_box?.Stamp}"); }
            FolkDo("folk:rob:" + victim); ClosePage(); var away = new Point(town.Centre.X + town.Streets.Reach + 500, town.Centre.Y);
            for (int h = 0; h < 72 && _realm.FineOn(me, town.Id) <= 0; h++) { await To(away); Hour(); }
            long fine = _realm.FineOn(me, town.Id); if (fine <= 0) { Skip($"robbed {_realm.Souls[victim].Name}, and after three days {town.Name} has no name for it"); return; }
            while (_frame.Hour != 10) { await To(away); Hour(); }
            Family? other = null; foreach (var f in live.Where(f => !f.Gone && f.Place == town.Id && f != harmed && Realm.Roofed(f) && _realm.Shuns(f, me))) { await To(f.Home!.Pitch.Door); if (_hand == Hand.Door) { other = f; break; } } if (other == null) { Skip("nobody else shuns the player"); return; }
            if (me.Coins < fine) _realm.Bring(me, fine - me.Coins);
            await To(other.Home!.Pitch.Door); Check(_hand == Hand.Door, $"{town.Name} wants {fine} coins; at a door: {_prompt}"); Use(); await Frames(3); var rows = new List<TownRow>(); Owed(other, rows);
            Check(_page == $"trade:{other.Id}" && _box == null && rows.Count == 1, $"the {_realm.NameOf(other)} family will not deal, and say what is owed"); await Snap("05-shunned-and-told-why");
            FolkDo("folk:debts"); await Frames(3); Check(_page == "debts" && _box != null && _box.Pledges.Any(t => t.Id == $"fine.{fine}"), "\"Hear what it is and pay\" opens what is owed, in the box"); await Snap("06-what-is-owed");
            long had = me.Coins; FolkDo($"want:fine.{fine}"); FolkDo($"shake:{_box?.Stamp}"); await Frames(3); Check(_realm.FineOn(me, town.Id) == 0 && me.Coins == had - fine, $"paid: {had - me.Coins} coins"); ClosePage();
            await To(other.Home!.Pitch.Door); Use(); await Frames(3); Check(!_realm.Shuns(other, me) && _box != null, $"and the {_realm.NameOf(other)} family deal again"); await Snap("07-the-door-opens-again"); ClosePage();
        }
        catch (Exception e) { GD.PrintErr(e); bad++; }
        finally { RenderingServer.RenderLoopEnabled = true; GD.Print($"door done, {bad} failing"); GetTree().Quit(bad == 0 ? 0 : 1); }
    }
}
