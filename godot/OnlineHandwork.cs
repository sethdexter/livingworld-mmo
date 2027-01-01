using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

/// <summary>
/// Work by hand as a thing to see: the piece on the bench as it takes shape, glowing in the forge or browning in the oven, and the
/// player's own hands at it. Everybody in sight is told the same of it, so all see the same piece.
/// </summary>
public partial class OnlineMain
{
    readonly List<Node3D> _pieces = new(); double _handsSince = -1; bool _handsShown;
    bool _benchView; (float Dist, float Yaw, float Pitch, bool Shoulder) _benchViewWas;

    /// <summary>Engaging a workstation with an active workpiece brings the camera closer over hands, tools, and stock while remaining live in the shared room.</summary>
    Vector3 BesideTheWorkbench()
    {
        Thing? active = null;
        if (!_bagOpen && !_longOpen && !_guide && _shots == null && _visit.Page is { } page &&
            (page.Title.StartsWith("Your workshop") || page.Title.StartsWith("The workshop of ")))
        {
            active = _visit.Things.Where(t => t.Craft != Job.None && t.Lies != null && Map.Distance(new(t.X, t.Y), MyPoint) <= 3.6)
                .OrderBy(t => Map.Distance(new(t.X, t.Y), MyPoint)).Cast<Thing?>().FirstOrDefault();
        }
        bool want = active != null;
        if (want != _benchView)
        {
            _benchView = want;
            if (want)
            {
                _benchViewWas = (_rig.GoalDist, _rig.Yaw, _rig.Pitch, _rig.Shoulder);
                var b = active!.Value;
                var benchPos = new Vector3(b.X, 0, -b.Y);
                _me.Face(benchPos);
                if (!_rig.Shoulder)
                {
                    _rig.Level = true;
                    _rig.Pitch = 28;
                    _rig.GoalDist = 3.6f;
                    var toBench = benchPos - _me.Feet;
                    _rig.TurnTo(Mathf.Atan2(-toBench.X, -toBench.Z) + 0.55f);
                }
            }
            else if (!_bagOpen && _rig.Level)
            {
                _rig.Level = false;
                (_rig.GoalDist, _, _rig.Pitch, _rig.Shoulder) = _benchViewWas;
                _rig.TurnTo(_benchViewWas.Yaw);
            }
        }
        if (!_benchView || active is not { } on) return Vector3.Zero;
        return (new Vector3(on.X, 0, -on.Y) - _me.Feet) * 0.55f + Vector3.Down * 0.12f;
    }

    /// <summary>The oven or the forge that belongs to a bench stands behind it.</summary>
    static readonly Vector3 Behind = new(0, 0, -1.7f);
    static string? HearthOf(Job craft) => craft switch { Job.Baker => "bread_oven", Job.Smith => "forge", _ => null };

