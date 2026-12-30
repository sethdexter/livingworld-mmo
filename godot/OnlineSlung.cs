using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// What hangs on people: the weapon on the back, a satchel at the hip, a pack. The same for the player, for others who play and for the people of the land.
// shortcut: it hangs on where the body stands and leans, not on its bones; hang it on the spine when Crowd tells where that is.
public partial class OnlineMain
{
    readonly Dictionary<string, MultiMesh?> _slungGear = new(); readonly Dictionary<(int Id, Arm Arm), (Node3D Thing, ulong Frame)> _slungLong = new();
    const float SlungFar = 45; static StandardMaterial3D? _steel;

    /// <summary>Hangs somebody's things on them for this frame.</summary>
    void ShowSlung(int id, Slung s, Vector3 feet, float facing, Does does, float size = 1)
    {
        if (s == default || does is Does.Sleep or Does.Fall or Does.Down or Does.Bound or Does.Stocks || feet.DistanceTo(_tour ?? _me.Feet) > SlungFar) return;
        bool sits = does is Does.Sit or Does.Seated or Does.Dine or Does.Chat or Does.Drink or Does.Eat or Does.Warm or Does.Play or Does.Cook; if (sits) return;     // laid aside while they sit
        float lean = does switch { Does.Run => 0.22f, Does.Creep => 0.7f, Does.Walk => 0.05f, _ => 0 }; Vector3 way = WayOf(facing), right = new(-way.Z, 0, way.X), up = (Vector3.Up * Mathf.Cos(lean) + way * Mathf.Sin(lean)).Normalized(), ahead = right.Cross(up).Normalized() * -1; if (ahead.Dot(way) < 0) ahead = -ahead;
        Vector3 On(float r, float u, float f) => feet + (Vector3.Up * 0.75f + up * (u - 0.75f) + right * r + ahead * f) * size;
        bool pack = s.Bag >= 3, full = s.Bag is 2 or 4;
        if (pack) Hang("pack_basket", new Basis(right, ahead, up), On(0, 1.32f, -0.42f), size * (full ? 0.92f : 0.8f)); else if (s.Bag > 0) Hang("sack", new Basis(ahead, up, -right), On(-0.4f, full ? 0.5f : 0.57f, -0.08f), size * (full ? 0.52f : 0.4f));
        int n = 0; foreach (var arm in new[] { s.Back, s.Other }) if (arm != Arm.None) Weapon(arm, n++);

        void Weapon(Arm arm, int which)
        {
            // Slantwise over the back, the second the other way; outside the pack, if there is one.
            float side = which == 0 ? 1 : -1, off = (pack ? -0.68f : -0.27f) - 0.05f * which; var along = (up * 0.86f + right * 0.5f * side).Normalized(); var across = along.Cross(ahead).Normalized(); var from = On(-0.24f * side, 0.72f, off);
            if (arm is Arm.Spear or Arm.Bow or Arm.Longbow)
            {
                if (!_slungLong.TryGetValue((id, arm), out var l)) { l.Thing = arm == Arm.Spear ? MakeSpear() : MakeBow(arm == Arm.Longbow).Bow; if (arm == Arm.Spear) AddChild(l.Thing); }
                var y = arm == Arm.Spear ? (up * 0.97f + right * 0.22f * side).Normalized() : along; l.Thing.Transform = new Transform3D(new Basis(y.Cross(ahead).Normalized(), y, ahead).Scaled(Vector3.One * size), Rise.Up(On(0, 1.05f, off))); _slungLong[(id, arm)] = (l.Thing, Engine.GetProcessFrames()); return;
            }
            string kit = arm switch { Arm.SwordAndShield => "tool_sword", Arm.Maul => "tool_maul", Arm.Pick => "tool_pickaxe", Arm.Hammer => "tool_hammer", _ => "tool_axe" };
            // The blade lies flat to the back: a sword's is wide one way, the others' heads the other.
            Hang(kit, arm == Arm.SwordAndShield ? new Basis(across, -ahead, along) : new Basis(ahead, across, along), from, size);
            if (arm == Arm.SwordAndShield) Hang("shield_round", new Basis(-ahead, right, up), On(0, 1.05f, off - 0.02f), size * 0.8f);
        }
        void Hang(string name, Basis turned, Vector3 at, float scale)
        {
            if (!_slungGear.TryGetValue(name, out var g)) { int i = _houses.Kit.Pieces.FindIndex(p => p.Name == name || p.Name == "prop_" + name); if (i < 0) GD.PrintErr($"no {name} in the kit"); _slungGear[name] = g = i < 0 ? null : GearOf(_houses.Kit.Pieces[i].Mesh, name == "sack" ? new Color(0.72f, 0.5f, 0.32f) : Colors.White); }
            if (g != null) _slungAt.Add((g, new Transform3D(turned.Scaled(Vector3.One * scale), Rise.Up(at))));
        }
    }

