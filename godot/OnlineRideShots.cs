using Godot;
using LivingWorld.Net;
using System;
using System.Linq;
namespace LivingWorld.View;

// For looking at a passenger wagon without hands: the host (--rides) has stood the newcomer by one with the going paid. They ask, sit down, and ride when it goes in the morning. Only the picture run does this.
public partial class OnlineMain
{
    async System.Threading.Tasks.Task Riding(Func<double, System.Threading.Tasks.Task> wait, Func<string, System.Threading.Tasks.Task> snap)
    {
        async System.Threading.Tasks.Task Till(Func<bool> so, double most) { for (double t = 0; t < most && !so(); t += 0.25) await wait(0.25); }
        var wagon = _visit.Things.Where(t => t.Own == Own.Wagon).OrderBy(t => new Vector3(t.X, 0, -t.Y).DistanceTo(_me.Feet)).Cast<Thing?>().FirstOrDefault();
        GD.PrintErr($"rides: wagon thing {(wagon is { } w ? $"{w.X:0} {w.Y:0}" : "none")}, me {_me.Feet.X:0} {-_me.Feet.Z:0}, prompt '{_visit.Stands.Prompt}'"); if (wagon is { } stands) _me.Face(new Vector3(stands.X, 0, -stands.Y)); _rig.Zoom(0.7f);
        await Till(() => _visit.Stands.Prompt.Contains("wagon"), 6); await snap("1-the-wagon-stands"); _visit.Do("use"); await Till(() => _visit.Page != null, 5); GD.PrintErr($"rides: page '{_visit.Page?.Title}': {string.Join(" / ", _visit.Page?.Lines.Select(l => l.Text + " [" + string.Join(", ", l.Knobs.Select(k => k.Label)) + "]") ?? Array.Empty<string>())}"); await snap("2-asking-at-the-wagon");
        _visit.Do("board"); await Till(() => _visit.Stands.Doing == Busy.Ride, 5); await wait(1.5); GD.PrintErr($"rides: doing {_visit.Stands.Doing}, told '{string.Join(" / ", _told)}'"); await snap("3-sitting-in-it"); var from = _me.Feet;
        await Till(() => _me.Feet.DistanceTo(from) > 60 || _visit.Stands.Doing != Busy.Ride, 400); GD.PrintErr($"rides: {_me.Feet.DistanceTo(from):0} m from the stand, doing {_visit.Stands.Doing}, hour {_frame?.Hour}, told '{string.Join(" / ", _told)}'"); await snap("4-on-the-road"); await wait(4); await snap("5-on-the-road");
        _rig.Zoom(2.0f); await wait(2); await snap("6-from-further-off");
    }
}
