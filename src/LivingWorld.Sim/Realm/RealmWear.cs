namespace LivingWorld.Sim;

public sealed partial class Stead
{
    /// <summary>The planks in everything that stands here, if whoever built has said (<see cref="Realm.TimberIn"/>). Nought while nobody has: then nothing of it weathers.</summary>
    public int Timber { get; internal set; }
    /// <summary>Planks' worth of it that weather has spoiled and nobody has made good yet.</summary>
    public double Worn { get; internal set; }
}

// What somebody played has built by hand weathers as the villagers' houses do, by the same share of its timber a year, and wants planks now
// and then. Left alone the roof comes to let the weather in, and then it shuts the room less: more logs on a winter night, a deeper cold
// without them, a chest easier come at. Nothing is asked of a building whose timber nobody has told the land.
public sealed partial class Realm
{
    /// <summary>The planks in what has been built by hand, as <see cref="SetBuilt"/> wants them: what every piece that stands took.</summary>
    public static int TimberIn(IEnumerable<Lot> lots) { int n = 0; foreach (var lot in lots) foreach (var p in lot.Pieces) n += Lots.PartOf(p.Piece)?.Planks ?? 0; return n; }

    /// <summary>How badly a roof lets the weather in, 0 to 1, by the share of the building's timber that is spoiled. A year's weather does nothing yet; eight or nine years unseen to and it is no roof.</summary>
    static double Leaking(double worn, double timber) => timber > 0 ? Math.Clamp((worn / timber - 0.04) / 0.3, 0, 1) : 0;
    /// <summary>How badly the roof of what somebody has built lets the weather in, 0 to 1.</summary>
    public double Leaks(Settler keeper) => SteadOf(keeper) is { } st ? Leaking(st.Worn, st.Timber) : 0;

    /// <summary>Takes the timber of a building as the builder now says it is; a caller that does not say leaves it as it was. What is taken down takes its share of the rot with it; what is put up is sound.</summary>
    void SetTimber(Stead st, int? timber)
    {
        if (timber is not { } said) return; int now = Math.Max(0, said); if (now == st.Timber) return;
        if (now < st.Timber) st.Worn *= now / (double)st.Timber; st.Timber = now; st.Keeper.Touch();
    }
    /// <summary>A day of weather on what stands by somebody's own hand.</summary>
    void SteadsWeather() { foreach (var st in _steads) if (st.Timber > 0 && st.Cells.Count > 0) st.Worn = Math.Min(st.Timber * SpoilsAtMost, st.Worn + st.Timber * RotsAYear / World.DaysPerYear); }

    /// <summary>Why they cannot see to their building's timber here and now. Null if they can.</summary>
    public string? WhyNotPatch(Settler who, Point at)
    {
        if (!_settlers.Contains(who) || SteadOf(who) is not { Timber: > 0 } st || OwnSquare(who, at) == null) return "Stand on what you have built to see to it.";
        if (st.Worn < 1) return "Nothing of it wants a plank yet."; if (who.Has(Ware.Tool) < 1) return "You need a tool for it."; if (who.Has(Ware.Plank) < 1) return "It wants planks, and you have none with you.";
        if (who.DayLeft(Day) < 0.01) return "The day is done."; return null;
    }
    /// <summary>
    /// A spell on their own building with planks and a tool: spoiled timber comes out and sound planks go in, at a builder's pace, as many
    /// as the spell, the pack and the damage allow. Returns the planks set.
    /// </summary>
    public int PatchUp(Settler who, Point at)
    {
        if (WhyNotPatch(who, at) != null || SteadOf(who) is not { } st) return 0; double hand = Strength(who); if (hand <= 0) return 0;
        int n = Math.Min(Math.Min(who.Has(Ware.Plank), (int)Math.Floor(st.Worn)), Math.Max(1, (int)Math.Round(Carpentry.PlanksPerDay * hand))); who.Spend(Ware.Plank, n); st.Worn = Math.Max(0, st.Worn - n); who.Touch(); return n;
    }
}
