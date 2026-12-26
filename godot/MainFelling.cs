using Godot;
using LivingWorld.Sim;
using System;
namespace LivingWorld.View;

// Bringing a tree down. The player walks up to one that stands there and cuts at it. Left alone the axe goes on by itself. Whoever presses F
// just as it bites cuts clean, and a clean cut is worth two. How good they have become with an axe, and how much wood there is, the land says.
public partial class RealmMain
{
    /// <summary>More than nought while they are walking up to a tree or cutting at it. The rest of the game asks no more than that.</summary>
    float _felling;
    StandingTree _tree; double _strokeAt; float _cut, _needs; bool _atTree, _bitten, _pressed, _clean; Vector3 _treeSide;
    /// <summary>Where in a stroke the axe bites, how near to that a press counts as clean, and how far off a tree is still walked up to.</summary>
    internal const float Bites = 0.625f, Near = 0.13f, TreeReach = 17, ArmsLength = 1.25f;

    void StopFelling() { StopRaising(); if (_felling <= 0) return; _felling = 0; _hud.Stroke(-1, 0, 0, 0); _me.Rest(); _me.Held = ToolOf(_arm); }

    void SetToTree()
    {
        if (_self is not { } me) return; if (me.RoomFor(Ware.Log) == 0) { _hud.Flash("You cannot carry any more."); return; }
        if (_land.TreeNear(_me.Feet, TreeReach) is not { } tree) { _hud.Flash("There is nothing left here worth felling."); return; }
        _treeSide = SideOf(tree, _me.Feet, _rig.Yaw); _tree = tree; _felling = 9; _atTree = false; _cut = 0; _needs = Realm.StrokesFor(tree.Size); _strokeAt = 0; _bitten = _pressed = _clean = false; _me.Goal = null; _me.Held = Tool.Axe;
    }

    /// <summary>Where to stand to cut at a tree: on the near side of the trunk as the camera has it, so that it never stands between.</summary>
    internal static Vector3 SideOf(StandingTree tree, Vector3 feet, float yaw)
    {
        var off = feet - tree.At; off.Y = 0; if (off.LengthSquared() < 0.05f) off = Vector3.Right; off = off.Normalized();
        var back = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)); var right = new Vector3(back.Z, 0, -back.X); if (off.Dot(back) < 0.3f) off = right * (off.Dot(right) < 0 ? -1 : 1) + back * 0.5f; return tree.At + off.Normalized() * (ArmsLength + 0.2f * tree.Size);
    }

    /// <summary>On their way to a tree they walk by themselves. The keys, if any are held, have already called it off.</summary>
    bool ToTree(ref Vector3 wish) { if (_felling <= 0 || _atTree) return false; var to = _treeSide - _me.Feet; to.Y = 0; wish = to.Normalized() * Mathf.Min(1, to.Length() * 2.5f); return to.Length() > 5; }

    void Felling(float delta)
    {
        if (_felling <= 0 || _self is not { } me) return;
        if (!_atTree)
        {
            var to = _treeSide - _me.Feet; to.Y = 0; _felling -= delta;
            if (to.Length() > 0.25f && _felling > 0.01f) return;
            if (to.Length() > 1.2f) { StopFelling(); _hud.Flash("Something is in the way."); return; }
            _atTree = true; _felling = 1; _strokeAt = 0; _me.Face(_tree.At);
        }
        double pace = Mastery.Fells(me.CraftSkill(Job.Woodcutter)); float was = (float)_strokeAt; _strokeAt += delta * pace / (Labour.StrokeSeconds * Realm.FellingEase); float part = (float)_strokeAt;
        _me.Work(Clip.Chop, Mathf.Min(part, 0.999f)); _hud.Stroke(part, Bites, Near, _cut / _needs);
        if (!_bitten && part >= Bites + (_pressed ? 0 : Near * 0.9f)) Bite(me);
        if (part >= 1) { _strokeAt = 0; _bitten = _pressed = _clean = false; }
    }

    /// <summary>F while cutting. Once a stroke, and only near the bite does it help.</summary>
    void Presses() { if (!_atTree || _pressed || _bitten) return; _pressed = true; _clean = Mathf.Abs((float)_strokeAt - Bites) <= Near; if (!_clean) _hud.Mistimed(); else if (_strokeAt >= Bites && _self is { } me) Bite(me); }

    void Bite(Settler me)
    {
        _bitten = true; _cut += _clean ? 2 : 1; _sounds.Play(_clean ? Noise.CleanChop : Noise.Chop, 0.9f); Shake(_clean ? 0.1f : 0.04f); if (_clean) { _stop = 0.05f; _hud.Clean(); }
        _puffs.Chips(_tree, _me.Feet, _clean);
        if (_cut < _needs) return;
        int logs = Realm.LogsOf(_tree.Size), level = 0; var at = LivingWorld.Sim.Land.Middle(_tree.Cell); Ask(() => (logs, level) = _realm.BringDown(me, at, logs), wait: true);
        StopFelling(); if (logs == 0) { _land.Spent(_tree.Cell); _hud.Flash(me.RoomFor(Ware.Log) == 0 ? "You cannot carry any more." : "There is nothing left here worth felling."); return; }
        _land.Topple(_tree, _me.Feet); _sounds.Play(Noise.Creak, 0.9f); string say = $"The tree comes down. {logs} logs.";
        if (level > 0) { say += $" You are getting better with an axe in the woods: {Mastery.InWords(me.CraftSkill(Job.Woodcutter))} (level {level})."; _sounds.Play(Noise.Better, 0.8f); } _hud.Flash(say);
    }
}
