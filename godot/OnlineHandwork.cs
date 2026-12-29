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
/// shortcut: pieces are plain shapes made here; give them models when the art has some.
/// </summary>
public partial class OnlineMain
{
    readonly List<Node3D> _pieces = new(); double _handsSince = -1; bool _handsShown;

    MeshInstance3D Lump(Node3D on, Mesh mesh, Vector3 at, Vector3 size, Color? colour, float glow = 0)
    {
        var m = new MeshInstance3D { Mesh = mesh, Position = at, Scale = size }; on.AddChild(m);
        if (colour is { } c) m.MaterialOverride = new StandardMaterial3D { AlbedoColor = c, Roughness = 0.9f, EmissionEnabled = glow > 0, Emission = new Color(1, 0.35f + 0.4f * glow, 0.1f), EmissionEnergyMultiplier = glow * 3 };
        return m;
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
            var box1 = new BoxMesh(); var ball = new SphereMesh { Radius = 0.5f, Height = 1 };
            switch (t.Craft)
            {
                case Job.Baker:
                    // Pale dough, then loaves that brown and at last blacken.
                    var crust = p.Heat < 0.65f ? new Color(0.93f, 0.86f, 0.7f).Lerp(new Color(0.72f, 0.43f, 0.16f), p.Heat / 0.65f) : new Color(0.72f, 0.43f, 0.16f).Lerp(new Color(0.08f, 0.05f, 0.04f), (p.Heat - 0.65f) / 0.35f);
                    if (p.Done < 0.6f) Lump(on, ball, at + new Vector3(0, 0.1f, 0), new Vector3(0.7f - p.Done * 0.3f, 0.26f, 0.5f), crust);
                    else for (int i = 0; i < 8; i++) Lump(on, ball, at + new Vector3((i % 4 - 1.5f) * (p.InFire ? 0.15f : 0.24f), 0.07f, (i / 4 - 0.5f) * (p.InFire ? 0.16f : 0.26f)), new Vector3(0.21f, 0.17f, 0.19f) * (p.InFire ? 0.7f : 1), crust);
                    break;
                case Job.Weaver:
                    // It grows down the front of the loom.
                    float woven = 0.15f + 0.95f * p.Done; Lump(on, box1, new Vector3(0, 1.45f - woven / 2, box.End.Z + 0.02f), new Vector3(1.0f, woven, 0.03f), new Color(0.55f, 0.22f, 0.18f)); break;
                case Job.Tailor:
                    // Cut cloth that comes together into a coat.
                    float apart = 0.35f * (1 - p.Done); var dye = new Color(0.2f, 0.34f, 0.5f); Lump(on, box1, at + new Vector3(0, 0.03f, 0), new Vector3(0.42f, 0.05f, 0.62f), dye);
                    foreach (int side in new[] { -1, 1 }) Lump(on, box1, at + new Vector3(side * (0.3f + apart), 0.03f, -0.2f), new Vector3(0.34f, 0.045f, 0.18f), dye.Lightened(0.08f)); break;
                case Job.Shoemaker:
                    foreach (int side in new[] { -1, 1 }) { if (side > 0 && p.Done < 0.4f) { Lump(on, box1, at + new Vector3(0.3f, 0.01f, 0), new Vector3(0.36f, 0.02f, 0.3f), new Color(0.42f, 0.26f, 0.14f)); break; } var hide = new Color(0.42f, 0.26f, 0.14f); Lump(on, ball, at + new Vector3(side * 0.13f, 0.06f, 0.08f), new Vector3(0.14f, 0.12f, 0.36f), hide); Lump(on, box1, at + new Vector3(side * 0.13f, 0.11f, -0.05f), new Vector3(0.11f, 0.05f + 0.15f * p.Done, 0.12f), hide.Darkened(0.15f)); } break;
                case Job.Smith:
                    // The bar draws out long as it is worked, and glows as hot as it is.
                    Lump(on, box1, at + new Vector3(0, 0.03f, 0), new Vector3(0.3f + 0.5f * p.Done, 0.06f, 0.1f - 0.04f * p.Done), new Color(0.24f, 0.24f, 0.27f), Mathf.Clamp((p.Heat - 0.25f) / 0.6f, 0, 1)); break;
                default: Lump(on, box1, at + new Vector3(0, 0.05f, 0), new Vector3(1.1f, 0.05f + 0.08f * p.Done, 0.3f - 0.1f * p.Done), new Color(0.62f, 0.45f, 0.27f)); break;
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
        async Task Shoot(string name) { RenderingServer.RenderLoopEnabled = true; for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await snap(name); RenderingServer.RenderLoopEnabled = false; }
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
