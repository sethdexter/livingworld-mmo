using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

public partial class OnlineMain
{
    /// <summary>For trying it without hands: walks out to the nearest shared field and looks at it from close by and from as far as one can.</summary>
    async Task ByTheFields(Func<double, Task> wait, Func<string, Task> snap)
    {
        // Only the pictures are drawn: it needs --fixed-fps.
        async Task Shoot(string name) => await snap(name);
        RenderingServer.RenderLoopEnabled = false; var field = _frame!.Commons.Where(c => c.Strips.Length > 5).OrderBy(c => Map.Distance(c.At, MyPoint)).First(); var to = field.Edge.OrderBy(p => Map.Distance(p, MyPoint)).First();
        for (int i = 0; i < 1200 && Map.Distance(MyPoint, to) > 3; i++) { if (i % 8 == 0) { var way = Round(MyPoint, to); _me.Goal = way.Count < 2 ? Main.V(to) : Main.V(way[Math.Min(way.Count - 1, 6)]); } await wait(0.1); }
        _me.Goal = null; _rig.Zoom(2); await wait(2); await Shoot("1-by-the-field"); _rig.Zoom(9); await wait(2); await Shoot("2-from-afar");
        GD.Print($"fields: at {MyPoint}, {Map.Distance(MyPoint, to):0} m from a field of {field.Strips.Length} strips, {_frame.Commons.Length} fields in all");
    }

    /// <summary>For trying land of one's own without hands: the heart set on it, the arrow to it, the pegs round it, and one key to plough until it shows. Whoever runs the server puts the player down there.</summary>
    async Task Plotting(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.05); }
        int Mine() => _frame!.Commons.Sum(c => c.Strips.Count(x => x.Family == -2 && x.State == 1));
        await Till(() => _visit.Aims.Long.Length > 0, 20); Picks("heart:land"); await Till(() => _aim == "land", 10); await wait(0.5); await snap("1-the-way"); string way = $"{_toward?.What}, {_toward?.Metres:0} m";
        await Till(() => _visit.Stands.Prompt.StartsWith("L  "), 20); _rig.Zoom(1.3f); await wait(1.5); string there = _visit.Stands.Prompt; int pegs = _visit.Pegs.Length; await snap("2-pegged-out"); _visit.Do("land"); await Till(() => _visit.Page != null, 5); await wait(0.5); await snap("3-the-page"); _visit.Do("ground"); await wait(1); _visit.Do("close");
        await Till(() => _visit.Stands.Prompt.StartsWith("F  "), 20); string ask = _visit.Stands.Prompt; _visit.Do("use"); long hour = Protocol.HourOf(_frame!); await Till(() => Mine() > 0, 30); await Till(() => false, 20); await snap("4-ploughed");
        GD.Print($"plot: way '{way}', there '{there}', {pegs} pegged, then '{ask}', {Mine()} parts ploughed, same hour {hour == Protocol.HourOf(_frame!)}, doing {_visit.Stands.Doing}, told '{string.Join(" / ", _told)}'");
    }
}

/// <summary>Stakes in the ground with a line between them, round a strip of land.</summary>
public partial class Pegs : Node3D
{
    readonly MeshInstance3D _all = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; Point[][] _shown = Array.Empty<Point[]>();
    public override void _Ready() { _all.MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://solid.gdshader") }; AddChild(_all); }
    public void Round(List<Point[]> plots)
    {
        if (plots.Count == _shown.Length && plots.Zip(_shown).All(p => p.First.AsSpan().SequenceEqual(p.Second))) return; _shown = plots.ToArray(); if (plots.Count == 0) { _all.Mesh = null; return; }
        var b = new MeshBuilder(); var wood = new Color(0.72f, 0.6f, 0.4f); var line = new Color(0.8f, 0.74f, 0.58f);
        foreach (var plot in plots)
            for (int i = 0; i < plot.Length; i++)
            {
                Vector3 from = Main.V(plot[i]), to = Main.V(plot[(i + 1) % plot.Length]), on = to - from; float far = on.Length(); if (far < 0.1f) continue; float turn = Mathf.Atan2(-on.Z, on.X); int n = Math.Max(1, (int)(far / 7));
                for (int k = 0; k < n; k++) { b.Xf = new Transform3D(new Basis(Vector3.Up, turn), from + on * k / n); b.Box(new Vector3(0, 0, 0), new Vector3(0.11f, k == 0 ? 1.0f : 0.7f, 0.11f), wood); }
                b.Xf = new Transform3D(new Basis(Vector3.Up, turn), from + on / 2); b.Box(new Vector3(0, 0.56f, 0), new Vector3(far, 0.035f, 0.035f), line);
            }
        b.Xf = Transform3D.Identity; _all.Mesh = b.Build();
    }
}
