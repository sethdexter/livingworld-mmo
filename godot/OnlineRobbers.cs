using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// Robbers as a guest of a server sees them. The server run for it puts the player where they are: HOST="--robbers road", camp or held.
public partial class OnlineMain
{
    async Task Robbing(Func<double, Task> wait, Func<string, Task> snap)
    {
        _rig.Zoom(1.2f); string what = OS.GetCmdlineUserArgs().SkipWhile(a => a != "--robbers").Skip(1).FirstOrDefault() ?? "";
        if (what == "stop")
        {
            ulong till = Time.GetTicksMsec() + 20_000; while (_visit.Page == null && Time.GetTicksMsec() < till) await wait(0.1); await wait(2); await snap("stop-1");
            _visit.Do("held.talk"); await wait(1.5); await snap("stop-2"); _visit.Do("arm"); await wait(0.3); _visit.Do("close"); await wait(24); await snap("stop-3"); for (int i = 0; i < 5; i++) { await wait(1.2); await snap($"stop-fight-{i}"); } await wait(6); await snap("stop-9"); return;
        }
        if (what == "held") { await wait(2); await snap("held-1"); _rig.Zoom(0.6f); for (int i = 2; i < 5; i++) { _rig.Yaw += 1.6f; await wait(1.5); await snap($"held-{i}"); } return; }
        if (what != "road") { await wait(2); await snap($"{what}-1"); await wait(6); await snap($"{what}-2"); return; }
        ulong end = Time.GetTicksMsec() + 60_000; int near() => _visit.About.Values.Count(s => Map.Distance(new(s.X, s.Y), MyPoint) < 9);
        while (near() < 3 && Time.GetTicksMsec() < end) await wait(0.1);
        for (int i = 0; i < 7; i++) { await wait(2); await snap($"road-{i}"); }
    }
}
