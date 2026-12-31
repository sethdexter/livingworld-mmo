using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
using Looks = LivingWorld.Net.Figure;
namespace LivingWorld.View;

// For looking at it without hands: the people of the land close up, oneself among them.
public partial class OnlineMain
{
    bool _poseHood;
    /// <summary>For the pictures only: people in each kind of armour beside whoever is played, drawn as the crowd draws everybody it is told of.</summary>
    void InArmour()
    {
        for (int i = 0; i < 6; i++) _extras.Add(new Crowd.Extra(900 + i, Look.Commoner, Job.None, _me.Feet + new Vector3(0, 0.02f, 0) + new Basis(Vector3.Up, _rig.Yaw) * new Vector3((i < 3 ? i - 3 : i - 2) * 1.25f, 0, 0), _me.Facing, Clip.Idle, i * 0.15f, Worn: Crowd.WornOf(i == 4 ? "Woodcutter" : i == 3 ? "MilitiaSword" : i % 2 == 0 ? "Townsman" : "Townswoman"), Armour: i % 3 + 1));
    }
    /// <summary>For the pictures only: the ground close by and further off, on a clear day, where one stands and then by the nearest well (client --folk --ground).</summary>
    async Task OnGround(Func<double, Task> wait, Func<string, Task> shoot)
    {
        double from = _frame!.Day * 24.0; for (double h = from; h < from + 24 * World.DaysPerYear && _poseSky == null; h += 0.5) { var s = LivingWorld.Sim.Sky.At(_visit.Seed, MyPoint, h); if (h % 24 is > 9 and < 15 && s.Cloud < 0.1 && s.Frost == 0 && s.Drought == 0 && s.Rain == 0) { _poseSky = h; _wet = 0; } }
        var came = new System.Collections.Generic.List<Vector3>();
        for (int stop = 0; stop < 2; stop++)
        {
            if (stop > 0) foreach (var (near, name) in new[] { (0.45f, "close"), (1f, "usual"), (2.6f, "far") }) { _rig.Zoom(near); await wait(1); await shoot($"{stop}-ground-{name}"); _rig.Zoom(1 / near); }
            if (stop == 0 && _frame!.Works.Where(w => w.Plan == "well").Select(w => w.Place.At).OrderBy(p => Map.Distance(p, MyPoint)).FirstOrDefault() is { X: not 0 } well)
                for (int i = 0; i < 500 && Map.Distance(well, MyPoint) > 5; i++) { if (i % 8 == 0) { came.Add(_me.Feet); var way = Round(MyPoint, well); _me.Goal = Main.V(way.Count == 0 ? well : way[Math.Min(way.Count - 1, 2)]); } await wait(0.1); }
            // Then some way back along one's own steps, so that they lie in view.
            if (stop == 0) { for (int k = 2; k <= 8 && k <= came.Count; k++) { _me.Goal = came[^k]; await wait(0.9); } }
            else { _poseArmour = 1; _rig.Zoom(0.36f); _me.Face(_me.Feet + new Vector3(Mathf.Sin(_rig.Yaw), 0, Mathf.Cos(_rig.Yaw)) * 4); await wait(1); await shoot("2-people"); _poseArmour = 0; }
            _me.Goal = null; GD.Print($"ground: {_folkSeen.Values.Count(b => b.Trail.Left)} others have left prints");
        }
        _poseSky = null;
    }
    /// <summary>For the pictures only: the middle of the nearest village, the same spot a few seconds apart, then a room with somebody at work in it; and how much of the time those in sight are on the move (client --folk --potter).</summary>
    async Task Pottering(Func<double, Task> wait, Func<string, Task> shoot)
    {
        async Task Walk(Point to, double near, int most) { for (int i = 0; i < most && Map.Distance(to, MyPoint) > near; i++) { if (i % 8 == 0) { var way = Round(MyPoint, to); _me.Goal = Main.V(way.Count == 0 ? to : way[Math.Min(way.Count - 1, 2)]); } await wait(0.1); } _me.Goal = null; await wait(0.5); }
        static bool Kid(Body b) => b.Is.Figure is Looks.Boy or Looks.Girl; static bool Goes(Body b) => b.Is.Does is Does.Walk or Does.Run or Does.Creep;
        if (_frame!.Works.Where(w => w.Plan == "well").Select(w => w.Place.At).OrderBy(p => Map.Distance(p, MyPoint)).FirstOrDefault() is { X: not 0 } well) await Walk(well, 5, 900);
        int kids = 0, ran = 0, grown = 0, went = 0; var did = new System.Collections.Generic.SortedDictionary<Does, int>();
        for (int i = 0; i < 90; i++) { await wait(1); foreach (var b in _folkSeen.Values) if (b.Placed && !b.Is.Beast && !b.Is.Troll && b.Is.Does != Does.Sleep) { did.TryGetValue(b.Is.Does, out int so); did[b.Is.Does] = so + 1; if (Kid(b)) { kids++; if (Goes(b)) ran++; } else { grown++; if (Goes(b)) went++; } } }
        GD.Print($"potter: {_frame.Hour}h, children on the move {100 * ran / Math.Max(1, kids)}% of the time, the grown {100 * went / Math.Max(1, grown)}%: {string.Join(", ", did.Select(d => $"{d.Key} {d.Value}"))}");
        _hud.Visible = false; bool Under(Body b) => _frame!.Homes.Any(h => h.Livable && Map.Distance(h.Place.At, new Point(b.Shown.X, -b.Shown.Z)) < 4);
        foreach (int stop in new[] { 2, 0, 1 })
        {
            // Where the most children are, where the most of the grown are at their work out of doors, and somebody at work in a house.
            var all = _folkSeen.Values.Where(b => b.Placed && !b.Is.Beast && !b.Is.Troll && b.Is.Up < 0.3 && Under(b) == (stop == 2) && (stop == 0 ? Kid(b) : !Kid(b) && b.Is.Does is Does.Hammer or Does.Fork or Does.Chop or Does.Talk or Does.Serve or Does.Knead or Does.Cook or Does.Saw)).ToList(); GD.Print($"potter: stop {stop}, {all.Count} to picture"); if (all.Count == 0) continue;
            var to = all.OrderByDescending(a => all.Count(o => o.Shown.DistanceTo(a.Shown) < 12) - a.Shown.DistanceTo(_me.Feet) * 0.03f).First().Shown; await Walk(new Point(to.X, -to.Z), stop == 2 ? 1.5 : 6, 500);
            for (int k = 0; k < 3; k++) { await shoot($"potter-{stop}-{k}"); await wait(stop == 2 ? 6 : 2.5); }
        }
    }
    async Task AmongFolk(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Shoot(string name) => await snap(name);
        RenderingServer.RenderLoopEnabled = false; if (OS.GetCmdlineUserArgs().Contains("--ground")) { await OnGround(wait, Shoot); return; } if (OS.GetCmdlineUserArgs().Contains("--potter")) { await Pottering(wait, Shoot); return; } _rig.Zoom(0.22f); await wait(1);
        _me.Face(_me.Feet + new Vector3(Mathf.Sin(_rig.Yaw), 0, Mathf.Cos(_rig.Yaw)) * 4); await wait(1); await Shoot("0-oneself"); GD.Print($"folk: looks {_visit.Stands.Looks} seed {_visit.Stands.Seed}");
        _poseHood = true; await wait(1); await Shoot("0-hood-up"); _rig.Yaw += 1.4f; await wait(1); await Shoot("0-hood-from-the-side"); _poseHood = false; if (OS.GetCmdlineUserArgs().Contains("--only")) return;
        if (OS.GetCmdlineUserArgs().Contains("--armed")) { _visit.Do("arm"); await wait(1.2); await Shoot($"1-armed-{_visit.Stands.Arm}"); _visit.Do("arm"); await wait(1); }
        _rig.Zoom(1.9f); var gone = new System.Collections.Generic.List<Vector3>();
        for (int stop = 0; stop < 3; stop++)
        {
            // To wherever the most people are together, by the lanes.
            if (stop == 0 && _frame!.Works.Where(w => w.Plan == "well").Select(w => w.Place.At).OrderBy(p => Map.Distance(p, MyPoint)).FirstOrDefault() is { X: not 0 } well)
                for (int i = 0; i < 900 && Map.Distance(well, MyPoint) > 5; i++) { if (i % 8 == 0) { var way = Round(MyPoint, well); _me.Goal = Main.V(way.Count == 0 ? well : way[Math.Min(way.Count - 1, 2)]); } await wait(0.1); }
            if (stop > 0) for (int i = 0; i < 700; i++)
            {
                var all = _folkSeen.Values.Where(b => b.Placed && !b.Is.Beast && !b.Is.Troll && b.Is.Up < 0.3 && b.Is.Does is (Does.Walk or Does.Fork or Does.Hammer or Does.Chop or Does.Talk or Does.Serve or Does.Stand) && b.Shown.DistanceTo(_me.Feet) > 0.5f && !gone.Any(g => g.DistanceTo(b.Shown) < 25)).Select(b => b.Shown).ToList(); if (all.Count == 0) { await wait(0.1); continue; }
                var to = all.OrderByDescending(a => all.Count(o => o.DistanceTo(a) < 14) * 6 - a.DistanceTo(_me.Feet) * 0.04f).First(); if (to.DistanceTo(_me.Feet) < 4) break;
                if (i % 8 == 0) { var way = Round(MyPoint, new Point(to.X, -to.Z)); _me.Goal = to.DistanceTo(_me.Feet) < 6 || way.Count == 0 ? to : Main.V(way[Math.Min(way.Count - 1, 2)]); }
                await wait(0.1);
            }
            _me.Goal = null; gone.Add(_me.Feet); await wait(0.6); await Shoot($"{2 + stop}-among-them"); _rig.Yaw += 1.6f; _hud.Visible = false; await wait(0.8); await Shoot($"{2 + stop}-from-the-side"); GD.Print($"folk: stop {stop}, {_folkSeen.Values.Count(b => b.Shown.DistanceTo(_me.Feet) < 12)} within 12 m");
        }
        GD.Print($"folk: {_folkSeen.Count} seen, {_crowd.RoundCount} near");
    }

