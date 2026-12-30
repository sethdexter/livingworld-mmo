using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
namespace LivingWorld.View;

// Market stalls: five looks, a family keeping to one of them, and on the counter whatever that stall has most of. Models: assets/v1/kit/market.py for the stalls, godot/things for the goods.
public partial class Land
{
    static readonly string[] StallLooks = { "market_stall_red", "market_stall_green", "market_stall_plain", "market_stall_tarred", "market_stall_boards" };
    const float CounterTop = 0.935f;
    Node3D? _onCounters;

    void OnCounters()
    {
        if (_onCounters == null) AddChild(_onCounters = new Node3D());
        foreach (var old in _onCounters.GetChildren()) old.QueueFree();
        var all = new Dictionary<string, List<Transform3D>>();
        foreach (var counter in _frame.Counters)
        {
            string of = Things.NameOf(counter.Sells); if (!Things.Known(of)) continue;
            if (!all.TryGetValue(of, out var list)) all[of] = list = new();
            // Three rows of them from end to end, each as wide as it is, bent along with the stall under them.
            var seed = (uint)counter.Family; var stall = new Wonk((int)(seed % Wonk.Seeds), 2, 3); var stands = At(counter.At, counter.Facing); stands.Origin = Rise.Up(stands.Origin);
            var box = Things.Lying(of).GetAabb(); float size = Math.Min(1.15f, 0.34f / box.Size.Z), wide = box.Size.X * size + 0.05f; int across = Math.Max(1, (int)(2.1f / wide)); float step = 2.1f / across;
            for (int row = 0; row < 3; row++) for (int k = 0; k < across; k++)
            {
                uint h = Mix((int)(seed * 97 + (uint)(row * 16 + k)), 9); if (h % 11 == 0) continue; float a = Pal.Unit(h >> 4) - 0.5f, b = Pal.Unit(h >> 12) - 0.5f;
                var spot = new Vector3(-1.05f + step * (k + 0.5f) + a * 0.05f, CounterTop, 0.52f - 0.34f * row + b * 0.05f);
                list.Add(stands * new Transform3D(new Basis(Vector3.Up, b * 0.7f).Scaled(Vector3.One * size * (1 + a * 0.12f)), Kit.Bent(stall, spot)));
            }
        }
        foreach (var (of, list) in all)
        {
            if (list.Count == 0) continue;
            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Things.Lying(of), InstanceCount = list.Count }; for (int i = 0; i < list.Count; i++) many.SetInstanceTransform(i, list[i]);
            _onCounters.AddChild(new MultiMeshInstance3D { Multimesh = many, MaterialOverride = Things.Paint() });
        }
    }
}
