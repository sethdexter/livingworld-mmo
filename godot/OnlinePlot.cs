using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

public partial class OnlineMain
{
    /// <summary>For trying it without hands: walks out to the nearest shared field and looks at it from close by and from as far as one can.</summary>
    async Task ByTheFields(Func<double, Task> wait, Func<string, Task> snap)
    {
        // Only the pictures are drawn: it needs --fixed-fps.
        async Task Shoot(string name) { RenderingServer.RenderLoopEnabled = true; for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await snap(name); RenderingServer.RenderLoopEnabled = false; }
        RenderingServer.RenderLoopEnabled = false; var field = _frame!.Commons.Where(c => c.Strips.Length > 5).OrderBy(c => Map.Distance(c.At, MyPoint)).First(); var to = field.Edge.OrderBy(p => Map.Distance(p, MyPoint)).First();
        for (int i = 0; i < 1200 && Map.Distance(MyPoint, to) > 3; i++) { if (i % 8 == 0) { var way = Round(MyPoint, to); _me.Goal = way.Count < 2 ? Main.V(to) : Main.V(way[Math.Min(way.Count - 1, 6)]); } await wait(0.1); }
        _me.Goal = null; _rig.Zoom(2); await wait(2); await Shoot("1-by-the-field"); _rig.Zoom(9); await wait(2); await Shoot("2-from-afar");
        GD.Print($"fields: at {MyPoint}, {Map.Distance(MyPoint, to):0} m from a field of {field.Strips.Length} strips, {_frame.Commons.Length} fields in all");
    }

    /// <summary>For trying land of one's own without hands: the heart set on it, the arrow to it, the pegs round it, and one key to plough until it shows. Whoever runs the server puts the player down there.</summary>
    async Task Plotting(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.05); }
        int Mine() => _frame!.Commons.Sum(c => c.Strips.Count(x => x.Family == -2 && x.State == 1));
        await Till(() => _visit.Aims.Long.Length > 0, 20); Picks("heart:land"); await Till(() => _aim == "land", 10); await wait(0.5); await snap("1-the-way"); string way = $"{_toward?.What}, {_toward?.Metres:0} m";
        await Till(() => _visit.Stands.Prompt.StartsWith("L  "), 20); _rig.Zoom(1.3f); await wait(1.5); string there = _visit.Stands.Prompt; int pegs = _visit.Pegs.Length; await snap("2-pegged-out"); _visit.Do("land"); await Till(() => _visit.Page != null, 5); await wait(0.5); await snap("3-the-page"); _visit.Do("ground"); await wait(1); _visit.Do("close");
        await Till(() => _visit.Stands.Prompt.StartsWith("F  "), 20); string ask = _visit.Stands.Prompt; _visit.Do("use"); long hour = Protocol.HourOf(_frame!); await Till(() => Mine() > 0, 30); await Till(() => false, 20); await snap("4-ploughed");
        GD.Print($"plot: way '{way}', there '{there}', {pegs} pegged, then '{ask}', {Mine()} parts ploughed, same hour {hour == Protocol.HourOf(_frame!)}, doing {_visit.Stands.Doing}, told '{string.Join(" / ", _told)}'");
    }
}
