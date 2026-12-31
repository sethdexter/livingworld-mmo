using LivingWorld.Sim;
using System.Globalization;
namespace LivingWorld.Net;

// Working their own strip spell after spell, and what is pegged out on the ground for them. As when somebody plays alone, only that the days
// belong to everybody here: nobody can let them go by.
sealed partial class Dealings
{
    Turf _turf; Point _turfAt; double _turfOn = -9; Frame? _turfIn; Point[]? _couldHave;
    /// <summary>The fields look other than they did, by this player's doing.</summary>
    public bool Tilled { get; set; }

    /// <summary>What the ground under their feet is to them. To find whether a strip would fit takes a while, so it is kept while they stay about there.</summary>
    Turf Ground()
    {
        if (_turfIn == Now && _clock < _turfOn + 1 && Map.Distance(At, _turfAt) < 0.5) return _turf; (_turfAt, _turfOn, _turfIn) = (At, _clock, Now); return _turf = _realm.GroundAt(Me, At);
    }
    bool Seeks => Me.HeartOn == "land" && _realm.HoldingOf(Me) is not { Strips.Count: > 0 };

    /// <summary>What to say of the ground here, and whether F works it. Null if there is nothing to be said of it.</summary>
    (bool Works, string Prompt)? OnGround()
    {
        var g = Ground(); if (g.What == Footing.None || g.What == Footing.New && !Seeks || g is { What: Footing.Beside or Footing.New, No: not null } || g.What != Footing.Yours && _realm.ByWater(At)) return null;
        return g.What switch
        {
            Footing.Yours => (true, (_realm.AsksHere(Me, At) is not { } asks ? "Your strip wants nothing just now" : Me.DayLeft(_realm.Day) < 0.01 ? "You are too exhausted to go on here" : $"F  {asks} your strip") + "  ·  L  your land and beasts"),
            Footing.Taken => (false, g.No ?? ""), _ => (false, g.No ?? (g.What == Footing.Free ? "L  this strip is nobody's" : g.What == Footing.New ? "L  you could break new ground here" : "L  there is room for one more strip here")),
        };
    }
    /// <summary>A field they set out on the screen: "layfield:x:y:facing:along:strips". It has to be where they are.</summary>
    bool FieldDo(string what)
    {
        if (!what.StartsWith("layfield:")) return false;
        var w = what.Split(':'); var n = new double[5]; if (w.Length != 6 || Bound || _busy == Busy.Lie) return true;
        for (int i = 0; i < 5; i++) if (!double.TryParse(w[i + 1], CultureInfo.InvariantCulture, out n[i])) return true;
        var mid = new Point(n[0], n[1]); if (!(Map.Distance(At, mid) <= FieldWithin)) { _word = "Too far away. Walk closer."; return true; }
        if (n[4] != Math.Floor(n[4])) return true;
        _word = _realm.LayField(Me, mid, n[2], n[3], (int)n[4]) ?? "The field is yours to work."; Tilled |= _realm.HoldingOf(Me) != null; _turfOn = -9; _couldHave = null; return true;
    }
    public const double FieldWithin = 40;
    void Till(double now)
    {
        // With nothing to do here, or no strength left for it, the land says so at once.
        if (_realm.SkyAt(At, Protocol.HourOf(Now) + Part).Storm > 0.5) { _word = "Nobody can work the land in this storm. Wait until it has passed."; return; }
        if (_realm.AsksHere(Me, At) == null || Me.DayLeft(_realm.Day) < 0.01) { _word = _realm.TillHere(Me, At).Say; return; }
        Begin(_realm.GroundAt(Me, At).Strip is { Rough: > 0 } ? Busy.Clear : Busy.Till, now, SpellSeconds);
    }
    /// <summary>One spell done, and on with the next, until the day or the work is done or they walk off.</summary>
    void OneSpell(double now)
    {
        var did = _realm.TillHere(Me, At); _word = did.Say; if (!did.Done) return; Tilled = true; _turfOn = -9; if (_realm.AsksHere(Me, At) == null) return; if (Me.DayLeft(_realm.Day) < 0.01) { _word += " That has exhausted you."; return; }
        _busy = _realm.GroundAt(Me, At).Strip is { Rough: > 0 } ? Busy.Clear : Busy.Till; _busyUntil = now + SpellSeconds;
    }

    /// <summary>What stands pegged out for them and nobody else: what is theirs and still bare, the strip they stand on if they could have it, or else the one that would be least trouble to come by, if they are looking for land.</summary>
    public List<Point[]> Pegs()
    {
        var all = new List<Point[]>(); if (_realm.HoldingOf(Me) is { } h) foreach (var x in h.Strips) if (x.Sown < 1 && x.Reaped <= 0) all.Add(x.Edge); if (!Seeks) _couldHave = null;
        var g = Ground(); if (g.No == null && (Seeks && g.What == Footing.New || g.What is Footing.Free or Footing.Beside) && g.Edge != null) all.Add(g.Edge); else if (_couldHave != null) all.Add(_couldHave); return all;
    }
}
