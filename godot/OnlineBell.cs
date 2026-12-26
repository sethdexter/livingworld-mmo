using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;
using Looks = LivingWorld.Net.Figure;

// The bell that is rung when trolls are coming, as a guest of a server: the pictures of it.
public partial class OnlineMain
{
    /// <summary>The bell is heard, the word is given in the trade box, and the village stands. The server that is run for it puts the player where each is to be seen.</summary>
    async Task Belling(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.05); }
        await Till(() => _told.Any(t => t.Contains("The bell rings")), 20); await wait(0.5); await snap("1-the-bell");
        for (int i = 0; i < 6 && _visit.Page == null; i++) { _visit.Do("use"); await Till(() => _visit.Page != null, 2); }
        _visit.Do("muster"); await wait(1.2); string? id = _visit.Page?.Box?.Pledges.Select(p => p.Id).FirstOrDefault(i => i.StartsWith("stand.")); _visit.Do($"want:{id}"); await wait(1.2); await snap("2-your-word"); if (_visit.Page?.Box is { Can: true } box) _visit.Do($"shake:{box.Stamp}"); await wait(1.2); await snap("3-given");
        _visit.Do("close"); _visit.Do("arm"); await wait(1.5); await snap("4-they-stand"); var was = MyPoint; await Till(() => Map.Distance(MyPoint, was) > 15, 150); _rig.Zoom(1.25f);
        await Till(() => _visit.About.Values.Count(s => s.Figure == Looks.TrollWarrior && Map.Distance(new(s.X, s.Y), MyPoint) < 26) > 3, 60); await wait(0.3); await snap("5-the-line"); for (int i = 0; i < 2; i++) { await wait(4); await snap($"5-the-line-{i}"); } await Till(() => _told.Any(t => t.Contains("fall on")), 60); await wait(0.5); await snap("6-after"); GD.Print($"bell: {id}, told '{string.Join(" / ", _told)}'");
    }
}
