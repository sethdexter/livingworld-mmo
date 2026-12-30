using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// What there is to do, as a guest of a server: the server says what, and this lists it, points the way to what is picked and says when a step is done.
public partial class OnlineMain
{
    string? _aim; Prospect? _toward; bool _aimed, _longOpen, _wantsLand; Pegs? _pegs; HashSet<string>? _behind;

    /// <summary>Every frame: lays the lists out anew when they have changed. The panels themselves leave alone what says the same.</summary>
    void Aiming()
    {
        if (_pegs == null) AddChild(_pegs = new Pegs()); _pegs.Round(_visit.Pegs.ToList());
        if (!_aimed) return; _aimed = false; var a = _visit.Aims; var here = a.Here.Select(p => p with { Metres = Map.Distance(p.At, MyPoint) }).ToList();
        // With their heart newly set on land, the ground they could have is what the arrow shows, unless they are after something else.
        if (_wantsLand && a.Heart == "land") { _wantsLand = false; if (_aim == null && here.Exists(p => p.Id == "land")) _aim = "land"; }
        if (_aim != null) { _toward = here.FirstOrDefault(p => p.Id == _aim); if (_toward == null) _aim = null; }
        if (a.Long.Length > 0 && NewStep(a.Long, ref _behind) is { } step) { _sounds.Play(Noise.Better, 1, pitch: step.Whole ? 0.8f : 1); _hud.Flash(step.Say); }
        _hud.SetProspects(a.Jobs.Select(j => (j.Id, j.What, j.Why, j.On && _aim == null)).ToList(), here, _aim, a.Foremost); if (_longOpen) _hud.Aims(a.Long, a.Heart);
    }
    void LongRun(bool open) { if (open) { OpenBag(false); _visit.Do("close"); _hud.ClearFlash(); } _longOpen = open; _hud.Aims(open ? _visit.Aims.Long : null, _visit.Aims.Heart); }
    void Picks(string id)
    {
        if (id == "longer") { LongRun(!_longOpen); return; }
        if (id.StartsWith("heart:")) { _wantsLand = id == "heart:land" && _visit.Aims.Heart != "land"; _visit.Do(id); } else if (id.StartsWith("way:")) { _aim = null; _toward = null; _visit.Do(id); } else if (_aim == id) { _aim = null; _toward = null; } else _aim = id; _aimed = true;
    }
    void NextAim() { var all = _visit.Aims.Here; if (all.Length == 0) return; int i = Array.FindIndex(all, p => p.Id == _aim) + 1; if (i >= all.Length) { _aim = null; _toward = null; _aimed = true; } else Picks(all[i].Id); }

    /// <summary>They have asked the way to a door. The server points there, so whatever was picked from the list before gives way to it.</summary>
    void Sought() { _aim = null; _toward = null; _aimed = true; }

    /// <summary>Where they are being shown to go, and what for: what they picked from the list, or else what the server points at.</summary>
    (Point To, string What) Heading() => _toward is { } p ? (p.At, p.What) : (_visit.Stands.To, _visit.Stands.Way);

    /// <summary>For trying it without hands: the list beside the view, the page of what to work towards, one picked, and the way to what is worth doing.</summary>
    async System.Threading.Tasks.Task Aimless(Func<double, System.Threading.Tasks.Task> wait, Func<string, System.Threading.Tasks.Task> snap)
    {
        async System.Threading.Tasks.Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.05); }
        await Till(() => _visit.Aims.Long.Length > 0, 20); await wait(1); _hud.Peek = true; await wait(0.3); await snap("1-worth-doing"); NextAim(); await wait(1); await snap("2-the-way"); LongRun(true); await wait(0.5); await snap("3-the-long-run"); Picks("heart:land"); await Till(() => _visit.Aims.Heart == "land", 8); await wait(0.5); await snap("4-one-picked"); LongRun(false); await wait(0.5); await snap("5-kept-in-sight");
        GD.Print($"aims: here {string.Join(" | ", _visit.Aims.Here.Select(p => p.What))}; long {string.Join(" | ", _visit.Aims.Long.Select(a => $"{a.What} {a.Steps} of {a.Rungs.Count}"))}; heart '{_visit.Aims.Heart}', toward '{_toward?.What}'");
    }

    /// <summary>What to say if a step has been done since this was last asked. The first time, all that is done is taken as known.</summary>
    static (string Say, bool Whole)? NewStep(IReadOnlyList<Ambition> longer, ref HashSet<string>? behind)
    {
        var now = longer.SelectMany(a => a.Rungs.Where(r => r.Done).Select((r, _) => (Aim: a, Step: r, Key: $"{a.Id}.{a.Rungs.ToList().IndexOf(r)}{(a.Id == "name" ? a.What : "")}"))).ToList();
        if (behind == null) { behind = now.Select(n => n.Key).ToHashSet(); return null; } var known = behind;
        var fresh = now.Where(n => known.Add(n.Key)).ToList(); if (fresh.Count == 0) return null; var f = fresh.OrderByDescending(n => n.Aim.Whole).First();
        return (f.Aim.Whole ? $"{f.Aim.What}. It took some doing, and it is yours." : $"{f.Step.What}. That is {f.Aim.Steps} of {f.Aim.Rungs.Count} toward “{f.Aim.What}”.{(f.Aim.Next is { } n ? $" Next: {char.ToLower(n.What[0])}{n.What[1..]}." : "")}", f.Aim.Whole);
    }
}
