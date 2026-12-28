using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
namespace LivingWorld.View;

// For looking at carts and wagons without hands: a cart behind the player and two wagons going round, close up. Only the picture run sets these.
public partial class OnlineMain
{
    Along? _poseAlong; bool _poseWagons; Vector3 _wagonsRound; float _wagonsGone;

    void PoseWagons(float delta)
    {
        if (!_poseWagons) return; _wagonsGone += 2.4f * delta;
        // Past the player on a winding way, the ox and then the horse eleven metres behind it.
        for (int i = 0; i < 2; i++) { float x = _wagonsGone - 9 - i * 11, z = 2.5f + 1.6f * Mathf.Sin(x * 0.4f); _extras.Add(new Crowd.Extra(900 + i, Look.Carter, Job.None, _wagonsRound + new Vector3(x, 0, z), Mathf.Atan2(-0.64f * Mathf.Cos(x * 0.4f), 1), Clip.Walk, 0, Worn: i == 0 ? Crowd.Wagon : Crowd.HorseWagon)); }
    }

    async System.Threading.Tasks.Task Hauling(Func<double, System.Threading.Tasks.Task> wait, Func<string, System.Threading.Tasks.Task> snap)
    {
        async System.Threading.Tasks.Task Shoot(string name) { RenderingServer.RenderLoopEnabled = true; for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await snap(name); RenderingServer.RenderLoopEnabled = false; }
        RenderingServer.RenderLoopEnabled = false; var start = _me.Feet;
        // Round a corner with each: straight, then sharp to the side.
        async System.Threading.Tasks.Task Turn(string name, Along along) { _poseAlong = along; _me.Goal = start + new Vector3(9, 0, 0); await wait(2.6); await Shoot(name + "-1"); _me.Goal = start + new Vector3(9, 0, 9); await wait(1.0); await Shoot(name + "-2"); await wait(0.5); _me.Goal = start; await wait(4); }
        if (!OS.GetCmdlineUserArgs().Contains("--wagons-only")) { _rig.Zoom(0.45f); await Turn("1-ox", new Along(2, false, false, true, false)); await Turn("2-horse", new Along(0, true, false, true, true)); await Turn("3-by-hand", new Along(0, false, false, true, false, true)); _rig.Zoom(2.2f); }
        _poseAlong = null; _wagonsRound = _me.Feet; _poseWagons = true; _hud.Visible = false; await wait(4.6); await Shoot("4-ox-wagon"); await wait(1); await Shoot("5-ox-wagon"); await wait(3.6); await Shoot("6-horse-wagon"); await wait(1); await Shoot("7-horse-wagon");
    }
}
