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
    readonly System.Collections.Generic.List<Node3D> _outlaws = new(); Camp[]? _campsOf; Plot[]? _gallowsOf, _taxChestsOf; int _outlawsRise = -1;
    /// <summary>What a band has taken lies by its fire, in a heap as large as it is, and a gallows stands where a place has put one up.</summary>
    void Stand()
    {
        if (_frame == null || ReferenceEquals(_campsOf, _frame.Camps) && ReferenceEquals(_gallowsOf, _frame.Gallows) && ReferenceEquals(_taxChestsOf, _frame.TaxChests) && _outlawsRise == Rise.Version) return; (_campsOf, _gallowsOf, _taxChestsOf, _outlawsRise) = (_frame.Camps, _frame.Gallows, _frame.TaxChests, Rise.Version);
        foreach (var n in _outlaws) n.QueueFree(); _outlaws.Clear();
        void Put(string thing, Point at, double facing) { var n = Item(thing, Rise.Up(Main.V(at)), (float)facing + Mathf.Pi / 2); AddChild(n); _outlaws.Add(n); }
        foreach (var c in _frame.Camps) if (c is { Folk: true, Loot: > 0 }) { double way = c.Id * 2.4 + 3.6; Put(c.Loot switch { 1 => "loot_small", 2 => "loot_heap", _ => "loot_large" }, new(c.Centre.X + 3.9 * Math.Cos(way), c.Centre.Y + 3.9 * Math.Sin(way)), way + Math.PI); }
        foreach (var g in _frame.Gallows) Put("gallows", g.At, g.Facing); foreach (var t in _frame.TaxChests) { Put("tax_chest", t.At, t.Facing); if (Array.Exists(_frame.Works, w => Rooms.OfPlan(w.Plan)?.Covers(w.Place, t.At) == true)) _outlaws[^1].Position += new Vector3(0, Houses.Footing, 0); }      // on the floor of the town hall
    }

    async Task Robbing(Func<double, Task> wait, Func<string, Task> snap)
    {
        for (double h = _frame!.Day * 24.0 + 11; h < (_frame.Day + 2 * World.DaysPerYear) * 24.0; h += 24) if (LivingWorld.Sim.Sky.At(_visit.Seed, MyPoint, h) is { Cloud: < 0.1f, Rain: 0 }) { _poseSky = h; break; }      // a clear sky, so that there is something to see
        _rig.Zoom(1.2f); string what = OS.GetCmdlineUserArgs().SkipWhile(a => a != "--robbers").Skip(1).FirstOrDefault() ?? "";
        if (what == "stop")
        {
            ulong till = Time.GetTicksMsec() + 20_000; while (_visit.Page == null && Time.GetTicksMsec() < till) await wait(0.1); await wait(2); await snap("stop-1"); _rig.Zoom(0.45f); for (int i = 0; i < 3; i++) { _rig.Yaw += 1.6f; await wait(0.6); await snap($"stop-near-{i}"); }
            _visit.Do("held.talk"); await wait(1.5); await snap("stop-2"); _visit.Do("arm"); await wait(0.3); _visit.Do("close"); await wait(24); await snap("stop-3"); for (int i = 0; i < 5; i++) { await wait(1.2); await snap($"stop-fight-{i}"); } await wait(6); await snap("stop-9"); return;
        }
        if (what == "thief")
        {
            _rig.Zoom(1.1f); await wait(1); await snap("thief-0"); _visit.Do("use"); Knob? take = null; ulong till = Time.GetTicksMsec() + 8000; while (take == null && Time.GetTicksMsec() < till) { await wait(0.1); if (_visit.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Id.StartsWith("steal:")).ToArray() is { Length: > 0 } ks) take = ks[0]; }
            GD.PrintErr($"thief: {take?.Id}"); if (take != null) _visit.Do(take.Value.Id); await wait(0.6); _visit.Do("close"); for (int i = 1; i < 9; i++) { await wait(0.5); await snap($"thief-{i}"); } return;
        }
        if (what == "cart")
        {
            // The nearest who has a cart with them, wherever they go; and then the carts that stand by the houses.
            ulong by = Time.GetTicksMsec() + 60_000; while (!_folkSeen.Values.Any(b => b.Placed && b.Is.Along.Cart && b.Shown.DistanceTo(_me.Feet) < 25) && Time.GetTicksMsec() < by) await wait(0.2);
            for (int i = 0; i < 6; i++) { var with = _folkSeen.Values.Where(b => b.Placed && b.Is.Along.Cart).OrderBy(b => b.Shown.DistanceTo(_me.Feet)).FirstOrDefault(); GD.PrintErr($"cart: {_folkSeen.Values.Count(b => b.Is.Along.Cart)} with one, {_visit.Things.Count(t => t.Own == Own.Cart)} stand; load {with?.Is.Along.Load}"); if (with != null) { _tour = with.Shown; if (i == 0) _rig.Zoom(0.6f); } _rig.Yaw += 0.9f; await wait(0.8); if (with != null) _tour = with.Shown; await wait(0.1); await snap($"cart-{i + 1}"); await wait(2); }
            if (_visit.Things.Where(t => t.Own == Own.Cart).OrderBy(t => new Vector3(t.X, 0, -t.Y).DistanceTo(_me.Feet)).Cast<Thing?>().FirstOrDefault() is { } stood) { _tour = new Vector3(stood.X, 0, -stood.Y); await wait(1.5); await snap("cart-7"); } return;
        }
        if (what is "held" or "hanged" or "guard" or "camp" or "cart" or "cell") { await wait(2); await snap($"{what}-1"); _rig.Zoom(0.6f); for (int i = 2; i < 5; i++) { _rig.Yaw += 1.6f; await wait(1.5); await snap($"{what}-{i}"); } return; }
        if (what != "road") { await wait(2); await snap($"{what}-1"); await wait(6); await snap($"{what}-2"); return; }
        ulong end = Time.GetTicksMsec() + 60_000; int near() => _visit.About.Values.Count(s => Map.Distance(new(s.X, s.Y), MyPoint) < 9);
        while (near() < 3 && Time.GetTicksMsec() < end) await wait(0.1);
        for (int i = 0; i < 7; i++) { await wait(2); await snap($"road-{i}"); }
    }
}
