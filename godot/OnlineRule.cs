using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

/// <summary>Pictures of who leads a village and of the tax being gathered.</summary>
public partial class OnlineMain
{
    /// <summary>For looking at it without hands: the tax asked for at the doors, whoever leads, and the notice board; or, for one who leads, what they can tell people.</summary>
    async Task Ruling(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task<bool> Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.1); return so(); }
        async Task Go(Func<Seen?> to, float near) { for (int i = 0; i < 60 && to() is { } q && Map.Distance(new(q.X, q.Y), MyPoint) > near; i++) { var way = Round(MyPoint, new(q.X, q.Y)); _me.Goal = way.Count < 2 ? new Vector3(q.X, 0, -q.Y) : Main.V(way[Math.Min(way.Count - 1, 3)]); await wait(0.3); } _me.Goal = null; if (to() is { } p) _me.Face(new Vector3(p.X, 0, -p.Y)); }
        void Note(string what) => GD.PrintErr($"rule: {_frame!.Hour}h {what}: leads {(_visit.Stands.Holds == Hold.StaffLeader)}; {_visit.Stands.Prompt}; {string.Join(" / ", _told.TakeLast(3))}; {string.Join(" | ", _visit.Page?.Lines.Select(l => $"{l.Text} [{string.Join(", ", l.Knobs.Select(k => k.Label))}]") ?? Array.Empty<string>())}");
        _rig.Zoom(0.3f); _rig.Zoom(1.3f); string heard = ""; _visit.Spoke += (_, _, text) => { if (heard == "" && text.StartsWith("The tax for")) heard = text; };
        Seen? Work(string plan) => _frame!.Works.Where(w => w.Plan == plan).OrderBy(w => Map.Distance(w.Place.At, MyPoint)).Select(w => (Seen?)new Seen(0, default, 0, (float)(w.Place.At.X + 1.6 * Math.Cos(w.Place.Facing)), (float)(w.Place.At.Y + 1.6 * Math.Sin(w.Place.Facing)), 0, 0, default, 0, default)).FirstOrDefault();
        if (_visit.Stands.Holds == Hold.StaffLeader && OS.GetCmdlineUserArgs().Contains("--helps"))
        {
            Seen? Chest() => _frame!.TaxChests.OrderBy(t => Map.Distance(t.At, MyPoint)).Select(t => (Seen?)new Seen(0, default, 0, (float)(t.At.X + 1.1 * Math.Cos(t.Facing)), (float)(t.At.Y + 1.1 * Math.Sin(t.Facing)), 0, 0, default, 0, default)).FirstOrDefault();
            await Go(Chest, 0.5f); if (_frame!.TaxChests.OrderBy(t => Map.Distance(t.At, MyPoint)).Cast<Plot?>().FirstOrDefault() is { } c) _me.Face(Main.V(c.At)); await Till(() => _visit.Stands.Prompt.Contains("chest of"), 3); Note("by the chest"); _rig.Zoom(0.8f); _rig.Yaw += 1.6f; await wait(1); await snap("9-the-village-chest");
            _visit.Do("use"); await wait(1.5); if (_visit.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Can && k.Id.StartsWith("taxtake")).Cast<Knob?>().Skip(1).FirstOrDefault() is { } half) { _visit.Do(half.Id); await wait(0.7); Note("took"); await snap("9-taking-from-it"); }
            return;
        }
        if ((_visit.Stands.Holds == Hold.StaffLeader))
        {
            await wait(1); await snap("5-leading-the-village"); var tried = new HashSet<int>(); bool asked = false, told = false, hired = false;
            for (int i = 0; i < 24 && !(hired && (asked && told || OS.GetCmdlineUserArgs().Contains("--guarded"))); i++)
            {
                if (_visit.About.Values.Where(q => !tried.Contains(q.Id) && !q.Beast && !q.Troll && q.Figure is not (LivingWorld.Net.Figure.Girl or LivingWorld.Net.Figure.Boy) && q.Does != Does.Sleep).OrderBy(q => Map.Distance(new(q.X, q.Y), MyPoint)).Cast<Seen?>().FirstOrDefault() is not { } who) { Note("nobody about"); await wait(3); continue; }
                tried.Add(who.Id); await Go(() => _visit.About.TryGetValue(who.Id, out var q) ? q : null, 1.4f); if (!await Till(() => _visit.Stands.Prompt.Contains("speak to"), 2)) { Note($"out of reach, {who.Does}"); continue; } _visit.Do("use"); if (!await Till(() => _visit.Page != null, 4)) continue;
                Knob? Has(string id) => _visit.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Can && k.Id.StartsWith(id)).Cast<Knob?>().LastOrDefault();
                if (!asked && Has("follow") is { } follow) { asked = true; Note("may ask"); await snap("6-asking-them-to-follow"); _visit.Do(follow.Id); await wait(1.5); Note("asked"); await snap("7-what-they-say"); }
                if (Has("steward") is { } keeper && tried.Count == 1) { await snap("13-naming-a-steward"); _visit.Do(keeper.Id); await wait(1.5); Note("named"); await snap("13-the-steward-you-named"); }
                if (!hired && Has("guardhire") is { } hire) { hired = true; await snap("11-asking-them-to-guard"); _visit.Do(hire.Id); await wait(1.5); Note("hired"); await snap("11-a-guard-who-answers-to-you"); }
                if (!told && Has("tax") is { } more) { told = true; Note("may order"); _visit.Do(more.Id.Replace(":1:", ":0:")); await wait(1.5); Note("ordered"); await snap("8-setting-the-tax"); }
                _visit.Do("close"); await wait(0.5);
            }
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("--helps")) { _rig.Zoom(0.8f); await Till(() => _visit.About.Values.Any(q => q.Shows is Palm.Coins or Palm.Goods), 60); await Go(() => _visit.About.Values.Where(q => q.Shows is Palm.Coins or Palm.Goods).Cast<Seen?>().FirstOrDefault(), 2.4f); await wait(0.5); await snap("10-a-leader-helps-themselves"); return; }
        if (OS.GetCmdlineUserArgs().Contains("--steward"))
        {
            Seen? Keeper() => _visit.About.Values.Where(q => q.Hold == Hold.Keys).Cast<Seen?>().FirstOrDefault(); await Till(() => Keeper() != null, 30); await Go(Keeper, 1.5f); await wait(0.5); Note(Keeper() is { } k ? $"the steward, {k.Does}" : "no steward in sight"); await snap("14-a-steward-at-the-chest");
            _visit.Do("use"); await Till(() => _visit.Page != null, 4); Note("spoke"); await snap("14-what-a-steward-is"); return;
        }
        if (OS.GetCmdlineUserArgs().Contains("--guarded"))
        {
            Seen? Bag() => _visit.About.Values.Where(q => q.Shows is Palm.Coins or Palm.Goods).Cast<Seen?>().FirstOrDefault(); bool With() => Bag() is { } b && _visit.About.Values.Any(q => q.Figure is LivingWorld.Net.Figure.Guard or LivingWorld.Net.Figure.Militia && Map.Distance(new(q.X, q.Y), new(b.X, b.Y)) < 2);
            for (int i = 0, still = 0; i < 100 && still < 3; i++) { if (still == 0) await Go(Bag, 3.5f); await wait(1); still = With() ? still + 1 : 0; } Note(With() ? "a guard beside them" : "no guard beside them"); GD.PrintErr("rule: " + string.Join(" ", _visit.About.Values.Where(q => Map.Distance(new(q.X, q.Y), MyPoint) < 25).Select(q => $"{q.Figure} {q.Does}"))); await snap("12-a-guard-goes-with-them"); return;
        }
        Seen? Gatherer() => _visit.About.Values.Where(q => q.Shows is Palm.Coins or Palm.Goods && !q.Leads).Cast<Seen?>().FirstOrDefault();
        if (await Till(() => Gatherer() != null, 60)) { var g = Gatherer()!.Value.Id; await Go(() => _visit.About.TryGetValue(g, out var q) ? q : null, 3); for (int i = 0; i < 2; i++) { heard = ""; for (int k = 0; k < 120 && heard == ""; k++) { await Go(() => _visit.About.TryGetValue(g, out var q) ? q : null, 3.5f); await wait(0.5); } await wait(0.4); await snap($"{i + 1}-the-tax-is-asked-for"); await wait(3.2); Note($"at a door: {heard}"); await snap($"{i + 1}-what-they-answer"); } }
        else Note("nobody gathers here");
        Seen? Leader() => _visit.About.Values.Where(q => q.Leads).Cast<Seen?>().FirstOrDefault();
        if (await Till(() => Leader() != null, 20)) { await Go(Leader, 2.5f); await wait(1); Note($"the leader, {Leader()?.Does}"); await snap("3-who-leads"); _rig.Yaw += Mathf.Pi; await wait(1); await snap("3-who-leads-from-behind"); _rig.Yaw -= Mathf.Pi; } else Note("no leader in sight");
        await Go(() => Work(Realm.NoticeBoard), 1); await Till(() => _visit.Stands.Prompt.Contains("board"), 3); Note("by the board"); if (_visit.Stands.Prompt.Contains("board")) { _visit.Do("use"); await wait(1.5); await snap("4-the-board"); }
    }
}
