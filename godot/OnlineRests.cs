using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

public partial class OnlineMain
{
    /// <summary>For pictures, on a server with --taps --opens 20: sits down in the inn, stands at its bar, then goes upstairs and lies down in a bed. With --watch, somebody else in the room takes the pictures of whoever does so.</summary>
    async Task Resting(Func<string, Task> snap, bool watch)
    {
        async Task Real(double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (Time.GetTicksMsec() < end) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task<bool> Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); return so(); }
        async Task Go(Vector3 to) { if (_me.Feet.Y > 0.3f) _me.Goal = to; else _me.Sent = to; await Till(() => _me.Goal == null || new Vector2(to.X - _me.Feet.X, to.Z - _me.Feet.Z).Length() < 0.25f, 20); _me.Goal = null; await Real(0.3); }
        var inn = _frame!.Works.Where(w => w.Plan is "waystation").OrderBy(w => Map.Distance(w.Place.At, MyPoint)).First(); var rooms = Rooms.OfPlan(inn.Plan)!; Vector3 In(float x, float z) => Main.V(Rooms.On(inn.Place, new Stand(x - 0.43f, 0, z, 0)).At);
        async Task Way(params (float X, float Z)[] by) { foreach (var (x, z) in by) { await Go(In(x, z)); var at = Rooms.Here(inn.Place, MyPoint, 0); GD.PrintErr($"rests: for {x}, {z} got to {at.X + 0.43:0.00}, {at.Z:0.00}, up {_me.Feet.Y:0.00}"); } }
        void Note(string what) => GD.PrintErr($"rests: {what}: {_visit.Stands.Doing} hands {_visit.Stands.Hands} body {_visit.Stands.Lies} up {_visit.Stands.LiesUp:0.00}, feet {_me.Feet}, '{_visit.Stands.Prompt}' / {_told.LastOrDefault()}");
        _rig.Zoom(0.3f); _rig.Zoom(1.2f);
        if (watch) { string had = ""; for (int i = 0; i < 200; i++) { await Real(0.7); var them = _visit.About.Values.Where(q => q.Id == _spoke).ToList(); if (them.Count == 0) continue; string now = $"{them[0].Does}-{(them[0].Up > 2 ? "up" : "down")}"; if (now != had && them[0].Does is Does.Seated or Does.Talk or Does.Sleep && now != had) { had = now; await Real(1); GD.PrintErr($"rests: sees {them[0]}"); await snap($"other-{now}"); } } return; }
        _visit.Say("Good evening."); await Real(1);
        async Task Take(string prompt, string name) { bool offered = await Till(() => _visit.Stands.Prompt.Contains(prompt), 10); Note($"{name} offered {offered}"); if (!offered) return; _visit.Do("use"); await Till(() => _visit.Stands.Doing != Busy.None, 10); await Real(1.5); Note(name); await snap(name); await Real(4); }
        async Task Up() { _visit.Do(_visit.Stands.Doing == Busy.Lie ? "lie" : "use"); await Till(() => _visit.Stands.Doing == Busy.None, 10); }
        // The benches at the table are free of an evening more often than not; then the far end of the bar.
        await Way((0.2f, 1), (2, 1), (1.95f, 0.5f)); _me.Face(In(2.6f, 0.25f)); await Take("sit down", "1-sits"); await Up();
        await Way((2, 1), (1.95f, 0.8f)); _me.Face(In(1.9f, 0.35f)); await Take("stand at the bar", "2-stands-at-the-bar"); await Up(); if (_visit.Page != null) _visit.Do("close");
        await Way((2, 1), (0.2f, 1), (-0.3f, 0.3f), (-0.3f, -0.5f), (-1.1f, -0.5f), (-3.35f, -0.5f), (-3.1f, 0.5f), (-1, 1), (0.6f, 1), (0.7f, 1.6f));
        Note("upstairs"); _me.Face(In(1.4f, 1.85f)); await Take("lie down in the bed", "3-lies-in-bed"); await Up(); Note("up again"); await snap("4-up-again");
    }
}
