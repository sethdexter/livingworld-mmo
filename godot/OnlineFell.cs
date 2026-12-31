using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

// Bringing a tree down as a guest of a server, stroke by stroke as when playing alone: they walk up to a tree and cut at it, and F just as the
// axe bites cuts clean. The strokes are shown and judged here, and the server counts them. Anybody else who is seen cutting at a tree for long
// enough brings it down as well, villager or player, and by the look of it alone, so that a falling tree says nothing of who felled it.
public partial class OnlineMain
{
    StandingTree? _tree; Puffs _puffs = null!; double _walksUntil, _strokeAt; float _cut, _needs; bool _atTree, _bitten, _pressed, _clean; Vector3 _treeSide; readonly Dictionary<int, (StandingTree Tree, double Since)> _cutters = new();

    void BeginFelling()
    {
        AddChild(_puffs = new Puffs { Name = "Puffs" });
        _visit.TreeFell += (tree, by) => { var at = Main.V(tree); if (_land.TreeNear(at, 0.1f) is not { } one) return; if (_tree?.At == one.At) LeaveTree(); _land.Topple(one, Main.V(by)); _others++; _sounds.Play(Noise.Creak, 0.9f, at.DistanceTo(_me.Feet)); };
        _land.Landed = (at, size) => { float far = at.DistanceTo(_me.Feet); _sounds.Play(Noise.Crash, 1, far); Shake(0.35f * size / (1 + far / 12)); _puffs.Leaves(at); };
    }
    const string FellPrompt = "F  fell a tree";
    /// <summary>What to say of what is before them: the tree if there is one, and else whatever F would do without it.</summary>
    string Prompted(string prompt)
    {
        if (!prompt.StartsWith(FellPrompt)) return prompt; var rest = prompt.Split("  ·  ").Skip(1); return string.Join("  ·  ", TreeBefore == null ? rest : rest.Where(p => !p.StartsWith("F  ")).Prepend(FellPrompt));
    }
    /// <summary>The tree right before them. The server knows where there is wood, but only the view knows where each tree stands.</summary>
    StandingTree? TreeBefore => _land.TreeNear(_me.Feet, 2.5f, _me.Facing);
    /// <summary>F, if it has to do with a tree. False if it is for the server.</summary>
    bool AtTree()
    {
        if (_tree != null) { Presses(); return true; }
        if (!_visit.Stands.Prompt.StartsWith(FellPrompt) || _visit.Page != null || Rooted) return false; if (TreeBefore is not { } tree) return !Prompted(_visit.Stands.Prompt).Contains("F  ");
        _treeSide = SideOf(tree, _me.Feet, _rig.Yaw); (_tree, _walksUntil, _atTree, _cut, _needs) = (tree, _time + 9, false, 0, Realm.StrokesFor(tree.Size)); _me.Goal = null; _me.Held = Tool.Axe; return true;
    }
    bool _mining;
    Busy StrokeJob => _mining ? Busy.Mine : Busy.Fell;
    void LeaveTree() { if (_tree == null) return; _tree = null; _mining = false; _hud.Stroke(-1, 0, 0, 0); _me.Rest(); if (_visit.Stands.Doing != StrokeJob) _me.Held = Tool.None; }

