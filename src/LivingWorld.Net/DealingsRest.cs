using LivingWorld.Sim;
namespace LivingWorld.Net;

// Sitting down, lying down in a bed and standing at a bar: the same places the land's own people take, in the same poses, for all to see.
sealed partial class Dealings
{
    Perch? _perch;
    /// <summary>They have taken a seat, or their stand at a bar.</summary>
    bool Perched => _busy == Busy.Sit && _perch != null;
    /// <summary>What can be dealt with from a seat or a bar: whoever is by, and a fire or a stall within reach.</summary>
    static bool FromASeat(Hand what) => what is Hand.Person or Hand.Player or Hand.Fire or Hand.Evening or Hand.Stall;

    /// <summary>The nearest free seat, side of a bed or stand at a bar before them, on their own floor and with no wall between.</summary>
    Perch? ToRest(double reach, Rests? kind = null) => _frames.Perches(At).Concat(Yards.Perches(At))
        .Where(p => (kind == null || p.Kind == kind) && Math.Abs(p.Up - Up) < 1.2 && Faces(p.At, reach) && (p.Yard < 0 || !Yards.Between(At, p.At, Up, true)) && !_frames.IsTaken(p, Now, Part))
        .OrderBy(p => Map.Distance(p.At, At)).Cast<Perch?>().FirstOrDefault();

    /// <summary>Whether a bed is theirs to lie in: their own household's, one they pay for, one in an inn they own or a house they may build on, or nobody's.</summary>
    bool MayLie(in Perch bed)
    {
        if (bed.Yard >= 0) return Yards.Find(bed.Yard)?.Lets(Who) == true; int family = bed.Family; var at = bed.At;
        return family < 0 || Me.Bed == family || _realm.KinOf(Me)?.Id == family || _realm.Works.Any(w => w.Landlord == Me && w.Owner == family && Map.Distance(w.Place.At, at) < 12);
    }
    string RestPrompt(in Perch p) => p.Kind == Rests.Seat ? "F  sit down" : p.Kind == Rests.Bar ? "F  stand at the bar" : MayLie(p) ? "F  lie down in the bed" : p.Yard >= 0 ? "Somebody else's bed" : $"The {_realm.NameOf(_realm.Families[p.Family])} family's bed: rent one of them to lie in it";
    void Rest(double now) { if (ToRest(HandReach) is not { } p || Me.Riding || Bound) return; if (p.Kind != Rests.Bed) Settles(p, now); else if (MayLie(p)) LiesDown(p, now); if (_busy is Busy.Sit or Busy.Lie) _frames.Taken = _frames.Taken.Append((p.At, p.Up)).ToArray(); }      // theirs at once: the host counts again at its next look about
    void Settles(Perch p, double now) { _perch = p; _page = ""; _busy = Busy.Sit; _busyUntil = now + 1e9; _busyAt = At; }
    void LiesDown(Perch? bed, double now) { if (_realm.Rest(Me, At, Facing, HourOfTheLand, bed) is { Length: > 0 } lain) { _page = ""; _word = lain; _busy = Busy.Lie; _busyUntil = now + 1e9; _busyAt = At; } }

    /// <summary>Where their body is while it is not where they stand: in the seat, at the bar, or lying down. Null while they are on their feet.</summary>
    public (Point At, double Up, double Facing)? Body => Perched ? (_perch!.Value.At, _perch.Value.Up, _perch.Value.Facing)
        : _busy == Busy.Lie && Me.LiesAt is { } lies ? (lies, Me.LiesUp > 0 ? Me.LiesUp : Up + (!Me.LiesInATent && Map.Distance(lies, At) > 0.05 ? Host.BedHigh : 0), Me.LiesFacing) : null;
}
