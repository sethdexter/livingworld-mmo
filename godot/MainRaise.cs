using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// Raising a house from a plan: it is marked out with one click, and then put up blow by blow by whoever stands there with a hammer, for as long as
// their planks last. What it costs and where it may stand is as for any piece put up by hand. And lying down in a bed of one's own.
public partial class RealmMain
{
    HousePlan? _plan; string _planSaid = "";
    /// <summary>What is marked out and not finished: the plan, its middle, and how it is turned. It is only chalk on the ground, and is forgotten when the land is closed.</summary>
    (HousePlan Plan, float X, float Z, int Turns)? _site;
    float _raising; bool _onSite, _struck; double _hammerAt; int _blows; Vector3 _siteSide;
    const int BlowsAPiece = 3; const float HammerSeconds = 0.62f, SiteReach = 7;

    void BeginRaise()
    {
        _buildPanel.Plans(HousePlan.All); _buildPanel.Planned += id => { _plan = HousePlan.All.First(p => p.Id == id); _built.Whole = true; _built.Turns = 0; _built.Floor = 0; }; _buildPanel.Chosen += _ => { _plan = null; _built.Whole = false; };
    }

    List<Planned> Left() => _site is { } s ? s.Plan.At(s.X, s.Z, s.Turns).Where(p => !_built.Stands(p)).ToList() : new();

