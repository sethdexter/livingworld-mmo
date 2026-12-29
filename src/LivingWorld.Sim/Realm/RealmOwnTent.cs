namespace LivingWorld.Sim;

// A tent of somebody's own. The families who come by cart bring theirs and live in it until a house stands; whoever plays pitches one
// out of cloth or hides and two poles, sleeps in it, and takes it down again to carry on.
// shortcut: a family's tent is not made of counted cloth and poles as this one is; count theirs too when what a household owns is all real.

/// <summary>A tent somebody played has pitched: where it stands, which way it opens, and what lies over its poles.</summary>
public sealed class OwnTent
{
    public required Settler Keeper { get; set; } public required Point At { get; init; } public required double Facing { get; init; }
    /// <summary>Hides over the poles rather than cloth: that is what comes back when it is struck.</summary>
    public bool Hides { get; init; }
}

public sealed partial class Settler
{
    /// <summary>Asleep under canvas: in their own tent, or their family's.</summary>
    public bool LiesInATent { get; internal set; }
}

public sealed partial class Realm
{
    List<OwnTent>? _ownTents;      // a land kept from before has none
    /// <summary>Every tent that somebody played has standing.</summary>
    public IReadOnlyList<OwnTent> OwnTents => _ownTents ??= new();

    /// <summary>What a tent takes: so many lengths of cloth, or as many hides, and logs for its poles.</summary>
    public const int ClothForATent = 3, PolesForATent = 2;
    /// <summary>How near a tent somebody has to be to lie down in it or take it down, and how far tents keep from each other, in metres.</summary>
    public const double TentWithin = 2.5, TentsApart = 6;
    /// <summary>What an hour asleep in a tent mends, and the most a day in one does: between the bare ground and a bed. Without a bed nobody is ever quite rested.</summary>
    public const double TentMendsAnHour = 4;
    public const int TentMendsADay = 16;

    public OwnTent? TentOfTheirOwn(Settler who) => OwnTents.FirstOrDefault(c => c.Keeper == who);
    /// <summary>The tent that is theirs to sleep in, and which way it opens: their own, or the one their family lives in.</summary>
    public (Point At, double Facing)? TentOf(Settler who) => TentOfTheirOwn(who) is { } own ? (own.At, own.Facing) : KinOf(who) is { } kin && InATent(kin) ? (kin.Tent.At, kin.Tent.Facing) : null;
    /// <summary>That tent, if they stand near enough to lie down in it.</summary>
    public (Point At, double Facing)? TentFor(Settler who, Point at) => TentOf(who) is { } tent && Map.Distance(tent.At, at) < TentWithin ? tent : null;
    /// <summary>Where the feet of whoever sleeps in a tent lie: a little towards its mouth, so that they lie along its middle with the head inside.</summary>
    static Point BedrollIn((Point At, double Facing) tent) => new(tent.At.X + 0.85 * Math.Cos(tent.Facing), tent.At.Y + 0.85 * Math.Sin(tent.Facing));

    /// <summary>Why they cannot pitch a tent on a spot, in words for them, or null if they can.</summary>
    public string? WhyNoTent(Settler who, Point at)
    {
        if (!_settlers.Contains(who)) return "";
        if (TentOfTheirOwn(who) is { } own) return $"You have a tent standing {Map.Distance(own.At, at):0} m from here. Strike that one first.";
        if (WhyNotBuild(who, at) is { } ground) return ground;
        if (Families.Exists(f => !f.Gone && InATent(f) && Map.Distance(f.Tent.At, at) < TentsApart) || OwnTents.Any(c => Map.Distance(c.At, at) < TentsApart)) return "Another tent stands too near.";
        if (who.Has(Ware.Cloth) < ClothForATent && who.Has(Ware.Hide) < ClothForATent || who.Has(Ware.Log) < PolesForATent) return $"A tent takes {ClothForATent} lengths of cloth or {ClothForATent} hides, and {PolesForATent} logs for its poles.";
        return null;
    }

    /// <summary>They pitch a tent there, out of what they carry. Null if they cannot.</summary>
    public OwnTent? PitchTent(Settler who, Point at, double facing)
    {
        if (WhyNoTent(who, at) != null) return null; bool hides = who.Has(Ware.Cloth) < ClothForATent; var cover = hides ? Ware.Hide : Ware.Cloth;
        if (!who.Spend(cover, ClothForATent)) return null; if (!who.Spend(Ware.Log, PolesForATent)) { who.Take(cover, ClothForATent); return null; }
        var tent = new OwnTent { Keeper = who, At = at, Facing = facing, Hides = hides }; (_ownTents ??= new()).Add(tent); who.Done.Add("tent"); who.Touch(); return tent;
    }

    /// <summary>They take their tent down, from beside it, and carry its cover and its poles again. What they cannot carry lies where it stood. False if they are not at it.</summary>
    public bool StrikeTent(Settler who, Point at)
    {
        if (TentOfTheirOwn(who) is not { } tent || Map.Distance(tent.At, at) > StrikesWithin) return false; var cover = tent.Hides ? Ware.Hide : Ware.Cloth;
        int cloth = who.Take(cover, ClothForATent), poles = who.Take(Ware.Log, PolesForATent);
        if (cloth < ClothForATent || poles < PolesForATent) Lies(who, tent.At, 0, (cover, ClothForATent - cloth), (Ware.Log, PolesForATent - poles));
        _ownTents!.Remove(tent); who.Done.Add("struck"); who.Touch(); return true;
    }
    public const double StrikesWithin = 4;

    /// <summary>A night by a tent of theirs: fair rest, never a bed's. In winter canvas alone keeps off half the frost, and a fire the rest.</summary>
    bool NightInATent(Settler who)
    {
        if (who.Stood is not { } at || TentOf(who) is not { } tent || Map.Distance(tent.At, at) > HomeWithin) return false; who.Slept = Night.Tent;
        if (Season != 3 || NightFire(who))
        {
            int rested = (int)(RestedWithoutABed * 100); if (who.DaysHungry == 0 && who.Health < rested) who.Restore(Math.Min(rested, who.Health + TentMendsADay));
            who.NightWord = Season != 3 ? "You slept in your tent." : "You slept in your tent, and a fire kept the frost off."; return true;
        }
        if (who.Health <= ColdLeaves) Edge(who, "cold"); who.Weaken(ColdBites / 2, ColdLeaves);
        who.NightWord = $"You slept in your tent, but the frost came through. {FireLogs} logs for a fire would have kept it off."; return true;
    }
}
