namespace LivingWorld.Sim;

/// <summary>What one household has against something built by hand that stands between its door and the well.</summary>
public sealed class Hindrance
{
    public required int Family { get; init; } public required int Place { get; init; } public required int Since { get; init; }
    /// <summary>Metres further each way than it would be. Infinite while there is no way at all.</summary>
    public double Extra { get; internal set; }
    public bool Shut => double.IsPositiveInfinity(Extra);
    /// <summary>What the going round costs them a day in work they do not do, and what they hold against the builder so far.</summary>
    public double ADay { get; internal set; } public double Owed { get; internal set; }
    /// <summary>True once they have gone to the village about it. From then on they will not deal with the builder.</summary>
    public bool Told { get; internal set; }
    /// <summary>How many squares they have pulled down.</summary>
    public int Pulled { get; internal set; }
}

public sealed partial class Stead
{
    internal readonly List<Hindrance> Ways = new(); internal readonly HashSet<Point> Down = new(); internal readonly HashSet<int> ToldIn = new();
    /// <summary>The households it is in the way of, or that are still owed for when it was.</summary>
    public IReadOnlyList<Hindrance> Hinders => Ways;
    /// <summary>What they have to say to the builder today.</summary>
    public string WayWord { get; internal set; } = "";
}

public sealed partial class Family { /// <summary>The share of the day they lose going round what somebody has built in their way.</summary>
    public double GoesRound { get; internal set; } }

/// <summary>
/// A wall across somebody's way. Nothing forbids building between a household and the well. But they walk round it four times a day,
/// and that is work they do not do: it comes off their day like the carrying of water. They reckon it up and ask the builder to take
/// it away or pay for it. Unpaid, the impatient go to the village sooner and the patient later, and from then on the household will
/// not deal with the builder and the village sees no more building of theirs. When what they are owed has grown to what it would cost
/// them to pull the thing down, they pull it down, as much of it as is in their way, and the builder owes for that too. Several
/// households in one way reckon together, and then it is the village that clears it. A household shut in altogether does not wait.
/// </summary>
public sealed partial class Realm
{
    /// <summary>Squares of somebody's building one person pulls down in a day, and the least that is felt as further.</summary>
    public const double PulledADay = 8, FeltFurther = 2;
    readonly List<Family> _goRound = new();

