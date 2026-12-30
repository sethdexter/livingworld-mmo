using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// For looking at a wagon company without hands: the host (--company) has given the first two who come a wagon each. This one calls the riders, takes the reins and drives; the other drives along behind. Only the picture run does this.
public partial class OnlineMain
{
    async Task Company(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Till(Func<bool> so, double most) { for (double t = 0; t < most && !so(); t += 0.25) await wait(0.25); }
        void Page() => GD.PrintErr($"company: page '{_visit.Page?.Title}': {string.Join(" / ", _visit.Page?.Lines.Select(l => l.Text + " [" + string.Join(", ", l.Knobs.Select(k => (k.Can ? "" : "-") + k.Id)) + "]") ?? Array.Empty<string>())}");
        Thing? Near(Vector3 at) => _visit.Things.Where(t => t.Own == Own.Wagon).OrderBy(t => new Vector3(t.X, 0, -t.Y).DistanceTo(at)).Cast<Thing?>().FirstOrDefault();
        if (Near(_me.Feet) is not { } mine) { GD.PrintErr("company: no wagon"); return; }
        _me.Face(new Vector3(mine.X, 0, -mine.Y)); _rig.Zoom(0.7f); await Till(() => _visit.Stands.Prompt.Contains("wagon"), 6); GD.PrintErr($"company: prompt '{_visit.Stands.Prompt}'"); _visit.Do("use"); await Till(() => _visit.Page != null, 5); Page(); await snap("1-my-wagon");
        var called = _visit.Page?.Lines.SelectMany(l => l.Knobs).FirstOrDefault(k => k.Id.StartsWith("wg.call") && k.Can) ?? default; string to = called.Id?.Split(':')[1] ?? _visit.Page!.Lines.SelectMany(l => l.Knobs).First(k => k.Id.StartsWith("wg.go")).Id.Split(':')[1];
        if (called.Id != null) { _visit.Do(called.Id); await Till(() => _visit.Page?.Lines.Any(l => l.Text.Contains("of them here") && !l.Text.Contains(", 0 of them here")) == true, 200); Page(); await wait(2); }
        // The other owner comes up and takes their own reins.
        using var mate = new Visit(_sought.Host, _sought.Port); bool over = false; async void Lives() { while (!over) { mate.Step(0.05); await wait(0.05); } } Lives(); await Till(() => mate.Now != null, 20);
        var others = _visit.Things.Where(t => t.Own == Own.Wagon && new Vector2(t.X - mine.X, t.Y - mine.Y).Length() > 3).OrderBy(t => new Vector2(t.X - mine.X, t.Y - mine.Y).Length()).Cast<Thing?>().FirstOrDefault();
        await snap("2-riders-wait"); _visit.Do("wg.go:" + to); await Till(() => _visit.Stands.Doing == Busy.Drive, 5); await wait(1.5); GD.PrintErr($"company: doing {_visit.Stands.Doing}, prompt '{_visit.Stands.Prompt}', told '{string.Join(" / ", _told)}'"); await snap("3-at-the-reins");
        if (others is { } its) { var at = new Point(its.X, its.Y); var from = mate.At; for (int i = 0; i < 10; i++) { mate.Stand(from, 0, Mathf.Atan2((float)(at.Y - from.Y), (float)(at.X - from.X)), Gait.Walk); await wait(0.1); } await Till(() => mate.Stands.Prompt.Contains("your wagon"), 4); GD.PrintErr($"company: the other from {from.X:0} {from.Y:0} at {mate.At.X:0} {mate.At.Y:0}, wagon {at.X:0} {at.Y:0}, mine {mine.X:0} {mine.Y:0}, prompt '{mate.Stands.Prompt}'"); mate.Do("use"); await Till(() => mate.Page != null, 5); mate.Do("wg.reins"); await Till(() => mate.Stands.Doing == Busy.Drive, 5); GD.PrintErr($"company: the other {mate.Stands.Doing}, told {mate.Page?.Title}"); _tour = Main.V(at) + Vector3.Up; _rig.Zoom(0.8f); for (int side = 1; side < 4; side++) { _rig.Yaw += Mathf.Pi / 2; await wait(1.5); await snap($"4-another-owner-{side}"); } _tour = null; _rig.Zoom(0.6f); }
        // Out of the village the way they are bound, the other after them.
        var goal = _visit.Stands.To; var town = _frame!.Places.First(p => p.Id == int.Parse(to)).Centre; var start = _me.Feet; _me.Sent = Main.V(town); bool snapped = false; var trail = new System.Collections.Generic.Queue<Vector3>();
        for (double t = 0; t < 40 && _me.Feet.DistanceTo(start) < 160; t += 0.1)
        {
            await wait(0.1); if (trail.Count == 0 || trail.Last().DistanceTo(_me.Feet) > 0.5f) trail.Enqueue(_me.Feet); if (mate.Stands.Doing == Busy.Drive && trail.Count > 22) { var next = trail.Dequeue(); var way = trail.Peek() - next; mate.Stand(new(next.X, -next.Z), 0, Mathf.Atan2(-way.Z, way.X), Gait.Walk); }
            if (!snapped && _me.Feet.DistanceTo(start) > 40) { snapped = true; await snap("5-driving"); }
        }
        GD.PrintErr($"company: {_me.Feet.DistanceTo(start):0} m on, doing {_visit.Stands.Doing}, told '{string.Join(" / ", _told)}'"); await snap("6-further-on"); _rig.Zoom(1.7f); _rig.Yaw += Mathf.Pi / 2; await wait(1); await snap("7-both-wagons"); _rig.Zoom(0.4f); await wait(1); await snap("8-close-by");
        _visit.Do("alight"); await Till(() => _visit.Stands.Doing != Busy.Drive, 5); await wait(2); await snap("9-got-down"); GD.PrintErr($"company: down, told '{string.Join(" / ", _told)}'"); over = true;
    }
}
