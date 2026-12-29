using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

public partial class OnlineMain
{
    /// <summary>For pictures, on a server with --benches and hours of about 40 seconds: work goes out of the day, sleep gives some of it back, and the land's own people lie down at noon for the same. With --watch, takes the pictures of the others.</summary>
    async Task Napping(Func<double, Task> wait, Func<string, Task> snap, bool watch)
    {
        async Task Real(double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (Time.GetTicksMsec() < end) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task<bool> Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); return so(); }
        async Task Shoot(string name) { RenderingServer.RenderLoopEnabled = true; for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await snap(name); RenderingServer.RenderLoopEnabled = false; }
        async Task Go(Vector3 to, float near = 0.6f) { for (int i = 0; i < 60 && new Vector2(to.X - _me.Feet.X, to.Z - _me.Feet.Z).Length() > near; i++) { var way = Round(MyPoint, new(to.X, -to.Z)); _me.Goal = way.Count < 2 ? to : Main.V(way[Math.Min(way.Count - 1, 3)]); await Real(0.4); } _me.Goal = null; await Real(0.4); }
        double Hour() => _frame!.Hour + Math.Min(_visit.Part, 1); void Note(string what) => GD.PrintErr($"nap: {Hour():0.0} {what}: {_visit.Stands.Purse} / {_visit.Stands.Prompt} / {_told.LastOrDefault()}");
        RenderingServer.RenderLoopEnabled = false; _rig.Zoom(0.3f); _rig.Zoom(1.3f); await Till(() => _visit.Things.Any(t => t.Craft != Job.None), 20);
        if (!watch)
        {
            var b = _visit.Things.First(t => t.Craft == Job.Weaver); await Go(new Vector3(b.X, 0, -b.Y + 1.1f)); _visit.Do("shop"); await Till(() => _visit.Page != null, 5);
            if (_visit.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Can && k.Id.StartsWith("hwbegin")).Cast<Knob?>().FirstOrDefault() is { } begin) _visit.Do(begin.Id); await Real(1); _visit.Do("close"); await Real(1); Note("worked"); await Shoot("1-worked");
            await Go(_me.Feet + new Vector3(0, 0, 5)); _visit.Do("lie"); await Till(() => _visit.Stands.Doing == Busy.Lie, 5); Note("lying"); await Shoot("2-lying-down"); double from = Hour();
            await Till(() => Hour() > from + 2.5, 200); Note("slept"); await Shoot("3-after-some-hours"); _visit.Do("lie"); await Real(1.5); Note("up"); await Shoot("4-up-again"); await Real(200); return;
        }
        // The other by the benches first, then whoever of the land sleeps in the light of noon.
        // With drawing off the clock runs fast, and whoever lies still is forgotten between two words of them: so it stays on here.
        RenderingServer.RenderLoopEnabled = true;
        await Till(() => _visit.About.Values.Any(q => q.Does == Does.Sleep), 60); var seen = new System.Collections.Generic.HashSet<int>();
        for (int shot = 0; shot < 5 && Hour() < 15.5; )
        {
            var all = _visit.About.Values.Where(q => q.Does == Does.Sleep && !seen.Contains(q.Id)).OrderBy(q => Map.Distance(new(q.X, q.Y), MyPoint)).ToList(); GD.PrintErr($"nap: {Hour():0.0} asleep in sight: {string.Join(" ", all.Select(q => $"{q.Id} {q.Figure} {Map.Distance(new(q.X, q.Y), MyPoint):0} m"))}");
            if (all.Count == 0) { await Real(4); continue; } var to = all[0]; seen.Add(to.Id); await Go(new Vector3(to.X - 1.6f, 0, -to.Y + 1.6f), 1.2f); _me.Face(new Vector3(to.X, 0, -to.Y)); await Real(1); await snap($"5-asleep-{++shot}-{to.Id}-{to.Figure}");
        }
    }
}