    /// <summary>How many days of going round unpaid a household bears before it goes to the village: the restless few, the easy-going more.</summary>
    public double BearsDays(Family f) => Head(f) is { } p ? 2 + 6 * (1 - p.Nature.Restless) : 4;
    /// <summary>What a household has against somebody, if anything.</summary>
    public Hindrance? Hindered(Settler who, int family) => SteadOf(who)?.Ways.Find(h => h.Family == family);
    /// <summary>True while a household that has gone to the village about somebody's building is still hindered or still owed.</summary>
    bool Grudge(Family f, Settler who) => Hindered(who, f.Id) is { Told: true } h && (h.Extra >= FeltFurther || h.Owed >= 1);
    /// <summary>The squares of theirs that others have pulled down. The view takes its pieces off them and says so with <see cref="ClearedAway"/>.</summary>
    public IReadOnlyCollection<Point> PulledDown(Settler who) => SteadOf(who)?.Down ?? (IReadOnlyCollection<Point>)Array.Empty<Point>();
    /// <summary>The builder has cleared away what was left on the squares that were pulled down. They are open ground again.</summary>
    public void ClearedAway(Settler who) { if (SteadOf(who) is { Down.Count: > 0 } st) { RotLying(st); WentWith(st); st.Down.Clear(); who.Touch(); } }
    /// <summary>Pays a household what it holds against them, as far as their coins go. Returns what was paid.</summary>
    public long MakeGood(Settler who, int family)
    {
        if (Hindered(who, family) is not { } h || Families[family] is not { Gone: false } f) return 0; long pays = Math.Min(who.Coins, (long)Math.Ceiling(h.Owed)); if (pays <= 0) return 0;
        who.Pay(-pays); f.Coins += pays; f.Took += pays; h.Owed = Math.Max(0, h.Owed - pays); Know(who, family); who.Touch(); return pays;
    }
    /// <summary>What building on these squares as well would do to somebody's way to the well, in words, or null if nobody would feel it.</summary>
    /// <remarks>With the walls that would stand between them, only those count and the squares stay open to walk on. Without, each square counts as a wall.</remarks>
    public string? WouldBeInTheWay(Settler who, Point[] more, (Point A, Point B)[]? shut = null, (Point A, Point B)[]? doors = null)
    {
        if (shut != null && doors is { Length: > 0 }) shut = shut.Concat(doors).ToArray();   // a door is shut to the neighbours as a wall is
        string? worst = null; double most = FeltFurther;
        foreach (var s in Places)
        {
            if (!s.Living || !more.Any(s.Streets.Knows)) continue; var now = s.Streets.WellFlow;
            s.Streets.Supposing(more, false, then =>
            {
                foreach (int i in s.Families)
                {
                    var f = Families[i]; if (f.Gone || f.Members.Count == 0) continue; int door = s.Streets.DoorCell(HomeOf(f)); double was = s.Streets.Felt(now, door), far = s.Streets.Felt(then, door) - was; if (!(far > most) || double.IsInfinity(was)) continue;
                    most = far; worst = double.IsInfinity(far) ? $"That would shut the {NameOf(f)} family in. They would pull it down." : $"The {NameOf(f)} family would walk {far:N0} m further to the well, and hold you to it.";
                }
                return 0;
            }, shut);
        }
        return worst;
    }

    /// <summary>What a detour of so many metres each way takes of a working day.</summary>
    static double ShareOfDay(double extra) => double.IsInfinity(extra) ? 1 : Math.Min(1, 2 * extra * WalksADay / Walk / WorkHours);

