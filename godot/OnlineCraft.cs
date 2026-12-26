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
            if (p.What.StartsWith("Buy")) { await Use(); var w = Enum.GetValues<Ware>().FirstOrDefault(w => p.Id == "tool" ? w == Ware.Tool : p.What.Contains($" {Realm.Counted(int.TryParse(words[1], out int m) ? m : 1, w)[(words[1].Length + 1)..]} from"), Ware.Tool); _visit.Do($"lift:{(int)w}:{(int.TryParse(words[1], out int n) ? n : 1)}"); await wait(0.6); await Agrees($"3-buying-{step}"); }
            else if (p.What.EndsWith("for a day")) { await Use(); await wait(0.5); if (_visit.Page?.Box?.Pledges.Select(x => x.Id).FirstOrDefault(i => i.StartsWith("bench.")) is { } id) { _visit.Do($"want:{id}"); await wait(0.6); await Agrees($"3-a-bench-{step}"); } }
            else if (p.What.StartsWith("Work as") || p.What.StartsWith("Put ")) { await Use(); await wait(3); await snap($"4-at-work-{step}"); await Till(() => _visit.Stands.Doing == Busy.None, 60); await wait(1); await snap($"5-done-{step}"); }
            await wait(4);
        }
        GD.Print($"craft: told '{string.Join(" / ", _told)}'");
    }
}
