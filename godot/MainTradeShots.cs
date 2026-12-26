using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// Some days lived by a craft by a new life, doing what the list says and nothing else: --fixed-fps 20 -- --trade-shots <dir> [--seed n]
public partial class RealmMain
{
    async void RunTradeShots(string dir, string heart = "trade", int days = 14)
    {
        DirAccess.MakeDirRecursiveAbsolute(dir); int bad = 0; _asked = false; double played = 0; long fetched = 0; var snapped = new HashSet<string>(); var stepsSaid = new List<string>();
        async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task Snap(string name) { if (!snapped.Add(name)) return; RenderingServer.RenderLoopEnabled = true; await Frames(2); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); RenderingServer.RenderLoopEnabled = false; }
        void Check(bool ok, string what) { GD.Print($"trade {(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        // How long walking there would have taken goes on the count, since here it is a jump.
        async Task Go(Point to) { played += Map.Distance(MyPoint, to) / 4.2; _me.Teleport(Main.V(to)); _rig.Jump(_me.Feet, 24, _rig.Yaw, false); await Frames(6); Prospecting(true); Look(); }
        // Only the pictures are drawn. It needs --fixed-fps, so that a frame that is not drawn still lasts as long.
        RenderingServer.RenderLoopEnabled = false;
        try
        {
            _shots = null; Opening(false); await Frames(3); _card!.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.Text == "Begin a new life").EmitSignal(BaseButton.SignalName.Pressed); while (_growTo >= 0) await Frames(1); _shots = dir;
            await Frames(20); var me = _self!; if (heart == "stall") _realm.Bring(me, 1000); long had = me.Coins; // A stall comes after some weeks of earning.
            Picks("heart:" + heart); await Frames(3); Prospecting(true); foreach (var p in _prospects) GD.Print($"trade --   {p.Id}: {p.What}. {p.Why}"); GD.Print($"trade --   {_realm.Ambitions(me, MyPoint).First(a => a.Id == heart).Next?.How}");
            Check(_prospects.Exists(p => p.Id is "craft.day.best" or "tool"), "a day at a craft, or the tool for it, is on the list"); await Snap("01-what-pays-here"); int worked = 0;
            for (int day = 1; day <= days; day++)
            {
                long morning = me.Coins; stepsSaid.Clear(); var doneToday = new HashSet<string>(); string did = ""; int stuck = 0, moves = 0; int today = _realm.Day;
                for (int step = 0; step < 30 && stuck < 2; step++)
                {
                    Prospecting(true); var p = _prospects.FirstOrDefault(p => p.Id == "food" && p.What.StartsWith("Buy") && me.DaysHungry > 0) ?? _prospects.FirstOrDefault(p => p.Id == "stall.best" && !doneToday.Contains(p.What)) ?? _prospects.FirstOrDefault(p => p.Id == "tool") ?? _prospects.FirstOrDefault(p => p.Id == "craft.day.best") ?? _prospects.FirstOrDefault(p => p.Id == "sell.here.best"); if (p == null) break;
                    stepsSaid.Add(p.What); if (_aim != p.Id) Picks(p.Id); await Go(p.At); string was = $"{me.Coins} {me.Weight:0.0} {me.DayLeft(_realm.Day):0.00} {_realm.Benches.Count}"; int family = -1; Ask(() => family = _realm.Families.Where(f => !f.Gone).OrderBy(f => Map.Distance(Realm.Roofed(f) ? f.Home!.Pitch.Door : _realm.HomeOf(f), p.At)).First().Id, wait: true);
                    if (p.Id == "stall.best" && !p.What.StartsWith("Buy"))
                    {
                        doneToday.Add(p.What); GD.Print($"trade --   {p.What}: {p.Why}"); var place = _realm.Places.Where(s => s.Living).OrderBy(s => Map.Distance(s.Centre, p.At)).First(); var b = MyStall(place.Id); played += 8;
                        if (p.What.StartsWith("Take a")) { FolkDo("folk:open"); Check(MyStall(place.Id) != null, "the stall is yours"); await Snap("11-a-stall-of-ones-own"); }
                        else if (b == null) { Check(false, $"{p.What}: no stall there"); break; }
                        else if (p.What.StartsWith("Find somebody")) { Open("stall"); for (int i = 0; i < 2 && b.Till < 200 && me.Coins >= 100; i++) FolkDo("folk:till:100"); Open("hands"); await Frames(3); await Snap("12-who-would-mind-it"); Agree("hands", t => t.Id.StartsWith($"clerk.{b.Id}.")); GD.Print($"trade --   minded by {(b.Clerk < 0 ? "nobody" : _realm.Souls[b.Clerk].Name)}, till {b.Till}"); }
                        else if (p.What.StartsWith("Put your")) { Open("stall"); foreach (var w in Enum.GetValues<Ware>()) if (!Callings.Service(w) && me.Has(w) > 0 && p.What.Contains(Realm.Named(w))) { FolkDo($"folk:shelve:{(int)w}:{_realm.ToSpare(me, w)}"); FolkDo($"folk:ask:{(int)w}:{_realm.GoesFor(place.Market, w)}"); } await Frames(3); await Snap("13-goods-on-the-stall"); }
                        else if (p.What.StartsWith("Fetch")) { Open("stall"); await Frames(3); await Snap("14-what-it-took"); fetched += p.Pay; FolkDo($"folk:till:{-p.Pay}"); }
                        else if (p.What.StartsWith("Give up")) { Open("stall"); FolkDo("folk:shut"); }
                        ClosePage(); continue;
                    }
                    if (p.What.StartsWith("Work as") && p.What.EndsWith("for a day"))
                    {
                        did += p.What[8..^10] + " "; Open($"trade:{family}"); var t = _realm.Terms(me, family, MyPoint).FirstOrDefault(t => t.Id.StartsWith("bench.") && _realm.LivingsHere(me, _realm.PlaceAt(MyPoint, 1000)!, me.DayLeft(_realm.Day)).First(l => l.Family == family).Job == (Job)int.Parse(t.Id.Split('.')[2]));
                        if (t == null) { Check(false, $"{p.What}: the bench is not to be had at that door"); break; } FolkDo($"want:{t.Id}"); FolkDo("even"); await Snap("02-a-bench-for-the-day"); FolkDo($"shake:{_box?.Stamp}"); ClosePage(); played += 10;
                    }
                    else if (p.What.StartsWith("Set up as"))
                    {
                        Open("shop"); await Frames(3); await Snap("03b-a-place-for-it"); var craft = Realm.OwnCrafts.First(c => p.What.EndsWith(" " + c.Name)); GD.Print($"trade --   {ShopDo("beginshop", i => i == 2 ? (int)craft.Job : 0, MyPoint)}"); ClosePage(); did += $"(set up as a {craft.Name}) "; played += 10;
                    }
                    else if (p.What.StartsWith("Work as") || p.What.StartsWith("Put "))
                    {
                        Look(); if (_hand != Hand.Shop) { Check(false, $"at the bench F does something else: {_prompt}"); break; } Use(); for (int i = 0; i < 4000 && _tilling > 0; i++) { await Frames(1); played += 1 / 20.0; if (i == 60) await Snap("03-at-the-bench"); } worked++;
                    }
                    else if (p.What.StartsWith("Carry") || p.What.StartsWith("Go home") || p.What.StartsWith("Look for") || p.What.StartsWith("Fetch") || p.What.StartsWith("Try your")) { GD.Print($"trade --   {p.What}: {p.Why}"); await Snap("04b-to-the-next-village"); if (++moves > 3) break; continue; }
                    else
                    {
                        Open($"trade:{family}"); var deal = _realm.Dealing(me, family);
                        if (p.What.StartsWith("Buy")) { var words = p.What.Split(' '); foreach (var b in deal.Where(b => b.Sells && (p.Id == "tool" ? b.What == Ware.Tool : p.What.Contains(int.TryParse(words[1], out int m) ? $" {Realm.Counted(m, b.What)} " : Realm.Named(b.What)))).Take(1)) FolkDo($"lift:{(int)b.What}:{(int.TryParse(words[1], out int n) ? n : words[1] == "a" ? 1 : Math.Min(6, Math.Min(b.Count, (int)(me.Coins / b.Price))))}"); }
                        else foreach (var b in deal.Where(b => !b.Sells && p.Why.Contains($" {Realm.Named(b.What)}") || p.Why.Contains($" {Realm.Counted(1, b.What)}"))) { int n = p.Why.Split(new[] { ' ', ',', '.' }, StringSplitOptions.RemoveEmptyEntries) is var w && Array.IndexOf(w, Realm.Named(b.What).Split(' ')[0]) is > 0 and var at && int.TryParse(w[at - 1], out int k) ? k : 1; FolkDo($"put:{(int)b.What}:{n}"); }
                        FolkDo("even"); if (!p.What.StartsWith("Buy")) await Snap("04-selling-it"); FolkDo($"shake:{_box?.Stamp}"); string says = _box?.Says ?? ""; ClosePage(); played += 12; if (was == $"{me.Coins} {me.Weight:0.0} {me.DayLeft(_realm.Day):0.00} {_realm.Benches.Count}") GD.Print($"trade --   no deal for \"{p.What}\" ({p.Why}): {says}");
                    }
                    if (was == $"{me.Coins} {me.Weight:0.0} {me.DayLeft(_realm.Day):0.00} {_realm.Benches.Count}") stuck++; else stuck = 0;
                }
                Prospecting(true); GD.Print($"trade --   day {day}: {string.Join("; ", stepsSaid)}: {me.Coins - morning:+#,0;-#,0;0} coins, {me.DayLeft(_realm.Day) * 100:0}% of the day left, carries {string.Join(", ", Enum.GetValues<Ware>().Where(w => me.Has(w) > 0).Select(w => $"{me.Has(w)} {Realm.Named(w)}"))}"); if (day == 1) await Snap("05-the-day-after-the-work");
                FolkDo("folk:morning"); while (_skip != null) await Frames(1); await Frames(5);
            }
            Check(worked > 0 && me.Coins > had / 4, $"{days} days: {had:N0} coins became {me.Coins:N0}{(heart == "stall" ? $", {fetched:N0} fetched from the stall, {_realm.Booths.Where(b => b.Stands && b.Keeper == me).Sum(b => b.Till):N0} in its till" : "")}, about {played / 60:0.0} minutes at the keyboard, walking included; {string.Join(", ", me.Learnt().Select(l => $"{l.What} {Mastery.Level(l.Skill)}"))}"); GD.Print($"trade --   {_realm.Ambitions(me, MyPoint).First(a => a.Id == heart).Next?.How}"); ShowAims(true); await Frames(3); await Snap("06-what-comes-next");
        }
        catch (Exception e) { GD.PrintErr(e); bad++; }
        finally { RenderingServer.RenderLoopEnabled = true; GD.Print($"trade done, {bad} failing"); GetTree().Quit(bad == 0 ? 0 : 1); }
    }
}