    /// <summary>Every frame: the plan under the mouse while it is in hand, or what is still to do where it was marked out.</summary>
    void Planning()
    {
        if (_building && _plan is { } plan && _self is { } me)
        {
            if (_built.Pointed is not { } on) { _built.Outline(null, true); return; }
            var (x, z) = plan.MiddleAt(on.X, on.Z); var all = plan.At(x, z, _built.Turns).ToList(); string? no = all.Select(p => _built.WhyNot(p, null)).FirstOrDefault(w => w != null) ?? (new Vector2(x - _me.Feet.X, z - _me.Feet.Z).Length() > Built.ArmsReach + 6 ? "Too far away. Walk closer." : null);
            _built.Outline(all, no == null); string key = $"{x} {z} {_built.Turns} {me.Version} {no}"; if (key == _planSaid) return; _planSaid = key;
            double rent = 0; string? warn = null; var cells = Cells(all); lock (_gate) { foreach (var c in cells) rent += _realm.GroundRent(c); if (no == null) warn = _realm.WouldBeInTheWay(me, cells); }
            _buildPanel.Say(_buildSaid = $"{plan.Label} takes {plan.Planks} planks, and you carry {me.Has(Stuff.Plank)}. Click to mark it out, R turns it. You can begin with what you have.{(rent > 0 ? $" The ground costs {rent:0.#} coins a day." : "")} {no ?? warn ?? ""}"); return;
        }
        _planSaid = ""; if (_site == null) { _built.Outline(null, true); return; }
        var left = Left(); if (left.Count == 0) { _site = null; _built.Outline(null, true); return; } _built.Outline(_afoot && !_building ? left : null, true);
    }
    static Point[] Cells(IEnumerable<Planned> all) => all.Where(p => p.Floor == 0 && p.Piece.StartsWith("floor")).Select(p => new Point(p.X, -p.Z)).ToArray();

    /// <summary>Marks the plan out where it is shown, and sets to work on it.</summary>
    void MarkOut()
    {
        if (_plan is not { } plan || _self == null || _built.Pointed is not { } on) return; var (x, z) = plan.MiddleAt(on.X, on.Z);
        foreach (var p in plan.At(x, z, _built.Turns)) if (_built.WhyNot(p, null) is { } no) { _hud.Flash(no); return; }
        if (new Vector2(x - _me.Feet.X, z - _me.Feet.Z).Length() > Built.ArmsReach + 6) { _hud.Flash("Too far away. Walk closer."); return; }
        _site = (plan, x, z, _built.Turns); SetBuilding(false); Raise();
    }

    // ---- at work on it ----

    /// <summary>More than nought while they split logs into planks, and how many they have made at a stretch.</summary>
    float _cleaving; int _cleft;
    void Cleaves()
    {
        if (_self is not { } me || Busy || Rooted) return; if (_realm.WhyNotCleave(me) is { } no) { _hud.Flash(no); return; } _cleaving = 1; _cleft = 0; _hammerAt = 0; _struck = false; _blows = 0; _me.Goal = null; _me.Held = Tool.Axe; _hud.Flash("You split your logs into planks. Walk off to stop.");
    }
    void Cleaving(float delta)
    {
        if (_cleaving <= 0 || _self is not { } me) return; _hammerAt += delta / 0.8; _me.Work(Clip.Chop, Mathf.Min((float)_hammerAt, 0.999f));
        if (!_struck && _hammerAt >= Bites)
        {
            _struck = true; bool through = ++_blows % 2 == 0; _sounds.Play(through ? Noise.CleanChop : Noise.Chop, 0.8f, pitch: through ? 1.2f : 1); var ahead = new Vector3(Mathf.Cos((float)_me.Facing), 0, -Mathf.Sin((float)_me.Facing)); Puff(_me.Feet + ahead * 0.9f + new Vector3(0, 0.3f, 0), new Color(0.72f, 0.55f, 0.33f), through ? 16 : 6, Vector3.Up * 2, 0.07f, 0.7f);
            if (through) { Spell did = default; string? no = null; Ask(() => { did = _realm.Cleave(me); no = _realm.WhyNotCleave(me); }, wait: true); if (did.Done) _cleft++; if (!did.Done || no != null) { int n = _cleft; StopRaising(); _hud.Flash($"{n} {(n == 1 ? "plank" : "planks")} split. {(did.Done ? no : did.Say)}"); return; } }
        }
        if (_hammerAt >= 1) { _hammerAt = 0; _struck = false; }
    }

    void StopRaising() { if (_cleaving > 0) { _cleaving = 0; _me.Rest(); _me.Held = ToolOf(_arm); } if (_raising <= 0) return; _raising = 0; _me.Rest(); _me.Held = ToolOf(_arm); }

    void Raise()
    {
        if (_site is not { } s || _self is not { } me || Busy) return; var left = Left(); if (left.Count == 0) return;
        if (Lacks(me, left[0]) is { } lacks) { _hud.Flash(lacks); return; }
        float dx = 0, dz = s.Plan.Half + 1.5f; for (int i = 0; i < (s.Turns % 4 + 4) % 4; i++) (dx, dz) = (dz, -dx); _siteSide = new Vector3(s.X + dx, 0, s.Z + dz);
        _raising = 12; _onSite = false; _blows = 0; _hammerAt = 0; _struck = false; _me.Goal = null; _me.Held = Tool.Hammer;
    }
    string? Lacks(Settler me, Planned p)
    {
        var part = Lots.PartOf(p.Piece)!; if (me.CanPutUp(part)) return null; int planks = Left().Sum(l => Lots.PartOf(l.Piece)!.Planks);
        return $"You are out of planks: {part.Label.ToLower()} takes {part.Planks} and you carry {me.Has(Stuff.Plank)}. The rest of it wants {planks}. It stays marked out here.{(me.Has(Ware.Log) > 0 ? " U splits your logs into planks." : "")}";
    }

    /// <summary>They walk to the front of it by themselves.</summary>
    bool ToSite(ref Vector3 wish) { if (_onSite) return false; var to = _siteSide - _me.Feet; to.Y = 0; wish = to.Normalized() * Mathf.Min(1, to.Length() * 2.5f); return to.Length() > 5; }

    void Raising(float delta)
    {
        Cleaving(delta);
        if (_raising <= 0 || _self is not { } me) return; if (_site is not { } s) { StopRaising(); return; } var middle = new Vector3(s.X, _me.Feet.Y, s.Z);
        if (!_onSite)
        {
            var to = _siteSide - _me.Feet; to.Y = 0; _raising -= delta; if (to.Length() > 0.3f && _raising > 0.01f) return;
            if (new Vector2(_me.Feet.X - s.X, _me.Feet.Z - s.Z).Length() > SiteReach) { StopRaising(); _hud.Flash("Something is in the way."); return; } _onSite = true; _raising = 1; _me.Face(middle);
        }
        var left = Left(); if (left.Count == 0) { Finished(s.Plan); return; } var next = left[0]; if (Lacks(me, next) is { } lacks) { StopRaising(); _hud.Flash(lacks); return; }
        _hammerAt += delta / HammerSeconds; _me.Work(Clip.Hammer, Mathf.Min((float)_hammerAt, 0.999f));
        if (!_struck && _hammerAt >= 0.5)
        {
            _struck = true; _blows++; bool last = _blows >= BlowsAPiece; var at = new Vector3(next.X, Houses.Footing + next.Floor * 3 + 1, next.Z); _sounds.Play(last ? Noise.CleanChop : Noise.Chop, 0.8f, pitch: last ? 1.15f : 1.6f); if (last) Shake(0.05f);
            if (last)
            {
                _blows = 0; if (_built.WhyNot(next, null) is { } no || !_built.PutUp(next)) { StopRaising(); _hud.Flash(_built.WhyNot(next, null) ?? "It would not go up."); return; }
                lock (_gate) me.PutUp(Lots.PartOf(next.Piece)!); KeepBuilt(); Puff(at, new Color(0.6f, 0.5f, 0.36f), 22, Vector3.Up * 1.5f, 0.07f, 0.8f, 0.9f); if (left.Count == 1) Finished(s.Plan);
            }
        }
        if (_hammerAt >= 1) { _hammerAt = 0; _struck = false; }
    }
    void Finished(HousePlan plan) { StopRaising(); _site = null; _sounds.Play(Noise.Better, 0.9f); _hud.Flash($"{plan.Label} of your own stands. Go in, and make a bed in it."); }

    // ---- what is at hand here ----

    /// <summary>The house they are at work on, or their own floor and bed: what F would do there. True if there is something.</summary>
    bool LookAtOwn(Point at)
    {
        if (_self is not { } me) return false;
        if (_site is { } s && Map.Distance(at, new Point(s.X, -s.Z)) < (_raising > 0 ? SiteReach : s.Plan.Half + 3)) { var left = Left(); int all = s.Plan.Pieces.Count; if (left.Count > 0) { _hand = Hand.Site; _prompt = _raising > 0 ? $"{all - left.Count} of {all} pieces up" : $"F  go on with {s.Plan.Label.ToLower()}: {all - left.Count} of {all} pieces up, {left.Sum(l => Lots.PartOf(l.Piece)!.Planks)} planks still to go{(me.Has(Ware.Log) > 0 ? "  ·  U  split your logs into planks" : "")}"; return true; } }
        if (_realm.BedOf(me, at) is { Let: false } bed && (_realm.RoofOver(me, at) != null || Map.Distance(bed.At, at) < 1.5)) { bool late = _frame.Hour >= 16 || _frame.Hour < 5; _hand = Hand.Bed; _prompt = late ? "F  lie down until morning  ·  J  see to your bed" : "J  see to your bed. From four in the afternoon you can lie down until morning."; return true; }
        // A room of their own with no bed in it yet.
        if (_realm.OwnBeds.Any(b => b.Keeper == me) || _realm.RoofOver(me, at) is not > 0.99) return false; string? no = _realm.WhyNoBed(me, at); _hand = Hand.Bed; _prompt = no == null ? $"F  make a bed here ({Realm.PlanksForABed} planks, a length of cloth or a hide)" : $"No bed yet. {no}"; return true;
    }

    void LiesDown()
    {
        if (_self is not { } me) return; string? say = null; bool sleeps = false;
        Ask(() => { if (_realm.BedOf(me, MyPoint) is { Let: false }) sleeps = _frame.Hour >= 16 || _frame.Hour < 5; else say = _realm.WhyNoBed(me, MyPoint) ?? (_realm.MakeBed(me, MyPoint) != null ? "You make a bed. It is yours, and costs nothing to sleep in." : null); }, wait: true);
        if (sleeps) { StopFelling(); int hours = (30 - _frame.Hour) % 24; _hud.Flash("You lie down."); StartSkip(hours == 0 ? 24 : hours); } else if (say != null) { _hud.Flash(say); if (say.StartsWith("You make")) _sounds.Play(Noise.CleanChop, 0.8f); }
    }
}
