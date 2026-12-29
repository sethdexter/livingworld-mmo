using Godot;
using LivingWorld.Sim;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// A whole house shown where it would stand, and put up a piece at a time where it was marked out.
public partial class Built
{
    readonly List<(MultiMesh Mesh, MultiMeshInstance3D At)> _outline = new();
    /// <summary>True while a whole plan is in hand and not one piece: then the single piece is not shown under the mouse.</summary>
    public bool Whole;
    /// <summary>True while the hand is on a house that has its own pieces marked: the piece in hand is not shown on the grid there.</summary>
    public bool Aside;

    public Aim AimFor(in Planned p) => Lots.AimAt(Lots.PartOf(p.Piece)!, p.X, p.Z, p.Floor, p.Turns);
    /// <summary>Why this piece cannot go up, or null. Whoever builds is asked to stand near only if it is said where they are.</summary>
    public string? WhyNot(in Planned p, Vector3? feet) => _kit.Has(p.Piece) ? Why(AimFor(p), feet) : "Nobody knows how to make that.";
    /// <summary>True if something of the kind is up there already.</summary>
    public bool Stands(in Planned p) => Lots.Refusal(AimFor(p)) != null;
    public bool PutUp(in Planned p) => Lots.Put(AimFor(p), true);

    /// <summary>Shows what is still to be put up, pale, or nothing for null.</summary>
    public void Outline(IReadOnlyList<Planned>? pieces, bool fits)
    {
        int n = 0;
        if (pieces is { Count: > 0 })
        {
            var first = AimFor(pieces[0]); var (x, z) = first.Lot is { } lot ? (lot.X, lot.Z) : Lot.MiddleFor(first.X, first.Z);
            foreach (var p in pieces)
            {
                if (!_kit.Has(p.Piece)) continue; var aim = AimFor(p); if (n == _outline.Count) Another(); var (mesh, at) = _outline[n++]; mesh.Mesh = _kit.Pieces[_kit.PieceId(p.Piece)].Mesh; at.Visible = true;
                mesh.Buffer = new float[] { 1, 0, 0, x, 0, 1, 0, Houses.Footing, 0, 0, 1, z, Lot.SeedAt(x, z), BendSize, Kit.AllBuilt, 2, aim.X - x, aim.Y, aim.Z - z, Mathf.DegToRad(aim.Turn) };
            }
            _kit.Ghost.SetShaderParameter("ghost", fits ? Fits : Refused);
        }
        for (; n < _outline.Count; n++) _outline[n].At.Visible = false;
        void Another()
        {
            var mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, InstanceCount = 1 };
            var at = new MultiMeshInstance3D { Multimesh = mesh, MaterialOverride = _kit.Ghost, ExtraCullMargin = DrawnWithin + Rise.Most, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(at); _outline.Add((mesh, at));
        }
    }
}
