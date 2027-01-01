using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// What is marked out and waits for its loads: white where it will stand, whoever's it is, with what has been brought lying at its foot.
public partial class Built
{
    static readonly Color White = new(1, 1, 1, 0.5f), Blue = new(0.35f, 0.6f, 1f, 0.55f); const int MarksAtMost = 250, PlanksInAHeap = 3;
    Marked[] _marks = Array.Empty<Marked>(); Lots _markLots = new(); ShaderMaterial? _white, _blue; int _heapsOn;
    readonly List<(MultiMesh Mesh, MultiMeshInstance3D At)> _marked = new(); readonly List<MeshInstance3D> _heaps = new();
    /// <summary>What stands in the yard in hand and what is marked out in it, as one: the next piece is aimed by both.</summary>
    Lots Planned => _markLots.All.Count == 0 ? Lots : new Lots { All = Lots.All.Concat(_markLots.All).ToList() };
    /// <summary>What is marked out here already just as the piece in hand would stand. A click lays down for it.</summary>
    public Marked? OnMark { get; private set; }
    Marked? MarkAt(Aim aim) => _marks.Where(m => m.Piece.Piece == aim.Part.Piece && Math.Abs(m.LotX + m.Piece.X - aim.X) < 0.1f && Math.Abs(m.LotZ + m.Piece.Z - aim.Z) < 0.1f && Math.Abs(m.Piece.Y - aim.Y) < 0.1f).Cast<Marked?>().FirstOrDefault();

    /// <summary>Shows everything that is marked out near by.</summary>
    /// <param name="yard">The yard in hand.</param>
    public void ShowMarks(Marked[] all, int yard)
    {
        _marks = all; _markLots = new Lots { All = all.Where(m => m.Yard == yard).GroupBy(m => (m.LotX, m.LotZ)).Select(g => new Lot { X = g.Key.LotX, Z = g.Key.LotZ, Pieces = g.Select(m => m.Piece).ToList() }).ToList() };
        if (_white == null)
        {
            
            // Two dots in three are left out, and the boards and beams of it stay to be made out.
            string code = _kit.Ghost.Shader.Code.Replace("mod(floor(FRAGCOORD.x) + floor(FRAGCOORD.y), 2.0) < 1.0", "mod(floor(FRAGCOORD.x) + floor(FRAGCOORD.y), 3.0) >= 1.0").Replace("ghost.rgb * (0.55 + 0.45 * c)", "ghost.rgb * min(vec3(1.0), 0.15 + 1.6 * c)").Replace("ghost.rgb * ghost.a", "ghost.rgb * ghost.a * min(vec3(1.0), 0.15 + 1.6 * c)");
            _white = new ShaderMaterial { Shader = new Shader { Code = code } }; _white.SetShaderParameter("tex", _kit.Ghost.GetShaderParameter("tex")); _white.SetShaderParameter("ghost", White);
            _blue = (ShaderMaterial)_white.Duplicate(); _blue.SetShaderParameter("ghost", Blue);
        }
        int n = 0, h = 0; foreach (var m in all)
        {
            if (n >= MarksAtMost) break; if (!_kit.Has(m.Piece.Piece)) continue;
            if (n == _marked.Count)
            {
                var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, InstanceCount = 1 };
                var node = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = _white, ExtraCullMargin = DrawnWithin + Rise.Most, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(node); _marked.Add((mm, node));
            }
            var (mesh, at) = _marked[n++]; at.MaterialOverride = Realm.IsWorkPiece(m.Piece.Piece) ? _blue : _white; mesh.Mesh = _kit.Pieces[_kit.PieceId(m.Piece.Piece)].Mesh; at.Visible = true; var p = m.Piece;
            mesh.Buffer = new float[] { 1, 0, 0, m.LotX, 0, 1, 0, Houses.Footing, 0, 0, 1, m.LotZ, Lot.SeedAt(m.LotX, m.LotZ), BendSize, Kit.AllBuilt, 2, p.X, p.Y, p.Z, Mathf.DegToRad(p.Turn) };
            // Three planks to a layer, and the blocks beside them.
            int layers = (m.Planks + PlanksInAHeap - 1) / PlanksInAHeap; var foot = new Vector3(m.LotX + p.X, 0, m.LotZ + p.Z); float along = Mathf.DegToRad(p.Turn);
            for (int i = 0; i < layers; i++) Heap("plank", foot + new Vector3(0, Houses.Footing + 0.05f + 0.1f * i, 0), along + (i % 2 == 0 ? 0.04f : -0.05f), 1.2f);
            for (int i = 0; i < m.Blocks; i++) Heap("block", foot + new Vector3(0.45f + 0.36f * (i % 2), Houses.Footing + 0.12f + 0.24f * (i / 4), 0.36f * (i / 2 % 2)), along, 1);
            for (int i = 0; i < m.Many; i++) Heap(Things.NameOf(m.Of), foot + new Vector3(-0.5f - 0.3f * (i % 2), Houses.Footing + 0.1f + 0.2f * (i / 4), 0.35f * (i / 2 % 2)), along, 1);
        }
        for (; n < _marked.Count; n++) _marked[n].At.Visible = false; for (; h < _heaps.Count; h++) _heaps[h].Visible = false; _heapsOn = Rise.Version;
        void Heap(string thing, Vector3 at, float turn, float size)
        {
            if (h == _heaps.Count) { var made = new MeshInstance3D { MaterialOverride = Things.Paint() }; AddChild(made); _heaps.Add(made); }
            var node = _heaps[h++]; node.Visible = true; node.Mesh = Things.Lying(thing); node.Position = Rise.Up(at); node.Rotation = new Vector3(0, turn, 0); node.Scale = Vector3.One * size;
        }
    }
    /// <summary>True once the ground has been levelled since they were laid out.</summary>
    public bool MarksStale => _heapsOn != Rise.Version && _marks.Length > 0;
}
