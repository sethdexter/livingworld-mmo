using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
namespace LivingWorld.View;

// Market stalls: five looks, a family keeping to one of them, and on the counter what that stall really has to sell. Models: assets/v1/kit/market.py for the stalls, godot/things for the goods.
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
            // Each ware for sale has its own stretch of the counter, on a little stepped rack, and no more pieces are laid out than there are to sell.
            var wares = new List<(string Of, int Count)>(); for (int k = 0; k < 4; k++) { int slot = (int)(counter.On >> 16 * k & 0xffff); if (slot >> 8 > 0) { string of = Things.NameOf((Ware)(slot & 255)); if (!Things.Known(of)) of = "bundle"; if (Things.Known(of)) wares.Add((of, slot >> 8)); } }
            var seed = (uint)counter.Family;
            // A grocer's: shelves behind whoever serves, a barrel at each end.
            if (counter.Grocer) foreach (var (of, x, z) in new[] { ("cloth_shelf", 0f, -1.25f), ("barrel", -1.5f, -0.3f), ("barrel", 1.5f, -0.3f) })
                if (_kit.Has(of)) { var t = At(counter.At, counter.Facing) * new Transform3D(Basis.Identity, new Vector3(x, 0, z)); t.Origin = new Vector3(t.Origin.X, Rise.At(t.Origin.X, t.Origin.Z), t.Origin.Z); Prop(of).Put(t, seed % Wonk.Seeds, 34, Kit.AllBuilt, 2); }
            if (wares.Count == 0) continue; var stall = new Wonk((int)(seed % Wonk.Seeds), 2, 3); var stands = At(counter.At, counter.Facing);
            float wide = 2.1f / wares.Count;
            for (int s = 0; s < wares.Count; s++)
            {
                var (of, count) = wares[s]; float left = -1.05f + wide * s;
                if (_kit.Has("stall_rack")) Prop("stall_rack").Put(At(counter.At, counter.Facing) * new Transform3D(new Basis(Vector3.Right * (wide - 0.03f), Vector3.Up, Vector3.Back), Kit.Bent(stall, new Vector3(left + wide / 2, CounterTop, 0))), seed % Wonk.Seeds, 34, Kit.AllBuilt, 2);
                if (!all.TryGetValue(of, out var list)) all[of] = list = new();
                var box = Things.Lying(of).GetAabb(); float size = Math.Min(1.15f, Math.Min(0.25f / box.Size.Z, (wide - 0.08f) / box.Size.X));
                int across = Math.Max(1, (int)((wide - 0.05f) / (box.Size.X * size + 0.03f))); float step = (wide - 0.05f) / across;
                for (int i = 0; i < Math.Min(count, across * 3); i++)
                {
                    int row = i / across, k = i % across; uint h = Mix((int)(seed * 97 + (uint)(s * 64 + i)), 9); float a = Pal.Unit(h >> 4) - 0.5f, b = Pal.Unit(h >> 12) - 0.5f;
                    var spot = new Vector3(left + 0.025f + step * (k + 0.5f) + a * 0.02f, CounterTop + (row == 2 ? 0.17f : 0.03f), row == 0 ? 0.42f : row == 1 ? 0.15f : -0.14f);
                    list.Add(stands * new Transform3D(new Basis(Vector3.Up, b * 0.5f).Scaled(Vector3.One * size * (1 + a * 0.08f)), Kit.Bent(stall, spot)));
                }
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
