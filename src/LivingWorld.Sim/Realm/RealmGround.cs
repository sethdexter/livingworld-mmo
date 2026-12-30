namespace LivingWorld.Sim;

public sealed partial class Stead
{
    // What each place wants today for the ground this stands on there, and what it is still owed.
    internal readonly Dictionary<int, double> Rents = new(), Owed = new();
    /// <summary>What the ground costs a day, all places together, and what is owed for it.</summary>
    public double Rent => Rents.Values.Sum(); public double Owes => Owed.Values.Sum();
    public double RentIn(int place) => Rents.GetValueOrDefault(place); public double OwesTo(int place) => Owed.GetValueOrDefault(place);
    /// <summary>What the places have to say about it today.</summary>
    public string Word { get; internal set; } = "";
}

/// <summary>
/// Ground rent. Inside a village, a square somebody has built on by hand is a square nobody else's house can stand on, and whoever would
/// have built there builds further out and walks that much further every day. What those steps are worth at a day's pay here is what
/// the village wants for the square: much by the well of a big place, next to nothing at its edge, nothing beyond the last house.
/// It goes to the village chest, so the market there owes that much less in dues. Who does not pay may build no more, and after a
/// while the village holds what stands there against the debt.
/// </summary>
public sealed partial class Realm
{
    /// <summary>Walks a grown person makes in a day between their door and the middle of the place, and the squares a house and its yard take.</summary>
    const double WalksADay = 4, PitchSquares = 16;
    /// <summary>Days of rent somebody may owe before the village lets them build no more, and before it holds what stands there.</summary>
    public const int RentWaits = 10, RentHolds = 40;

    /// <summary>The place whose houses stand all round this spot, if there is one.</summary>
    Settlement? Crowds(Point at) { foreach (var s in Places) if (s.Living && Map.Distance(at, s.Centre) < s.Streets.Reach) return s; return null; }
    double RentOn(Settlement s, Point at)
    {
        double further = Math.Max(0, s.Streets.Reach - Map.Distance(at, s.Centre)), grown = Math.Max(1, s.People / (2.0 * Math.Max(1, s.Families.Count)));
        return 2 * further * WalksADay / Walk / WorkHours * grown * s.Market.DaysPay / PitchSquares;
    }
    /// <summary>What a place would want a day for one 2 m square built on here. 0 where no village stands round it.</summary>
    public double GroundRent(Point at) => Crowds(at) is { } s ? RentOn(s, at) : 0;
    public Stead? SteadOf(Settler who) => _steads.Find(x => x.Keeper == who);
    /// <summary>True if the village round this spot holds what they built there against what they owe. Nothing of it may be taken down then.</summary>
    public bool GroundHeld(Settler who, Point at) => SteadOf(who) is { } st && Crowds(at) is { } s && Late(st, s, RentHolds);
    static bool Late(Stead st, Settlement s, int days) => st.OwesTo(s.Id) > Math.Max(1, days * st.RentIn(s.Id));

    void GroundDay()
    {
        SeesPlots();
        foreach (var st in _steads)
        {
            st.Rents.Clear(); st.Word = st.LeaveOn == Day ? st.LeaveWord : ""; var who = st.Keeper;
            foreach (var c in st.Cells) if (Crowds(c) is { } s) st.Rents[s.Id] = st.Rents.GetValueOrDefault(s.Id) + RentOn(s, c);
            foreach (var (place, rent) in st.Rents) st.Owed[place] = st.Owed.GetValueOrDefault(place) + rent;
            foreach (int place in st.Owed.Keys.ToList())
            {
                var s = Places[place]; if (!s.Living) { st.Owed.Remove(place); continue; }
                long pays = Math.Min(who.Coins, (long)st.Owed[place]); if (pays > 0) { who.Pay(-pays); s.Treasury += pays; st.Owed[place] -= pays; who.Touch(); }
                if (!st.Rents.ContainsKey(place) && st.Owed[place] < 1) { st.Owed.Remove(place); continue; }
                if (Late(st, s, RentHolds)) st.Word = $"{st.Word} {s.Name} holds what you built there against the {st.Owed[place]:N0} you owe for the ground.".Trim();
                else if (Late(st, s, RentWaits)) st.Word = $"{st.Word} You owe {s.Name} {st.Owed[place]:N0} for the ground. They will have no more of it until that is paid.".Trim();
            }
        }
        _steads.RemoveAll(st => st.Cells.Count == 0 && st.Owed.Count == 0 && st.Ways.Count == 0 && st.Down.Count == 0);
    }
}