    /// <summary>Every frame, once it is known where the keys point: on to the tree, and then stroke after stroke.</summary>
    void Felling(float delta, ref Vector3 wish, ref bool run)
    {
        _land.Fall(delta); Cutters();
        if (_tree == null && _visit.Stands.Doing == Busy.Mine && _visit.Land.Seams.Where(s => s.Left > 0).MinBy(s => Map.Distance(s.At, MyPoint)) is { } seam)
        {
            _mining = _atTree = true;
            _asked = -_time;
            _strokeAt = _cut = 0;
            _needs = Protocol.MiningStrokes;
            _bitten = _pressed = _clean = false;
            _me.Goal = null;
            _me.Held = Tool.Pick;
            var face = Main.V(seam.At);
            _me.Face(face);
            _tree = new StandingTree(-1, 0, _me.Feet.MoveToward(face, ArmsLength), 1, 0, false);
        }
        if (_tree is not { } tree) return; if (wish != Vector3.Zero || _me.Goal != null || Rooted || Springing || _visit.Gone != null) { LeaveTree(); return; }
        if (!_atTree)
        {
            var to = _treeSide - _me.Feet; to.Y = 0; float far = to.Length(); if (far > 0.25f && _time < _walksUntil) { wish = to.Normalized() * Mathf.Min(1, far * 2.5f); run = far > 5; return; }
            if (far > 1.2f) { LeaveTree(); _hud.Flash("Something is in the way."); return; }
            _atTree = true; _asked = _time; _strokeAt = 0; _bitten = _pressed = _clean = false; _me.Face(tree.At); return;
        }
        // The server hears where they stand a moment after they do, so it is asked once they have stood still.
        if (_asked > 0) { if (_time < _asked + 0.25) return; _asked = -_time; _visit.Do(string.Create(CultureInfo.InvariantCulture, $"tree:{tree.Size:0.000}:{tree.At.X:0.00}:{-tree.At.Z:0.00}")); return; }
        if (_visit.Stands.Doing != StrokeJob) { if (_cut > 0 || _time > -_asked + 2) LeaveTree(); return; }
        if (Spent()) { _me.Rest(); return; }       // the axe waits until they have their breath back
        _strokeAt += delta * _visit.Stands.Pace / (Labour.StrokeSeconds * Realm.FellingEase); float part = (float)_strokeAt; _me.Work(_mining ? Clip.Mine : Clip.Chop, Mathf.Min(part, 0.999f)); _hud.Stroke(part, Bites, Close, Mathf.Min(1, _cut / _needs));
        if (!_bitten && part >= Bites + (_pressed ? 0 : Close * 0.9f)) Bite(tree); if (part >= 1) { _strokeAt = 0; _bitten = _pressed = _clean = false; }
    }
    double _asked; int _others;
    void Presses() { if (!_atTree || _pressed || _bitten || _visit.Stands.Doing != StrokeJob) return; _pressed = true; _clean = Mathf.Abs((float)_strokeAt - Bites) <= Close; if (!_clean) _hud.Mistimed(); else if (_strokeAt >= Bites && _tree is { } tree) Bite(tree); }
    void Bite(StandingTree tree) { _bitten = true; _cut += _clean ? 2 : 1; _visit.Do(_clean ? "cut:1" : "cut:0"); _sounds.Play(_mining ? Noise.Pick : _clean ? Noise.CleanChop : Noise.Chop, 0.9f); Shake(_clean ? 0.1f : 0.04f); if (_clean) _hud.Clean(); _puffs.Chips(tree, _me.Feet, _clean); }
    /// <summary>The server says that it is down.</summary>
    void TreeDown() { if (_tree is not { } tree) return; _land.Topple(tree, _me.Feet); _sounds.Play(Noise.Creak, 0.9f); LeaveTree(); }

    /// <summary>The land sends a woodcutter to a spot in a wood, and about it every few seconds: only the view knows where the trunks are. So they are drawn walking up to the
    /// nearest one and cutting at it till it is down, for as long as they are about that ground and not carrying anything off.</summary>
    void AtTheResource(Body b, float delta)
    {
        var at = b.Shown; bool cutter = b.Is.Figure == LivingWorld.Net.Figure.Woodcutter && !b.Is.Along.Riding;
        bool miner = b.Is.Figure == LivingWorld.Net.Figure.Miner && !b.Is.Along.Riding && b.Is.Does == Does.Mine
            && b.Is.Slung.Load == Shouldered.Nothing && !_houses.Roofs(at);
        if (miner)
        {
            if (b.Target is { } rock && at.DistanceTo(rock.At) > 14) b.Target = null;
            if (b.Target == null && _visit.Land.Seams.Where(s => s.Left > 0).MinBy(s => Main.V(s.At).DistanceSquaredTo(at)) is { } seam
                && Main.V(seam.At).DistanceTo(at) <= 10)
            {
                var face = new StandingTree(-1, 0, Main.V(seam.At), 1, 0, false);
                (b.Target, b.Stands) = (face, SideOf(face, at, _rig.Yaw));
            }
        }
        else if (b.Target is { } had && (!cutter || b.Is.Does is not (Does.Chop or Does.Walk or Does.Stand) || b.Is.Slung.Load != Shouldered.Nothing || at.DistanceTo(had.At) > 14 || _land.TreeNear(had.At, 0.1f) == null)) b.Target = null;
        if (b.Target == null && cutter && b.Is.Does == Does.Chop && !_houses.Roofs(at) && _land.TreeNear(at, 10) is { } tree) (b.Target, b.Stands) = (tree, SideOf(tree, at, _rig.Yaw));
        var to = b.Target == null ? Vector3.Zero : b.Stands - at; b.Off = b.Placed || miner ? b.Off.MoveToward(to, delta * 2.5f) : to; b.Shown = at + b.Off;
        if (b.Target is not { } held)
        {
            if (miner) b.Is = b.Is with { Does = Does.Stand };
            return;
        }
        var way = (b.Off == to ? held.At : b.Stands) - b.Shown;
        b.Facing = Mathf.Atan2(-way.Z, way.X); b.Is = b.Is with { Does = b.Off == to ? (miner ? Does.Mine : Does.Chop) : Does.Walk };
    }