    /// <summary>Lays out what is half made on the benches in sight. Called when what stands about has changed.</summary>
    void LayPieces()
    {
        foreach (var p in _pieces) p.QueueFree(); _pieces.Clear(); var kit = _houses.Kit.Pieces;
        foreach (var t in _laid!)
        {
            if (t.Lies is not { } p || kit.Find(k => k.Name == Callings.Of(t.Craft)!.Bench) is not { } bench) continue;
            var box = bench.Mesh.GetAabb(); var on = new Node3D { Position = Rise.Up(new Vector3(t.X, 0, -t.Y)) }; AddChild(on); _pieces.Add(on); float top = t.Craft == Job.Tailor ? 0.82f : box.End.Y; Vector3 at = new(0, top, 0); if (p.InFire) at = Behind + (t.Craft == Job.Baker ? new Vector3(0, 0.62f, 0.85f) : new Vector3(0, 0.95f, 0.45f));
            void Put(string thing, Vector3 where, float turned = 0, float size = 1, Color? tint = null, float glow = 0) => on.AddChild(Item(thing, where, turned, size, tint, glow));
            switch (t.Craft)
            {
                case Job.Baker:
                    // Pale dough, then loaves that brown and at last blacken.
                    var crust = p.Heat < 0.65f ? Colors.White.Lerp(new Color(0.86f, 0.55f, 0.27f), p.Heat / 0.65f) : new Color(0.86f, 0.55f, 0.27f).Lerp(new Color(0.12f, 0.09f, 0.08f), (p.Heat - 0.65f) / 0.35f); crust = new Color(MathF.Round(crust.R, 1), MathF.Round(crust.G, 1), MathF.Round(crust.B, 1));
                    if (p.Done < 0.6f) { Put("dough", at, 0.2f, 1.25f - p.Done * 0.4f, crust); Put("rolling_pin", at + new Vector3(0.5f, 0.07f, 0.05f), 0.7f); }
                    else for (int i = 0; i < 8; i++) Put("loaf", at + new Vector3((i % 4 - 1.5f) * (p.InFire ? 0.15f : 0.24f), 0, (i / 4 - 0.5f) * (p.InFire ? 0.16f : 0.26f)), i * 1.3f, p.InFire ? 0.62f : 0.95f, crust);
                    break;
                case Job.Weaver:
                    // It grows down the front of the loom.
                    float woven = 0.15f + 0.85f * p.Done; var web = Item("weaving", new Vector3(0, 1.45f, box.End.Z + 0.02f)); web.Scale = new Vector3(1, woven, 1); on.AddChild(web); break;
                case Job.Tailor:
                    // Cut cloth that comes together into a coat.
                    float apart = 0.3f * (1 - p.Done); Put("coat_body", at); foreach (int side in new[] { -1, 1 }) Put("coat_sleeve", at + new Vector3(side * (0.36f + apart), 0, -0.2f), side < 0 ? Mathf.Pi : 0); if (p.Done < 1) Put("shears", at + new Vector3(0.45f, 0.03f, 0.25f), 0.8f); break;
                case Job.Shoemaker:
                    if (p.Of.Gives == Ware.Whip) { Put(p.Done < 0.7f ? "leather_cut" : "whip", at); break; }
                    if (p.Done < 0.4f) { Put("leather_cut", at + new Vector3(-0.12f, 0, 0)); Put("leather_cut", at + new Vector3(0.3f, 0, 0.02f), 2.6f); } else Put(p.Done < 0.9f ? "shoe_half" : "shoes", at + new Vector3(0, 0, 0.04f), 0.3f, 1.15f);
                    Put("awl", at + new Vector3(0.42f, 0.03f, 0.12f), 1.1f); break;
                case Job.Smith:
                    // The bar draws out long as it is worked, and glows as hot as it is.
                    float hot = MathF.Round(Mathf.Clamp((p.Heat - 0.25f) / 0.6f, 0, 1) * 8) / 8; string iron = p.Done < 0.5f || p.Of.Gives == Ware.Iron ? "bar" : "blade"; if (p.Of.Gives is { } tool and not Ware.Iron && p.Done >= 0.95f) { Put(Things.NameOf(tool), at + new Vector3(0, 0.03f, 0), Mathf.Pi / 2); break; } Put(p.Done >= 0.95f && p.Of.Makes != Arm.None ? Things.NameOf(p.Of.Makes) : iron + (hot > 0.1f ? "_hot" : "_iron"), at + new Vector3(0, p.Done >= 0.95f && p.Of.Makes != Arm.None ? 0.04f : 0, 0), Mathf.Pi / 2 * (p.Done >= 0.95f && p.Of.Makes != Arm.None ? 1 : 0), p.Of.Makes == Arm.Dagger && p.Done is >= 0.5f and < 0.95f ? 0.6f : 1, null, hot); break;
                case Job.Chandler:
                    // Bars bent into two frames, and then the horn goes in.
                    if (p.Done < 0.4f) { Put("bar_iron", at + new Vector3(-0.1f, 0, 0), 0.2f); Put("bar_iron", at + new Vector3(0.12f, 0, 0.1f), 1.1f); } else foreach (int side in new[] { -1, 1 }) Put("lantern", at + new Vector3(side * 0.16f, 0, 0), side * 0.4f, 0.6f + 0.4f * p.Done); break;
                case Job.Scribe: Put(p.Done < 0.6f ? "paper" : "ledger", at, 0.2f); Put("quill", at + new Vector3(0.3f, 0.02f, 0), 0.6f); break;
                default:
                    if (p.Of.Gives is { } made and not Ware.Furniture) Put(p.Done < 0.7f ? "stave" : Things.NameOf(made), at, 0); else if (p.Of.Gives == Ware.Furniture) { if (p.Done < 0.7f) Put("plank", at, 0, 1.0f); else Put("furniture", at, 0.4f); } else if (p.Of.Arrows > 0) Put(p.Done < 0.6f ? "plank" : "arrows", at, p.Done < 0.6f ? 0 : 1.5f, p.Done < 0.6f ? 0.8f : 1); else Put("stave", at, 0, p.Of.Makes == Arm.Longbow ? 1.45f : 1);
                    if (p.Done < 1) Put("plane", at + new Vector3(0.35f, 0.1f, 0.2f), 1.2f); break;
            }
            if (p.InFire) on.AddChild(new OmniLight3D { Position = at + new Vector3(0, 0.1f, 0.3f), OmniRange = 4, LightColor = new Color(1f, 0.55f, 0.22f), LightEnergy = 0.8f, ShadowEnabled = false });
        }
    }

    /// <summary>The player's own hands at a bench, turned to it. True while they are at it.</summary>
    bool AtTheBench()
    {
        var does = _visit.Stands.Hands; if (does == Does.Stand || _visit.Stands.Doing != Busy.None) { if (_handsShown) { _handsShown = false; _me.Rest(); } return false; }
        if (!_handsShown) { _handsShown = true; _handsSince = _time; if (_visit.Things.Where(t => t.Craft != Job.None).OrderBy(t => Map.Distance(new(t.X, t.Y), MyPoint)).Cast<Thing?>().FirstOrDefault() is { } b) _me.Face(new Vector3(b.X, 0, -b.Y)); }
        var (clip, phase) = WorkAt(does, _time - _handsSince); _me.Work(clip, phase); return true;
    }
    static Tool HeldAt(Does does) => does switch { Does.Hammer => Tool.Hammer, Does.Saw => Tool.Saw, Does.Chop => Tool.Axe, _ => Tool.None };

