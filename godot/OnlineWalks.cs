using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

public partial class OnlineMain
{
    Vector3? _sentTo; double _sentAt;
    /// <summary>Sends the feet to a spot the pointer is on, round whatever is known to stand between.</summary>
    void WalkTo(Vector3 spot)
    {
        _sentTo = spot; _sentAt = _time;
        if (_me.Feet.Y > 0.3f || spot.Y > 0.3f) { _me.Sent = spot; return; }
        var way = Wayfinder.Way(_visit.Land, _frame!, MyPoint, new(spot.X, -spot.Z)); _me.SendBy(way.Select((p, i) => i == way.Count - 1 ? spot : Main.V(p)).ToList());
    }
    /// <summary>With the button held they walk after the pointer. The view moves with them, so a new way is looked for only now and then.</summary>
    void WalkAfter(Vector3 spot) { if (_time > _sentAt + 0.3 && (_me.Goal == null || _sentTo is not { } was || was.DistanceTo(spot) > 0.5f)) WalkTo(spot); }

    /// <summary>For trying the way they find, without pictures: sends them to one spot after another about the village and says how many they got to. With --blind, straight as before.</summary>
    async Task Walking(bool blind)
    {
        async Task Real(double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (Time.GetTicksMsec() < end) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        var town = _frame!.Places.OrderBy(p => Map.Distance(p.Centre, MyPoint)).First().Centre; var any = new Random(7); int got = 0, tried = 0; double slow = 0;
        for (ulong until = Time.GetTicksMsec() + 230_000; Time.GetTicksMsec() < until && tried < 14;)
        {
            var to = new Point(town.X + any.NextDouble() * 70 - 35, town.Y + any.NextDouble() * 70 - 35); double far = Map.Distance(to, MyPoint);
            if (far is < 12 or > 45 || _frame.Homes.Any(h => Map.Distance(h.Place.At, to) < 7) || _frame.Works.Any(w => Map.Distance(w.Place.At, to) < 9) || _frame.Counters.Any(c => Map.Distance(c.At, to) < 2.5) || Protocol.Deep(_visit.Land, _frame, to)) continue;
            tried++; var from = MyPoint; var clock = System.Diagnostics.Stopwatch.StartNew(); var way = Wayfinder.Way(_visit.Land, _frame, from, to); slow = Math.Max(slow, clock.Elapsed.TotalMilliseconds); double length = TownPlan.Length(way.Prepend(from).ToList()), began = _time;
            if (blind) _me.Sent = Main.V(to); else WalkTo(Main.V(to)); while (_me.Goal != null && _time < began + length / 1.9 * 1.6 + 6) await Real(0.05);
            double left = Map.Distance(MyPoint, to); if (left < 1.2) got++; GD.PrintErr($"walks: {far:0} m off, {length:0} m round by {way.Count}: {(left < 1.2 ? "there" : $"stopped {left:0.0} m short")} after {_time - began:0} s of {length / 1.9:0}"); _me.Goal = null; await Real(0.2);
        }
        GD.PrintErr($"walks: got to {got} of {tried}, slowest look {slow:0} ms");
    }
}