    /// <summary>Those near by who cut at a tree, whoever they are.</summary>
    void Cutters()
    {
        foreach (var s in _visit.About.Values)
        {
            // Where and how they are drawn, which for a woodcutter is at the trunk.
            var body = _folkSeen.GetValueOrDefault(s.Id); var at = body?.Shown ?? Main.V(new Point(s.X, s.Y)); float facing = body?.Facing ?? s.Facing, far = at.DistanceTo(_me.Feet); if ((body?.Is.Does ?? s.Does) != Does.Chop || far > 90) { _cutters.Remove(s.Id); continue; }
            if (!_cutters.TryGetValue(s.Id, out var cuts))
            {
                // The one they face, if there is one.
                if (_land.TreeNear(at, 4) is not { } tree || (tree.At - at).Normalized().Dot(new Vector3(Mathf.Cos(facing), 0, -Mathf.Sin(facing))) < 0.5f) continue; _cutters[s.Id] = cuts = (tree, _time);
            }
            // As long as the slowest take: of a player's tree the server tells before that.
            if (_time < cuts.Since + 1 + Realm.StrokesFor(cuts.Tree.Size) * Labour.StrokeSeconds * Realm.FellingEase / Mastery.Fells(Mastery.Least)) continue; _cutters.Remove(s.Id); if (_tree?.At == cuts.Tree.At) continue; _land.Topple(cuts.Tree, at); _others++; _sounds.Play(Noise.Creak, 0.9f, far);
        }
        if (_cutters.Count > 0) foreach (int id in _cutters.Keys.Where(id => !_visit.About.ContainsKey(id)).ToList()) _cutters.Remove(id);
    }

    /// <summary>For trying it without hands: a tree felled with clean strokes, and what stands there afterwards.</summary>
    async Task Axing(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.01); }
        _rig.Zoom(0.6f); await Till(() => _visit.Stands.Prompt.StartsWith("F  fell"), 25); await wait(0.5); int felled = 0; double took = 0;
        for (int n = 0; n < 2; n++)
        {
            string prompt = _visit.Stands.Prompt; if (_land.TreeNear(_me.Feet, TreeReach) is { } next) { _me.Goal = SideOf(next, _me.Feet, _rig.Yaw); await Till(() => _me.Goal == null, 9); _me.Goal = null; _me.Face(next.At); }
            AtTree(); if (_tree == null) { GD.Print($"axe: no tree, '{prompt}'"); break; } await Till(() => _visit.Stands.Doing == Busy.Fell, 20); double from = _time; int clean = 0; bool shot = n > 0;
            while (_tree != null && _time < from + 60) { if (!_pressed && !_bitten && _strokeAt > Bites - 0.08) { Presses(); if (_clean) clean++; } if (!shot && _cut >= 4) { shot = true; await snap("1-cutting"); } await wait(0.005); }
            took = _time - from; await wait(1.1); if (n == 0) await snap("2-falling"); await wait(1.5); if (n == 0) await snap("3-down"); felled++; GD.Print($"axe: tree {n + 1} in {took:0.0} s with {clean} clean strokes, told '{string.Join(" / ", _told)}'"); await wait(1);
        }
        await wait(0.5); await snap("4-after"); await Till(() => _others > 0, 30); await wait(1); await snap("5-somebody-else"); GD.Print($"axe: {felled} felled, {_others} seen felled by others, {_visit.Stands.Purse}");
    }

    /// <summary>Where in a stroke the axe bites, how near to that a press counts as clean, and how far off a tree is still walked up to.</summary>
    const float Bites = 0.625f, Close = 0.13f, TreeReach = 17, ArmsLength = 1.25f;
    /// <summary>Where to stand to cut at a tree: on the near side of the trunk as the camera has it, so that it never stands between.</summary>
    static Vector3 SideOf(StandingTree tree, Vector3 feet, float yaw)
    {
        var off = feet - tree.At; off.Y = 0; if (off.LengthSquared() < 0.05f) off = Vector3.Right; off = off.Normalized();
        var back = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)); var right = new Vector3(back.Z, 0, -back.X); if (off.Dot(back) < 0.3f) off = right * (off.Dot(right) < 0 ? -1 : 1) + back * 0.5f; return tree.At + off.Normalized() * (ArmsLength + 0.2f * tree.Size);
    }
}
