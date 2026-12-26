using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// Working one's own land without a key press for every spell, and letting the days go by while it grows. What there is to do, and what
// makes somebody look up, is in the simulation library (RealmPlots).
public partial class RealmMain
{
    /// <summary>The most days that go by at a stretch.</summary>
    const int LongestWait = 45;
    bool _biding; string? _bidWord; Point[]? _pegged; Pegs? _pegs; double _peggedAt = -9;

    /// <summary>One spell done, and on with the next, until the day or the work is done or they walk off.</summary>
    void KeepsAt(Spell did)
    {
        bool lies = false; Ask(() => lies = _frames.SeesFields(_frame), wait: true); if (lies) _land.Fields(); if (!did.Done || _tillingWhat is not (Hand.Ground or Hand.Shop)) return; bool more = false, spent = false;
        Ask(() => { bool asks = _tillingWhat == Hand.Shop ? _realm.ShopAt(_self!, MyPoint) != null : _realm.AsksHere(_self!, MyPoint) != null; spent = _self!.DayLeft(_realm.Day) < 0.01; more = asks && !spent; }, wait: true);
        if (more && _tillingWhat == Hand.Shop) StartAtBench(); else if (more) StartTilling(); else if (spent) _hud.Flash(did.Say + " That is a day's work.");
    }

    /// <summary>With nothing to do here today they let time go by. True if that is what F does now.</summary>
    bool Idles()
    {
        if (_self is not { } me || _biding || _skip != null) return false; bool idle = false, spent = false;
        Ask(() => { idle = _realm.AsksHere(me, MyPoint) == null; spent = me.DayLeft(_realm.Day) < 0.01; }, wait: true); if (!idle && !spent) return false;
        int hours = (30 - _frame.Hour) % 24; if (hours == 0) hours = 24; _biding = true; _bidWord = null; StopFelling(); if (_page != "") ClosePage();
        if (!idle) { StartSkip(hours); return true; }
        // A day at a time, and each morning they look about them.
        _hud.Flash("The days go by."); StartSkip(hours + 24 * LongestWait, r => { _bidWord = r.LooksUp(me); return _bidWord != null; }); return true;
    }
    /// <summary>Says what made them look up, once the days have gone by.</summary>
    void Bides()
    {
        if (_time >= _peggedAt + 0.5) { _peggedAt = _time; PegsOut(); }
        if (!_biding || _skip != null) return; _biding = false; if (_bidWord != null) _hud.Flash(_bidWord); Prospecting(true);
    }
    /// <summary>Pegs and a line round what is theirs and still bare, round the strip they stand on if they could have it, and round the one they are on their way to.</summary>
    void PegsOut()
    {
        if (_self is not { } me) return; if (_pegs == null) AddChild(_pegs = new Pegs()); var all = new List<Point[]>(); if (_hand != Hand.Ground) _pegged = null;
        if (!Ask(() => { if (_realm.HoldingOf(me) is { } h) foreach (var x in h.Strips) if (x.Sown < 1 && x.Reaped <= 0) all.Add(x.Edge); if (_pegged == null && _aim == "land" && _realm.HoldingOf(me) is not { Strips.Count: > 0 } && _realm.LandFor(me, MyPoint) is { } to) all.Add(to.Edge); }, wait: false)) return;
        if (_pegged != null) all.Add(_pegged); _pegs.Round(all);
    }

    /// <summary>With their heart set on land, the ground they could have is what the arrow shows, unless they are after something else.</summary>
    void TowardLand(string id) { if (id == "land" && _self is { HeartOn: "land" } && _aim == null && _prospects.Exists(p => p.Id == "land")) Picks("land"); }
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