    /// <summary>For pictures: with a server started with --benches, makes a piece at each workshop by the page's own buttons. With --watch, stands by instead and takes the pictures of the other.</summary>
    async Task Handworking(Func<double, Task> wait, Func<string, Task> snap, bool watch)
    {
        async Task Real(double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (Time.GetTicksMsec() < end) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task<bool> Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); return so(); }
        async Task Shoot(string name) => await snap(name);
        async Task Go(Vector3 to)
        {
            for (int i = 0; i < 60 && new Vector2(to.X - _me.Feet.X, to.Z - _me.Feet.Z).Length() > 0.6f; i++) { var way = Round(MyPoint, new(to.X, -to.Z)); _me.Goal = way.Count < 2 ? to : Main.V(way[Math.Min(way.Count - 1, 3)]); await Real(0.4); }
            _me.Goal = null; await Real(0.5); GD.PrintErr($"handwork: {new Vector2(to.X - _me.Feet.X, to.Z - _me.Feet.Z).Length():0.0} m from where they meant to stand");
        }
        Knob? Find(string start) => start == "hwbegin" && _visit.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Can && k.Id.StartsWith(start) && Realm.Handworks[int.Parse(k.Id.Split(':')[1])].Gives != null).Cast<Knob?>().FirstOrDefault() is { } ware ? ware : _visit.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Can && k.Id.StartsWith(start)).Cast<Knob?>().FirstOrDefault();
        RenderingServer.RenderLoopEnabled = false; _rig.Zoom(0.3f); _rig.Zoom(1.3f); await Till(() => _visit.Things.Any(t => t.Craft != Job.None), 20);
        if (watch)
        {
            // Beside whichever bench has a piece on it, a picture now and then.
            for (int n = 0; n < 9; n++)
            {
                if (!await Till(() => _visit.Things.Any(t => t.Lies is { Done: > 0.3f }), 90)) break; var b = _visit.Things.First(t => t.Lies != null); await Go(new Vector3(b.X - 2.2f, 0, -b.Y + 2.2f)); _me.Face(new Vector3(b.X, 0, -b.Y));
                await Till(() => _visit.About.Values.Any(q => q.Does is Does.Knead or Does.Hammer or Does.Serve && Map.Distance(new(q.X, q.Y), new(b.X, b.Y)) < 3), 8);
                var who = _visit.About.Values.Where(q => Map.Distance(new(q.X, q.Y), new(b.X, b.Y)) < 3).Select(q => q.Does); await Shoot($"seen-{n}-{b.Craft}"); GD.PrintErr($"handwork: seen {b.Craft}, {b.Lies}, by it {string.Join(",", who)}"); await Real(6);
            }
            return;
        }
        await Real(3);
        foreach (var job in new[] { Job.Baker, Job.Weaver, Job.Tailor, Job.Shoemaker, Job.Smith })
        {
            if (_visit.Things.Where(t => t.Craft == job).Cast<Thing?>().FirstOrDefault() is not { } b) { GD.PrintErr($"handwork: no bench for a {job}"); continue; }
            await Go(new Vector3(b.X, 0, -b.Y + 1.1f)); _visit.Do("shop"); await Till(() => Find("hwbegin") != null, 5);
            if (Find("hwbegin") is not { } begin) { GD.PrintErr($"handwork: nothing to begin as a {job}: {string.Join(" | ", _visit.Page?.Lines.Select(l => l.Text) ?? Array.Empty<string>())}"); continue; }
            _visit.Do(begin.Id); await Real(1); var of = Realm.Handworks[int.Parse(begin.Id.Split(':')[1])]; if (of.Hot) { await Shoot($"{job}-in-the-fire"); await Real(8); _visit.Do("hwfire:0"); await Real(0.5); }
            int all = of.Parts.Sum(p => p.Needs), did = 0;
            for (int part = 0; part < of.Parts.Length; part++) for (int left = of.Parts[part].Needs; left > 0; left -= 2) { _visit.Do($"hwhit:{part}:{Math.Min(2, left)}"); did += 2; await Real(0.8); if (did >= all / 2 && did < all / 2 + 2) await Shoot($"{job}-half-made"); }
            await Real(0.5); await Shoot($"{job}-shaped");
            if (of.Oven) { _visit.Do("hwfire:1"); await Real(14.5); await Shoot($"{job}-in-the-oven"); }
            _visit.Do("hwdone"); await Real(1.2); await Shoot($"{job}-done"); GD.PrintErr($"handwork: {job}: {string.Join(" / ", _told.TakeLast(1))}"); _visit.Do("close"); await Real(1);
        }
    }
}
