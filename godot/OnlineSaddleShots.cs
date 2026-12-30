using Godot;
using LivingWorld.Net;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// For looking at people on horseback without hands: the host (--horses) gives newcomers a horse and stands them by a herder on theirs. The player and another get up and ride about. Then the ground, as light as its paintings are and as it is drawn. Only the picture run does this.
public partial class OnlineMain
{
    async Task InTheSaddle(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Till(Func<bool> so, double most) { for (double t = 0; t < most && !so(); t += 0.25) await wait(0.25); }
        double noon = _frame!.Day * 24.0; for (double h = noon; h < noon + 24 * LivingWorld.Sim.World.DaysPerYear && _poseSky == null; h += 0.5) { var sky = LivingWorld.Sim.Sky.At(_visit.Seed, MyPoint, h); if (h % 24 is > 9 and < 15 && sky.Cloud < 0.1 && sky.Frost == 0 && sky.Drought == 0 && sky.Rain == 0) { _poseSky = h; _wet = 0; } }
        _hud.Visible = false; await wait(0.5); _rig.GoalDist = 24; await wait(2); _land.Shade(1, 1, 1); await snap("0-ground-before"); _land.Shade(); await snap("0-ground-after");
        using var mate = new Visit(_sought.Host, _sought.Port); bool over = false; async void Lives() { while (!over) { mate.Step(0.05); await wait(0.05); } } Lives(); await Till(() => mate.Now != null, 20);
        _visit.Do("horse"); mate.Do("horse"); await Till(() => _visit.Stands.Along.Riding && mate.Stands.Along.Riding, 6); GD.PrintErr($"saddle: up {_visit.Stands.Along.Riding}, the other {mate.Stands.Along.Riding}, told '{string.Join(" / ", _told)}'");
        var right = new Vector3(Mathf.Cos(_rig.Yaw), 0, -Mathf.Sin(_rig.Yaw)); _rig.GoalDist = 8; _rig.Pitch = 22; _me.Face(_me.Feet + right * 4); await wait(1.5); await snap("1-sitting-still"); _rig.Yaw += Mathf.Pi / 3; await wait(1); await snap("2-from-the-front"); _hud.Visible = true; OpenBag(true); await wait(1.5); await snap("2a-saddlebags"); _visit.Do($"bag:off:{(int)LivingWorld.Sim.Slings.Saddlebags}"); await wait(1.5); await snap("2b-saddlebags-off"); OpenBag(false); _hud.Visible = false; await wait(1); await snap("2c-they-lie-there"); _rig.Yaw -= Mathf.Pi / 3; await wait(0.5);
        _me.Goal = _me.Feet + right * 200; await wait(1.5); await snap("3-riding"); await wait(0.35); await snap("4-riding"); _me.Goal = null; await wait(0.5);
        // The other player and whoever of the land is up on a horse, as this one sees them.
        foreach (var (who, name) in new (Func<Body, bool>, string)[] { (b => b.Shown.DistanceTo(Main.V(mate.At)) < 2, "5-another-player"), (b => b.Shown.DistanceTo(Main.V(mate.At)) >= 2, "6-a-villager") })
        {
            Body? Seen() => _folkSeen.Values.Where(b => b.Is.Along.Riding && who(b)).OrderBy(b => b.Shown.DistanceTo(_me.Feet)).FirstOrDefault(); await Till(() => Seen() != null, 25);
            if (Seen() is not { } b) { GD.PrintErr($"saddle: nobody for {name}"); continue; } for (int i = 0; i < 12; i++) { _tour = b.Shown + Vector3.Up * 1.3f; await wait(0.1); } await snap(name); GD.PrintErr($"saddle: {name} {b.Is.Figure} {b.Is.Does}"); _tour = null;
        }
        over = true; _poseSky = null;
    }
}