    void WaysDay()
    {
        foreach (var f in _goRound) f.GoesRound = 0; _goRound.Clear();
        foreach (var st in _steads)
        {
            st.WayWord = ""; var who = st.Keeper; var seen = new HashSet<int>(); bool pulled = false; string torn = "";
            foreach (var s in Places)
            {
                if (!s.Living || st.Cells.Count == 0) continue; var mine = st.Cells.Where(s.Streets.Knows).ToList(); if (mine.Count == 0) continue;
                var walls = st.Said ? st.Walls() : null; if (walls is { Count: 0 }) continue;       // floors only: in nobody's way
                var was = s.Streets.Supposing(mine, true, far => s.Families.Select(i => s.Streets.Felt(far, s.Streets.DoorCell(HomeOf(Families[i])))).ToArray(), walls); var now = s.Streets.WellFlow; var here = new List<Hindrance>();
                for (int k = 0; k < s.Families.Count; k++)
                {
                    var f = Families[s.Families[k]]; if (f.Gone || f.Members.Count == 0 || double.IsNaN(was[k]) || double.IsInfinity(was[k])) continue;
                    double extra = s.Streets.Felt(now, s.Streets.DoorCell(HomeOf(f))) - was[k]; if (!(extra >= FeltFurther)) continue;
                    var h = st.Ways.Find(x => x.Family == f.Id); if (h == null) st.Ways.Add(h = new Hindrance { Family = f.Id, Place = s.Id, Since = Day });
                    double share = ShareOfDay(extra); int hands = Math.Max(1, f.Members.Count(i => Souls[i] is { Sick: false } p && p.Years(Day) is >= 16 and <= 58));
                    h.Extra = extra; h.ADay = share * hands * s.Market.DaysPay; h.Owed += h.ADay; seen.Add(f.Id); here.Add(h); if (f.GoesRound == 0) _goRound.Add(f); f.GoesRound = Math.Min(1, f.GoesRound + share);
                    if (!h.Told && (h.Shut || h.Owed >= h.ADay * BearsDays(f))) { h.Told = true; st.ToldIn.Add(s.Id); }
                }
                if (here.Count == 0) continue;
                // Pulling it down is work too. Whoever is shut in does not weigh it. The others do it when they are owed as much as it would cost them.
                var ways = here.ToDictionary(h => h, h => s.Streets.InTheWay(mine, HomeOf(Families[h.Family]), Families[h.Family].Id, walls)); var all = ways.Values.SelectMany(x => x).Distinct().ToList(); if (all.Count == 0) continue;
                double cost = all.Count / PulledADay * s.Market.DaysPay; var shut = here.Where(h => h.Shut).ToList();
                var down = shut.Count > 0 && here.Sum(h => h.Owed) < cost ? shut.SelectMany(h => ways[h]).Distinct().ToList() : here.All(h => h.Told) && here.Sum(h => h.Owed) >= cost ? all : null; if (down == null || down.Count == 0) continue;
                var doers = shut.Count > 0 && down.Count < all.Count ? shut : here; cost = down.Count / PulledADay * s.Market.DaysPay; bool walledIn = doers.Any(h => h.Shut);
                foreach (var c in down) { st.Cells.Remove(c); st.Down.Add(c); } pulled = true; HandChanged(down);
                // Their way is open again. Whether anything of it is left to go round shows tomorrow.
                foreach (var h in doers) { h.Extra = 0; h.ADay = 0; }
                if (doers.Count == 1)
                {
                    var h = doers[0]; var f = Families[h.Family]; h.Owed += cost; h.Pulled += down.Count; h.Told = true; st.ToldIn.Add(s.Id); f.GoesRound = Math.Min(1, f.GoesRound + down.Count / PulledADay);
                    torn = $"{torn} The {NameOf(f)} family of {s.Name} have pulled down {down.Count} {(down.Count == 1 ? "square" : "squares")} of what you built {(walledIn ? "round their door" : "across their way")}.".Trim();
                }
                else
                {
                    // Several in one way: the village sees to it and holds the builder to the cost with the ground rent.
                    st.Owed[s.Id] = st.Owed.GetValueOrDefault(s.Id) + cost; foreach (var h in doers) { h.Pulled += down.Count; h.Told = true; } st.ToldIn.Add(s.Id);
                    torn = $"{torn} {s.Name} has had {down.Count} {(down.Count == 1 ? "square" : "squares")} of what you built pulled down. It stood in the way of {doers.Count} households.".Trim();
                }
                Tell("building", $"What a stranger built at {s.Name} stood in people's way. {down.Count} {(down.Count == 1 ? "square of it has" : "squares of it have")} been pulled down.");
            }
            // Out of the way again, or the household gone: what is still owed stays owed, the rest is forgotten.
            foreach (var h in st.Ways) if (!seen.Contains(h.Family)) { h.Extra = 0; h.ADay = 0; }
            st.Ways.RemoveAll(h => Families[h.Family].Gone || h.Extra < FeltFurther && h.Owed < 1);
            foreach (int place in st.ToldIn.ToList()) if (!st.Ways.Exists(h => h.Place == place && h.Told)) st.ToldIn.Remove(place);
            st.WayWord = torn.Trim();
            foreach (var h in st.Ways)
            {
                var f = Families[h.Family]; string name = $"The {NameOf(f)} family of {Places[h.Place].Name}";
                st.WayWord = $"{st.WayWord} {(h.Extra >= FeltFurther ? h.Shut ? $"{name} cannot get out for what you have built." : $"{name} walk {h.Extra:N0} m further to the well round what you have built{(h.Told ? ", and have told the village" : ". They ask you to take it away or pay for the trouble")}." : $"{name} are still owed for the way you blocked.")} They hold {Math.Ceiling(h.Owed):N0} against you.".Trim();
            }
            if (st.Ways.Count > 0 || pulled) who.Touch();
        }
    }
}