    readonly System.Collections.Generic.List<Crowd.Extra> _poseThings = new();
    /// <summary>For the pictures only: every tool in somebody's hand, at rest and at work, what hangs on backs, and every thing of the game on the ground (client --things).</summary>
    async Task AllThings(Func<double, Task> wait, Func<string, Task> shoot)
    {
        RenderingServer.RenderLoopEnabled = false; _hud.Visible = false; double noon = _frame!.Day * 24.0; for (double h = noon; h < noon + 24 * World.DaysPerYear && _poseSky == null; h += 0.5) { var sky = LivingWorld.Sim.Sky.At(_visit.Seed, MyPoint, h); if (h % 24 is > 9 and < 15 && sky.Cloud < 0.1 && sky.Frost == 0 && sky.Drought == 0 && sky.Rain == 0) { _poseSky = h; _wet = 0; } }
        // In the open, away from walls and trees; the view goes there and nobody walks.
        var spot = MyPoint; double best = -1; for (int i = 0; i < 900; i++) { double round = i * 2.4, off = 2.2 * Math.Sqrt(i); var p = new Point(MyPoint.X + Math.Cos(round) * off, MyPoint.Y + Math.Sin(round) * off); double free = Math.Min(14, _frame.Homes.Min(h => Map.Distance(h.Place.At, p)) - 3); if (_frame.Works.Any()) free = Math.Min(free, _frame.Works.Min(w => Map.Distance(w.Place.At, p)) - 3); free = Math.Min(free, 14 - _visit.Land.Trees[LivingWorld.Sim.Land.At(p)] * 0.3 - _visit.Land.Trees[LivingWorld.Sim.Land.At(new Point(p.X, p.Y - 8))] * 0.3) - off * 0.05; if (free > best) (best, spot) = (free, p); }
        var stage = Main.V(spot); _tour = stage + Vector3.Up * 0.9f; _rig.Pitch = 24; _rig.GoalDist = 7.5f; await wait(2);
        var right = new Vector3(Mathf.Cos(_rig.Yaw), 0, -Mathf.Sin(_rig.Yaw)); var back = new Vector3(Mathf.Sin(_rig.Yaw), 0, Mathf.Cos(_rig.Yaw)); float toUs = Mathf.Atan2(-back.Z, back.X);
        void Row(System.Collections.Generic.IEnumerable<(Has[] Has, Clip Clip, float Phase)> all, float turned, int wide = 6, float apart = 1.15f) { _poseThings.Clear(); int n = 0; foreach (var (has, clip, phase) in all) { _poseThings.Add(new Crowd.Extra(700 + n * 3, Look.Commoner, Job.None, stage + right * ((n % wide - (wide - 1) / 2f) * apart) - back * (1.2f - n / wide * 2.2f) + Vector3.Up * 0.02f, toUs + turned, clip, phase, Worn: Crowd.WornOf(n % 2 == 0 ? "Townsman" : "Townswoman"), Has: has, Bare: true)); n++; } }
        var holds = Enum.GetValues<Hold>().Skip(1).ToArray();
        for (int p = 0; p * 12 < holds.Length; p++) { Row(holds.Skip(p * 12).Take(12).Select(h => (Things.Of(h, Arm.None, default, Palm.Nothing, Does.Stand), Clip.Idle, 0f)), -0.5f); await wait(0.3); await shoot($"hold-{p}"); }
        Row(new[] { (Hold.Fork, Does.Fork), (Hold.Hoe, Does.Fork), (Hold.Spade, Does.Fork), (Hold.HammerSmith, Does.Hammer), (Hold.Mallet, Does.Hammer), (Hold.WedgeHammer, Does.Mine), (Hold.FishSpear, Does.Stab), (Hold.FishingRod, Does.Stab), (Hold.RollingPin, Does.Knead), (Hold.Cleaver, Does.Chop), (Hold.Mug, Does.Drink), (Hold.Saw, Does.Saw), (Hold.Ladle, Does.Cook), (Hold.Ledger, Does.Serve), (Hold.Scythe, Does.Fork), (Hold.Shears, Does.Knead) }.Select(h => (Things.Of(h.Item1, Arm.None, default, Palm.Nothing, h.Item2), h.Item2 == Does.Cook ? Clip.Stir : h.Item2 == Does.Stab ? Clip.Thrust : WorkAt(h.Item2, 0.5).Clip, 0.4f)), -0.9f); await wait(0.3); await shoot("work");
        Row(new (Hold, Arm, Slung, Palm, Clip, float, float)[] { (Hold.Dagger, Arm.None, default, 0, Clip.Thrust, 0.5f, 0), (Hold.Dagger, Arm.None, default, 0, Clip.Guard, 0.2f, 0), (0, Arm.Longbow, default, 0, Clip.Draw, 0.55f, 0.95f), (0, Arm.Bow, default, 0, Clip.Draw, 0.3f, 0.5f), (0, Arm.Bow, default, 0, Clip.Idle, 0, 0), (0, 0, default, Palm.Paper, Clip.Serve, 0.5f, 0), (0, 0, default, Palm.Coins, Clip.Serve, 0.5f, 0), (0, 0, default, Palm.Goods, Clip.Serve, 0.5f, 0) }.Select(h => (Things.Of(h.Item1, h.Item2, h.Item3, h.Item4, Does.Stand, h.Item7), h.Item5, h.Item6)), -0.9f, 4, 1.3f); await wait(0.3); await shoot("arms");
        var slung = new[] { new Slung(Arm.SwordAndShield, Arm.Bow, 4), new Slung(Arm.Axe, Arm.None, 1), new Slung(Arm.Spear, Arm.Dagger, 2), new Slung(Arm.Maul, Arm.None, 3), new Slung(Arm.Dagger, Arm.None, 1), new Slung(Arm.Longbow, Arm.Hammer, 1), new Slung(Arm.Pick, Arm.None, 0), new Slung(Arm.SwordAndShield, Arm.None, 1) };
        foreach (var (turned, name) in new[] { (Mathf.Pi - 0.4f, "backs"), (-0.6f, "fronts"), (1.2f, "sides") }) { Row(slung.Select(q => (Things.Of(Hold.None, Arm.None, q, Palm.Nothing, Does.Stand), Clip.Idle, 0f)), turned, 4, 1.3f); await wait(0.3); await shoot(name); } _poseThings.Clear(); _rig.Pitch = 40;
        var lying = new System.Collections.Generic.List<Node3D>(); string[] wares = Enumerable.Range(0, 26).Select(i => Things.NameOf((Ware)i)).Concat(new[] { "lantern", "block", "coins", "paper", "key", "dose", "torch", "jack", "mail", "plates", "hood_folded", "arrows", "bundle", "loot_small", "loot_heap", "tax_chest", "strongbox", "loot_large", "gallows" }).ToArray();
        for (int i = 0; i < wares.Length; i++) { var put = Item(wares[i], Rise.Up(stage + right * ((i % 11 - 5) * 0.8f) - back * (1.6f - i / 11 * 1.05f)), toUs - Mathf.Pi / 2 + 0.4f); AddChild(put); lying.Add(put); } await wait(0.3); await shoot("wares"); foreach (var n in lying) n.QueueFree(); _tour = null; _poseSky = null;
    }
}
