using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;
using Looks = LivingWorld.Net.Figure;

// A day lived by a craft, as a guest of a server, doing what the list says: the pictures of it.
public partial class OnlineMain
{
    /// <summary>The server that is run for it puts the player wherever the list sends them. What is done there is done with the keys and buttons anybody has.</summary>
    async Task Crafting(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.05); }
        async Task Use() { for (int i = 0; i < 4 && _visit.Page == null; i++) { _visit.Do("use"); await Till(() => _visit.Page != null || _visit.Stands.Doing != Busy.None, 2); if (_visit.Stands.Doing != Busy.None) return; } }
        async Task Agrees(string name) { _visit.Do("even"); await wait(1); await snap(name); if (_visit.Page?.Box is { Can: true } box) _visit.Do($"shake:{box.Stamp}"); await wait(0.8); _visit.Do("close"); await wait(0.5); }
        await Till(() => _visit.Aims.Long.Length > 0, 20); Picks("heart:trade"); await Till(() => _visit.Aims.Heart == "trade" && _visit.Aims.Here.Any(p => p.Id is "tool" or "craft.day.best"), 12); await wait(4); await snap("1-what-the-list-says"); _visit.Do("shop"); await wait(1.2); await snap("2-what-pays-here"); _visit.Do("close"); await wait(0.5); string last = "";
        for (int step = 0; step < 9; step++)
        {
            if ((_visit.Aims.Here.FirstOrDefault(p => p.Id == "tool") ?? _visit.Aims.Here.FirstOrDefault(p => p.Id == "craft.day.best")) is not { } p || p.What == last) { await wait(3); if (step > 6) break; continue; } last = p.What; _aim = p.Id; await Till(() => Map.Distance(MyPoint, p.At) < 4, 8); await wait(1); var words = p.What.Split(' ');
            if (p.What.StartsWith("Buy")) { await Use(); var w = Enum.GetValues<Ware>().FirstOrDefault(w => p.Id == "tool" ? Callings.Tool(w) && p.What.Contains(w.ToString(), StringComparison.OrdinalIgnoreCase) : p.What.Contains($" {Realm.Counted(int.TryParse(words[1], out int m) ? m : 1, w)[(words[1].Length + 1)..]} from"), Ware.Hammer); _visit.Do($"lift:{(int)w}:{(int.TryParse(words[1], out int n) ? n : 1)}"); await wait(0.6); await Agrees($"3-buying-{step}"); }
            else if (p.What.EndsWith("for a day")) { await Use(); await wait(0.5); if (_visit.Page?.Box?.Pledges.Select(x => x.Id).FirstOrDefault(i => i.StartsWith("bench.")) is { } id) { _visit.Do($"want:{id}"); await wait(0.6); await Agrees($"3-a-bench-{step}"); } }
            else if (p.What.StartsWith("Work as") || p.What.StartsWith("Put ")) { await Use(); await wait(3); await snap($"4-at-work-{step}"); await Till(() => _visit.Stands.Doing == Busy.None, 60); await wait(1); await snap($"5-done-{step}"); }
            await wait(4);
        }
        GD.Print($"craft: told '{string.Join(" / ", _told)}'");
    }

    /// <summary>A stall of one's own, from taking it to fetching what it took. The server that is run for it has given the player a bakery, and lets days go by once there are goods on the stall.</summary>
    async Task Stalling(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.05); }
        async Task Press(Func<Knob, bool> which) { if (_visit.Page?.Lines.SelectMany(l => l.Knobs).FirstOrDefault(k => k.Can && which(k)) is { Id: not null } k) { _visit.Do(k.Id); await wait(0.8); } }
        await Till(() => _visit.Aims.Long.Length > 0, 60); Picks("heart:stall"); await Till(() => _visit.Aims.Heart == "stall" && _visit.Aims.Here.Any(p => p.Id == "stall.best"), 30); await wait(3); await snap("1-what-the-list-says"); string last = ""; ulong stocked = 0;
        for (int step = 0; step < 40; step++)
        {
            // What it has taken can be fetched whenever its keeper comes by, whatever the list says is to be done next.
            if (stocked > 0 && Time.GetTicksMsec() > stocked + 16000)
            {
                _visit.Do("mine"); await Till(() => _visit.Page != null, 4); await wait(0.5); await Press(k => k.Id == "stall");
                if (_visit.Page?.Lines.SelectMany(l => l.Knobs).Any(k => k.Can && k.Label.Contains("leaving three days")) == true) { await snap("7-what-it-took"); await Press(k => k.Label.Contains("leaving three days")); await wait(0.5); await snap("8-fetched"); break; }
                _visit.Do("close"); stocked = Time.GetTicksMsec(); await wait(1);
            }
            if (_visit.Aims.Here.FirstOrDefault(p => p.Id == "stall.best") is not { } p || p.What == last) { await wait(2); continue; }
            last = p.What; _aim = p.Id; await Till(() => Map.Distance(MyPoint, p.At) < 20, 8); await wait(1); _visit.Do("mine"); await Till(() => _visit.Page != null, 4); await wait(0.5);
            if (p.What.StartsWith("Take a stall"))
            {
                await snap("2-taking-the-ground"); await Press(k => k.Id == "plot");
                bool CanBuild() => _visit.Stands.Prompt.StartsWith("F  build your stall");
                await Till(CanBuild, 5);
                if (!CanBuild()) { GD.PrintErr("No build prompt after buying the stall plot."); break; }
                _visit.Do("use"); await Till(() => _visit.Page?.Title.StartsWith("Your stall") == true, 5); await snap("3-an-empty-stall");
            }
            else
            {
                await Press(k => k.Id == "stall");
                if (p.What.StartsWith("Find")) { await Press(k => k.Id == "till:100"); await Press(k => k.Id == "hands"); if (_visit.Page?.Box?.Pledges.Select(x => x.Id).FirstOrDefault(i => i.StartsWith("clerk.")) is { } id) { _visit.Do($"want:{id}"); await wait(0.8); await snap("4-a-helper"); if (_visit.Page?.Box is { } box) _visit.Do($"shake:{box.Stamp}"); await wait(0.8); } }
                else if (p.What.StartsWith("Put your")) { foreach (var w in Enum.GetValues<Ware>().Where(w => p.What.Contains(Realm.Named(w)))) await Press(k => k.Id.StartsWith($"shelve:{(int)w}:")); await snap("5-goods-on-the-stall"); _visit.Do("close"); await wait(1.5); await snap("6-the-stall"); if (stocked == 0) stocked = Time.GetTicksMsec(); }
                else if (p.What.StartsWith("Fetch")) { await snap("7-what-it-took"); await Press(k => k.Label.Contains("leaving three days")); await wait(0.5); await snap("8-fetched"); break; }
            }
            _visit.Do("close"); await wait(2);
        }
        GD.Print($"craft: told '{string.Join(" / ", _told)}'");
    }
}
