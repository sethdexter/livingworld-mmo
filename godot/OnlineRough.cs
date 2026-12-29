using Godot;
using LivingWorld.Net;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

public partial class OnlineMain
{
    /// <summary>For pictures, on a server with --roughs that opens at night (--opens 22): whoever of the land the dark found on the road lies asleep beside it, and nobody asleep is spoken to.</summary>
    async Task Roughing(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task<bool> Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); return so(); }
        Task Real(double seconds) => Till(() => false, seconds);
        await Till(() => _visit.Stands.Purse != "" && _frame != null, 20); await Real(2); _rig.Zoom(0.3f); _rig.Zoom(1.2f); _visit.Do("torch"); await Real(1.5);
        // As drawn, which is a moment behind what was heard.
        Body? Sleeper() => _folkSeen.Values.Where(b => b.Is.Does == Does.Sleep).OrderBy(b => b.Shown.DistanceTo(_me.Feet)).FirstOrDefault();
        if (!await Till(() => Sleeper() != null, 240)) { GD.PrintErr($"roughs: nobody lies asleep in sight at {_frame!.Hour}h; in sight: {string.Join(" ", _visit.About.Values.Select(q => $"{q.Figure}/{q.Does}"))}"); await snap("0-nobody-asleep"); return; }
        var s = Sleeper()!; GD.PrintErr($"roughs: {_frame!.Hour}h, told '{_told.LastOrDefault()}', a {s.Is.Figure} asleep {s.Shown.DistanceTo(_me.Feet):0.0} m off"); await Real(1); await snap("1-asleep-beside-the-road");
        _me.Goal = s.Shown + new Vector3(1.1f, 0, 1.1f); await Till(() => _me.Feet.DistanceTo(s.Shown) < 1.8f, 10); _me.Goal = null; _me.Face(s.Shown); _rig.Zoom(0.6f); await Real(2.5);
        GD.PrintErr($"roughs: beside them the prompt is '{_visit.Stands.Prompt}'"); await snap("2-close-by");
    }
}
