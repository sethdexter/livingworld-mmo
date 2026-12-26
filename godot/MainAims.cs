using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// What the player works towards: the page with all of it, the one they keep in sight, and a word when a step is behind them.
public partial class RealmMain
{
    List<Ambition> _longer = new(); HashSet<string>? _behind;

    void ShowAims(bool open)
    {
        if (!open || _self is not { } me) { _hud.Aims(null, ""); return; }
        if (_page != "") ClosePage(); Ask(() => _longer = _realm.Ambitions(me, MyPoint), wait: true); _hud.ClearFlash(); _hud.Aims(_longer, me.HeartOn);
    }
    void SetsHeart(string id) { if (_self is not { } me) return; Ask(() => _realm.SetHeart(me, id), wait: true); Prospecting(true); TowardLand(id); }

    /// <summary>Says so when a step is done. What was done before they came to this land's door is taken as known.</summary>
    void Reached(Settler me)
    {
        if (_hud.AimsOpen) _hud.Aims(_longer, me.HeartOn);
        if (NewStep(_longer, ref _behind) is not { } step) return; _sounds.Play(Noise.Better, 1, pitch: step.Whole ? 0.8f : 1); _hud.Flash(step.Say);
    }
    /// <summary>What to say if a step has been done since this was last asked. The first time, all that is done is taken as known.</summary>
    internal static (string Say, bool Whole)? NewStep(IReadOnlyList<Ambition> longer, ref HashSet<string>? behind)
    {
        var now = longer.SelectMany(a => a.Rungs.Where(r => r.Done).Select((r, _) => (Aim: a, Step: r, Key: $"{a.Id}.{a.Rungs.ToList().IndexOf(r)}{(a.Id == "name" ? a.What : "")}"))).ToList();
        if (behind == null) { behind = now.Select(n => n.Key).ToHashSet(); return null; } var known = behind;
        var fresh = now.Where(n => known.Add(n.Key)).ToList(); if (fresh.Count == 0) return null; var f = fresh.OrderByDescending(n => n.Aim.Whole).First();
        return (f.Aim.Whole ? $"{f.Aim.What}. It took some doing, and it is yours." : $"{f.Step.What}. That is {f.Aim.Steps} of {f.Aim.Rungs.Count} toward “{f.Aim.What}”.{(f.Aim.Next is { } n ? $" Next: {char.ToLower(n.What[0])}{n.What[1..]}." : "")}", f.Aim.Whole);
    }
}