    readonly List<(MultiMesh Gear, Transform3D At)> _slungAt = new();
    /// <summary>A thing of the kit in plain paint: the kit's own opens a hole in whatever stands between the player and the camera, and bends as a house does.</summary>
    MultiMesh GearOf(Mesh kit, Color tint)
    {
        var mesh = (Mesh)kit.Duplicate(); for (int i = 0; i < mesh.GetSurfaceCount(); i++) mesh.SurfaceSetMaterial(i, new StandardMaterial3D { AlbedoTexture = (mesh.SurfaceGetMaterial(i) as ShaderMaterial)?.GetShaderParameter("tex").As<Texture2D>(), Roughness = 1, MetallicSpecular = 0, AlbedoColor = tint });
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh }; AddChild(new MultiMeshInstance3D { Multimesh = many, CustomAabb = new Aabb(new Vector3(-40000, -50, -40000), new Vector3(80000, 1000, 80000)) }); return many;
    }

    static Node3D MakeSpear()
    {
        _wood ??= new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.24f, 0.13f), Roughness = 0.9f }; _steel ??= new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.5f, 0.52f), Roughness = 0.8f };
        var spear = new Node3D(); spear.AddChild(Stick(new Vector3(0, -0.95f, 0), new Vector3(0, 0.95f, 0), 0.04f, _wood)); spear.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = 0.06f, Height = 0.28f, RadialSegments = 4 }, MaterialOverride = _steel, Position = new Vector3(0, 1.08f, 0) }); return spear;
    }

    /// <summary>Before anybody is drawn: nothing hangs on anybody yet.</summary>
    void BareBacks() => _slungAt.Clear();
    /// <summary>After everybody: the player's own things, and what is no longer carried goes.</summary>
    void HungUp()
    {
        if (_visit.Bag is { } bag)
        {
            var hand = _visit.Stands.Doing switch { Busy.Fell or Busy.Clear or Busy.Split => Arm.Axe, Busy.Raise => Arm.Hammer, Busy.Fish or Busy.Hunt => Arm.Spear, _ => bag.InHand };
            var does = _downAt >= 0 ? Does.Down : _held ? Does.Stocks : _visit.Stands.Doing is Busy.Sit ? Does.Sit : _visit.Stands.Doing == Busy.Lie ? Does.Sleep : _crouch ? Does.Creep : _pace > (Player.WalkSpeed + Player.RunSpeed) / 2 ? Does.Run : Does.Stand;
            ShowSlung(MyBow, _poseSlung ?? Slung.Of(bag.Arms.Select(a => a.Arm), hand, bag.HasPack, bag.Weight, bag.OnFoot), _me.Shown + new Vector3(0, _visit.Stands.Along.Riding ? Saddle : 0, 0), _me.Facing, does);
        }
        foreach (var g in _slungGear.Values) if (g != null) { var at = _slungAt.Where(s => s.Gear == g).ToList(); if (g.InstanceCount < at.Count) g.InstanceCount = at.Count + 16; for (int i = 0; i < at.Count; i++) g.SetInstanceTransform(i, at[i].At); g.VisibleInstanceCount = at.Count; } ulong now = Engine.GetProcessFrames(); foreach (var (k, l) in _slungLong) if (l.Frame != now) { l.Thing.QueueFree(); _slungLong.Remove(k); }
    }
    float _pace; Slung? _poseSlung;

    // ---- the bag page ----

    bool _bagOpen; (float Dist, float Yaw, float Pitch, bool Shoulder) _viewWas;
    /// <summary>Opens the bag, or shuts it. The view comes round to the front of the figure, whose things these are, and goes back where it was.</summary>
    void OpenBag(bool open)
    {
        if (open == _bagOpen) return; _bagOpen = open; if (!open) { _hud.Bag(null); (_rig.GoalDist, _rig.Yaw, _rig.Pitch, _rig.Shoulder) = _viewWas; return; }
        if (_longOpen) LongRun(false); if (_guide) Guide(false); _visit.Do("close"); _hud.ClearFlash(); _viewWas = (_rig.GoalDist, _rig.Yaw, _rig.Pitch, _rig.Shoulder);
        var way = WayOf(_me.Facing); _rig.Shoulder = false; _rig.GoalDist = 6.5f; _rig.Pitch = 12; _rig.Yaw = Mathf.Atan2(way.X, way.Z) + 0.75f;
    }
    /// <summary>With the bag open the figure stands to the left of it.</summary>
    Vector3 BesideTheBag() => _bagOpen ? new Vector3(Mathf.Cos(_rig.Yaw), 0, -Mathf.Sin(_rig.Yaw)) * _rig.Dist * 0.2f + Vector3.Down * 0.15f : Vector3.Zero;

    /// <summary>For trying it without hands: the bare screen, everybody about with what they carry, the bag, a thing picked, and a chest-full laid down.</summary>
    async System.Threading.Tasks.Task Bagging(Func<double, System.Threading.Tasks.Task> wait, Func<string, System.Threading.Tasks.Task> snap)
    {
        async System.Threading.Tasks.Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.05); }
        await Till(() => _visit.Bag != null && _visit.Aims.Here.Length > 0, 20); await wait(2); await snap("1-the-screen"); _hud.Peek = true; await wait(0.3); await snap("2-tab-held"); _hud.Peek = false;
        OpenBag(true); await wait(2); await snap("3-the-bag"); _hud.PickInBag("ware:" + Ware.Cloth); await wait(0.3); await snap("4-something-picked"); if (_visit.Bag!.Has(Ware.Log) > 0) { _visit.Do($"bag:lay:{(int)Ware.Log}:{_visit.Bag.Has(Ware.Log)}"); await Till(() => _visit.Bag!.Has(Ware.Log) == 0, 5); } OpenBag(false);
        var way = WayOf(_me.Facing); _rig.GoalDist = 7; _rig.Pitch = 14; float back = Mathf.Atan2(-way.X, -way.Z);
        foreach (var (name, slung, turn) in new (string, Slung?, float)[] { ("5-from-behind", null, 0.5f), ("6-pack-sword-and-bow", new Slung(Arm.SwordAndShield, Arm.Bow, 4), 0.5f), ("7-pack-from-the-side", new Slung(Arm.Maul, Arm.None, 3), 1.4f), ("8-spear-and-axe", new Slung(Arm.Spear, Arm.Axe, 2), 0.3f), ("9-satchel", new Slung(Arm.SwordAndShield, Arm.None, 1), -1.2f) }) { _poseSlung = slung; _rig.Yaw = back + turn; await wait(1); await snap(name); }
        _poseSlung = null; var near = _folkSeen.Values.Where(b => b.Is.Slung.Bag > 0 && b.Is.Does is Does.Walk or Does.Stand).OrderByDescending(b => Math.Min(9, _frame!.Homes.Min(h => Map.Distance(new Point(b.Is.X, b.Is.Y), h.Place.At))) + (b.Is.Slung.Back != Arm.None ? 4 : 0)).Take(2).ToList();
        for (int i = 0; i < near.Count; i++) { _tour = near[i].Shown; _rig.GoalDist = 9; _rig.Pitch = 38; var to = WayOf(near[i].Facing); _rig.Yaw = Mathf.Atan2(-to.X, -to.Z) + 0.5f; await wait(1); _tour = near[i].Shown; await wait(0.1); await snap($"10-somebody-else-{i + 1}"); } _tour = null;
        GD.PrintErr($"bag: {_visit.Bag.Weight} of {_visit.Bag.Limit}, arms {string.Join(",", _visit.Bag.Arms.Select(a => a.Arm))}, seen {string.Join(" ", _visit.About.Values.GroupBy(q => q.Slung).Select(g => $"{g.Key.Back}/{g.Key.Bag}:{g.Count()}"))}; told '{string.Join(" / ", _told)}'");
    }
}
