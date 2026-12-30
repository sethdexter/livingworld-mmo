using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace LivingWorld.View;

/// <summary>
/// For pictures taken without hands, with two games joined to one server that was started with --camps: one pitches a tent with the
/// build menu, sleeps in it and strikes it; the other stands by and takes a picture of each as it comes over the wire, which is what
/// any other player sees.
/// </summary>
public partial class OnlineMain
{
    async Task Camping(Func<double, Task> wait, Func<string, Task> snap, bool shows)
    {
        // The server keeps the time of day, so whatever waits on it is counted on the wall clock and not in frames.
        async Task<bool> Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); return so(); }
        Task Real(double seconds) => Till(() => false, seconds);
        Thing? Tent() => _visit.Things.Where(t => t.Own == Own.Tent).Cast<Thing?>().FirstOrDefault();
        Knob? Offered(string id) => _visit.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Can && k.Id == id).Cast<Knob?>().FirstOrDefault();
        await Till(() => _visit.Stands.Purse != "" && _frame != null, 20); await Real(2); _rig.Zoom(0.3f); _rig.Zoom(1.2f);
        if (!shows)
        {
            if (!await Till(() => Tent() != null, 150)) { GD.PrintErr("camps: no tent came into sight"); return; }
            var t = Tent()!.Value; var from = new Vector3(t.X - 1.3f, 0, -t.Y + 4.4f); _me.Goal = from; await Till(() => _me.Feet.DistanceTo(from) < 0.6f, 12); _me.Goal = null; _me.Face(new Vector3(t.X, 0, -t.Y)); _rig.Zoom(1.5f); await Real(1.5);
            GD.PrintErr($"camps: another player sees a tent {Map.Distance(new(t.X, t.Y), MyPoint):0.0} m off, opening {t.Grain} degrees"); await snap("seen-1-a-tent-somebody-pitched");
            bool Lies() => _folkSeen.Values.Any(b => b.Is.Does == Does.Sleep && Map.Distance(new(b.Is.X, b.Is.Y), new(t.X, t.Y)) < 3);       // as drawn, which is a moment behind what was heard
            if (await Till(Lies, 120)) { await Real(1.5); await snap("seen-2-asleep-in-their-tent"); } else GD.PrintErr("camps: nobody was seen to lie in it");
            if (await Till(() => Tent() == null, 150)) { await Real(1.5); await snap("seen-3-struck-and-gone"); } else GD.PrintErr("camps: the tent was never struck");
            return;
        }
        // Three steps up the screen from where they stand, opening towards them and the eye: the ghost in the build menu first, then the tent itself.
        var spot = _me.Feet + new Vector3(-2.2f, 0, -2.2f); SetBuilding(true); _built.Part = _built.Parts.Find(p => p.Piece == "camp_tent") ?? _built.Part; _built.Turns = 0;
        _built.Point(spot + Vector3.Up * 20, Vector3.Down, _me.Feet); await Real(1.2);
        GD.PrintErr($"camps: in hand '{_built.Part?.Piece}', problem '{_built.Problem}', pack '{_visit.Stands.Purse}', health {_visit.Body.Health}"); await snap("1-the-tent-in-the-build-menu");
        _visit.PutUp(_yard, "camp_tent", spot.X, spot.Z, 0, 0); await Till(() => Tent() != null, 6); SetBuilding(false); await Real(1.5);
        GD.PrintErr($"camps: tent {(Tent() is { } t0 ? $"at {t0.X:0.0}, {t0.Y:0.0}, opening {t0.Grain} degrees" : "none")}, told '{string.Join(" / ", _told)}', pack '{_visit.Stands.Purse}'"); await snap("2-the-tent-stands");
        if (Tent() is not { } tent) return;
        // To its mouth, then down in it for longer than the quarter of an hour the guide asks.
        _me.Goal = new Vector3(tent.X + 0.3f, 0, -tent.Y + 2f); await Till(() => _visit.Stands.Prompt.Contains("tent"), 8); _me.Goal = null; await Real(12); string prompt = _visit.Stands.Prompt;
        _visit.Do("lie"); await Till(() => _visit.Stands.Doing == Busy.Lie, 4); await Real(3); GD.PrintErr($"camps: prompt '{prompt}', lying {_visit.Stands.Doing}, told '{string.Join(" / ", _told)}'"); await snap("3-asleep-in-the-tent");
        await Real(22); GD.PrintErr($"camps: {_visit.Stands.Sleep}"); await snap("3-asleep-a-while-later"); _visit.Do("lie"); await Till(() => _visit.Stands.Doing != Busy.Lie, 4); await Real(1.5); GD.PrintErr($"camps: up again, told '{string.Join(" / ", _told)}', health {_visit.Body.Health}");
        _visit.Do("mine"); await Till(() => Offered("tentstrike") != null, 5); await Real(0.6); await snap("4-you-and-your-tent");
        GD.PrintErr($"camps: goals {string.Join("; ", _visit.Aims.Long.Select(g => $"{g.What} {g.Rungs.Count(r => r.Done)}/{g.Rungs.Count}"))}");
        _visit.Do("tentstrike"); await Till(() => Tent() == null, 5); _visit.Do("close"); await Real(1.5);
        GD.PrintErr($"camps: struck {Tent() == null}, told '{string.Join(" / ", _told)}', pack '{_visit.Stands.Purse}'"); await snap("5-struck"); await Real(6);
    }
}
