namespace LivingWorld.Sim;

public enum CrimeKind { Theft, Robbery, Killing, BreakingIn, Blows, Rule, Arson }

/// <summary>The numbers behind crime and the law.</summary>
/// <summary>How loud somebody is when they do a thing: sneaking, as anybody walks, or at a run or in armour that rings.</summary>
public enum Stir { Soft, Plain, Loud }

public static class Justice
{
    public static readonly string[] Names = { "theft", "robbery", "killing", "breaking in", "coming to blows", "breaking the place's own rule", "arson" };
    /// <summary>What the town fines for each, on top of twice what was taken or what the damage costs to make good.</summary>
    public static readonly int[] Fine = { 100, 300, 5000, 50, 100, 10, 1000 };
    /// <summary>How grave each is to those who saw it: how readily they tell, and how far the news goes. Breaking in, or a blow that did not kill, is no graver than a theft.</summary>
    public static readonly int[] Weighs = { 0, 1, 2, 0, 0, 0, 2 };
    /// <summary>How far people see what goes on, in metres: by day, by night, and from inside a house.</summary>
    public const double SeesByDay = 28, SeesByNight = 9, HearsIndoors = 6;
    /// <summary>How far to either side of where they face somebody sees, in radians: behind them they have only their ears.</summary>
    public const double SightArc = 1.9;
    /// <summary>How much farther a deed is heard from somebody running or in mail or plate, and how much less far from somebody sneaking. In the dark, somebody crouched is seen from half as far.</summary>
    public const double LoudCarries = 2, SoftCarries = 0.3, LowInTheDark = 0.5;
    /// <summary>How many dealings with a household it takes before all of them would know the face anywhere. Fewer give a smaller chance.</summary>
    public const int KnowsWell = 6;
    /// <summary>A hood or a mask hides this share of that.</summary>
    public const double HoodHides = 0.8;
    /// <summary>Days before people stop looking for someone they can only describe.</summary>
    public const int DescriptionFades = 12;
    /// <summary>What a townsperson has about them that can be taken by threat.</summary>
    public const int PurseShare = 20, MostInPurse = 400;
    /// <summary>A day in gaol works off this much of a fine.</summary>
    public const int DayWorksOff = 400, MostDays = 10;
    /// <summary>How near a guard has to be to know somebody they are looking for.</summary>
    public const double GuardKnowsAt = 14;
}

/// <summary>Something done to somebody, and what is known of who did it.</summary>
public sealed class Crime
{
    public required CrimeKind Kind { get; init; }
    public required Settler By { get; init; }
    public required int Victim { get; init; }
    public required int Day { get; init; }
    public required Point At { get; init; }
    public long Value { get; init; }
    /// <summary>What the culprit was wearing, as a number the view gives each outfit.</summary>
    public int Look { get; init; }
    /// <summary>Those who saw it.</summary>
    public IReadOnlyList<int> Witnesses => _witnesses;
    internal readonly List<int> _witnesses = new();
    /// <summary>Those of them who knew who it was.</summary>
    internal readonly List<int> _knew = new();
    /// <summary>The guards have been told of it.</summary>
    public bool Reported { get; internal set; }
    /// <summary>The guards have a name, and not only the clothes.</summary>
    public bool Named { get; internal set; }
    public bool Settled { get; internal set; }
    public long Fine => Justice.Fine[(int)Kind] + 2 * Value;
}

/// <summary>What came of a crime at the time.</summary>
public readonly record struct Deed(bool Done, string Say, long Coins, int Goods, int Seen, int GuardsSaw);

public sealed partial class Settler
{
    /// <summary>Who of the land they are speaking to at that one's own work, or -1 for nobody: only that one serves them. Null where nobody stands anywhere, as in a land run by itself.</summary>
    public int? AtPost;
    public bool Serving(int soul) => AtPost == null || AtPost == soul;
    /// <summary>What they have on, as a number for each outfit. Those who saw a crime but not whose it was remember this.</summary>
    public int Look { get; private set; }
    public bool Hooded { get; private set; }
    public void Dress(int look, bool hooded) { if (Look == look && Hooded == hooded) return; Look = look; Hooded = hooded; Version++; }
    /// <summary>Households that have dealt with them, and how often. This is all a name is: there are none over anybody's head.</summary>
    internal readonly Dictionary<int, int> _dealings = new();
    public int DealingsWith(int household) => _dealings.GetValueOrDefault(household);
}

/// <summary>
/// Crime and the law. There are no safe places and no lawless ones. What protects people is other people: a deed
/// has consequences if somebody saw it, knew the face or marked the clothes, and cared enough to tell a guard. So a
/// market at noon is safe, and the road over the bridge at night is not, and nobody had to say so.
/// </summary>
public sealed partial class World
{
    readonly List<Crime> _crimes = new();
    public IReadOnlyList<Crime> Crimes => _crimes;

    void Dealt(Settler who, int household) { if (household >= 0) who._dealings[household] = who.DealingsWith(household) + 1; }

    /// <summary>The chance that someone of a household knows this face on sight, dressed as it is now.</summary>
    double KnowsFace(int household, Settler who) => Math.Min(1, who.DealingsWith(household) / (double)Justice.KnowsWell) * (who.Hooded ? 1 - Justice.HoodHides : 1);

    /// <summary>Takes goods off somebody's stock, at their house or where they stand.</summary>
    public Deed Steal(Settler who, int victim, int count, Point at, double hourPart = 1)
    {
        if (Prey(who, victim, at, hourPart) is { } no) return no;
        var p = People[victim];
        if (StuffOf(p.Sells) is not { } what || p.Stock <= 0 || !Makes.ContainsKey(p.Job)) return new(false, "There is nothing here worth taking.", 0, 0, 0, 0);
        int n = who.Take(what, Math.Min(count, p.Stock));
        if (n <= 0) return new(false, "Your pack is full.", 0, 0, 0, 0);
        p.Stock -= n; Today.Thefts++;
        Note(p, $"is robbed of {n} {p.Sells.ToString().ToLower()}");
        return Commit(CrimeKind.Theft, who, p, (long)n * p.Price, at, hourPart, 0, n);
    }

    /// <summary>Makes somebody hand over their purse.</summary>
    public Deed Rob(Settler who, int victim, Point at, double hourPart = 1)
    {
        if (Prey(who, victim, at, hourPart) is { } no) return no;
        var p = People[victim]; var home = Households[p.Household];
        long coins = Math.Min(home.Coins / Justice.PurseShare, Justice.MostInPurse);
        if (coins <= 0) return new(false, "They have nothing on them.", 0, 0, 0, 0);
        home.Coins -= coins; who.Pay(coins);
        Note(p, $"is robbed of {coins} coins");
        return Commit(CrimeKind.Robbery, who, p, coins, at, hourPart, coins, 0);
    }

    /// <summary>Kills somebody. It is for good: they had a name, a trade and a family, and the family remembers.</summary>
    public Deed Kill(Settler who, int victim, Point at, double hourPart = 1)
    {
        if (Prey(who, victim, at, hourPart) is { } no) return no;
        var p = People[victim];
        var deed = Commit(CrimeKind.Killing, who, p, 0, at, hourPart, 0, 0);
        Today.Killed++;
        Die(p, "is murdered");
        Log("crime", $"{p.Name} has been murdered.");
        return deed;
    }

    Deed? Prey(Settler who, int victim, Point at, double hourPart)
    {
        if (!_settlers.Contains(who) || victim < 0 || victim >= People.Count || People[victim] is not { Alive: true, Side: Side.Town, Household: >= 0 } p) return new(false, "There is nobody there.", 0, 0, 0, 0);
        return Map.Distance(at, PositionOf(p, hourPart)) > HireBoard.Near && Map.Distance(at, HomeOf(p)) > HireBoard.Near ? new(false, "They are too far away.", 0, 0, 0, 0) : null;
    }

    Deed Commit(CrimeKind kind, Settler who, Person victim, long value, Point at, double hourPart, long coins, int goods)
    {
        var c = new Crime { Kind = kind, By = who, Victim = victim.Id, Day = Day, At = at, Value = value, Look = who.Look };
        double far = Hour is >= 7 and < 19 ? Justice.SeesByDay : Justice.SeesByNight;
        int guards = 0;
        foreach (var p in People)
        {
            if (!p.Alive || p.Side != Side.Town || p.AgeYears(Day) < 6 || kind == CrimeKind.Killing && p == victim || p.Place is Place.Road or Place.Jail) continue;
            // The one it is done to sees it if they are there. A thief at an empty house has only the neighbours to fear.
            if (Map.Distance(at, PositionOf(p, hourPart)) > (p == victim ? HireBoard.Near : Indoors(p) ? Justice.HearsIndoors : far)) continue;
            c._witnesses.Add(p.Id);
            if (_rng.Chance(KnowsFace(p.Household, who))) c._knew.Add(p.Id);
            if (p.Job == Job.Guard) { guards++; c.Reported = true; c.Named |= c._knew.Contains(p.Id); }
        }
        _crimes.Add(c);
        who.Touch();
        string say = c._witnesses.Count == 0 ? "Nobody saw." : guards > 0 ? "A guard saw you." : c._witnesses.Count == 1 ? "Somebody saw you." : $"{c._witnesses.Count} people saw you.";
        return new(true, say, coins, goods, c._witnesses.Count, guards);
    }

    /// <summary>
    /// In the evening those who saw something decide whether to tell. The one it was done to does. Others do it for a
    /// friend, or because it was a terrible thing, and keep quiet for somebody they have dealt with often.
    /// </summary>
    void WitnessesTell()
    {
        foreach (var c in _crimes)
        {
            if (c.Settled || c.Named || Day - c.Day > 3) continue;
            foreach (int id in c._witnesses)
            {
                var p = People[id];
                if (!p.Alive) continue;
                bool knew = c._knew.Contains(id);
                double tells = id == c.Victim ? 1 : 0.15 + 0.35 * (int)c.Kind + FeelingAbout(p, c.Victim) / 100.0 - (knew ? 0.05 * c.By.DealingsWith(p.Household) : 0);
                if (!_rng.Chance(tells)) continue;
                c.Reported = true;
                if (knew) { c.Named = true; Note(p, $"names a settler to the guards for {Justice.Names[(int)c.Kind]}"); break; }
            }
        }
        // A description is no use for long. A name is.
        _crimes.RemoveAll(c => c.Settled || !c.Named && Day - c.Day > Justice.DescriptionFades);
    }

    /// <summary>What the town wants of somebody it has a name for, all told.</summary>
    public long FineOn(Settler who) { long sum = 0; foreach (var c in _crimes) if (c.By == who && c is { Named: true, Reported: true, Settled: false }) sum += c.Fine; return sum; }
    public bool Wanted(Settler who) => FineOn(who) > 0;

    /// <summary>Whether the guards would stop somebody: for a name they have and a face they can see, or for clothes they were told of.</summary>
    bool LookedFor(Settler who, out bool byClothes)
    {
        byClothes = false;
        foreach (var c in _crimes)
        {
            if (c.By != who || !c.Reported || c.Settled) continue;
            if (c.Named && !who.Hooded) return true;
            if (c.Look == who.Look) byClothes = true;
        }
        return byClothes;
    }

    /// <summary>The guards near enough to somebody to know them for one they want. Empty for an honest face, or a changed coat and a hood.</summary>
    public List<int> GuardsWhoKnow(Settler who, Point at, double hourPart = 1)
    {
        var near = new List<int>();
        if (!LookedFor(who, out _)) return near;
        foreach (var p in People)
            if (p.Alive && p.Job == Job.Guard && p.Side == Side.Town && !Indoors(p) && Map.Distance(PositionOf(p, hourPart), at) <= Justice.GuardKnowsAt) near.Add(p.Id);
        return near;
    }

    /// <summary>
    /// The guards have somebody. They pay what is asked, or as much as they have and work off the rest in gaol. Those who
    /// were robbed get back what was taken. With that the matter is closed.
    /// </summary>
    /// <returns>The coins paid and the days to be spent in gaol.</returns>
    public (long Paid, int Days) Arrest(Settler who)
    {
        // Once they have somebody in hand, clothes that were told of are as good as a name.
        var mine = _crimes.Where(c => c.By == who && c.Reported && !c.Settled && (c.Named || c.Look == who.Look)).ToList();
        long owed = mine.Sum(c => c.Fine), paid = 0;
        if (owed == 0) return (0, 0);
        paid = Math.Min(owed, who.Coins);
        who.Pay(-paid);
        long left = paid;
        foreach (var c in mine)
        {
            c.Settled = true;
            long back = Math.Min(left, c.Value);
            var victim = People[c.Victim];
            if (victim.Alive && Households[victim.Household].Members.Count > 0) { Households[victim.Household].Coins += back; left -= back; }
        }
        Treasury += left;
        _crimes.RemoveAll(c => c.Settled);
        who.Touch();
        return (paid, (int)Math.Min(Justice.MostDays, (owed - paid + Justice.DayWorksOff - 1) / Justice.DayWorksOff));
    }

    /// <summary>
    /// Whether somebody will have nothing to do with a settler: they were wronged and know by whom, or saw it done to
    /// another, or the guards have the name and this is a face they know.
    /// </summary>
    public bool Shuns(int person, Settler who)
    {
        if (_crimes.Count == 0 || person < 0 || person >= People.Count) return false;
        int house = People[person].Household;
        foreach (var c in _crimes)
        {
            if (c.By != who || c.Settled) continue;
            if (c.Named && c.Reported && (!who.Hooded || who.DealingsWith(house) >= Justice.KnowsWell)) return true;
            foreach (int id in c._knew) if (People[id].Household == house) return true;
            if (c._witnesses.Contains(person) && c.Look == who.Look) return true;
        }
        return false;
    }

    /// <summary>The chance that a thief at the stalls is caught: it depends on how many guards there are to a head of the town.</summary>
    double ThiefCaught()
    {
        int guards = 0, people = 0;
        foreach (var p in People) if (p.Alive && p.Side == Side.Town) { people++; if (p.Job == Job.Guard && p.Health > 50) guards++; }
        return Math.Clamp(12.0 * guards / Math.Max(1, people), 0.05, 0.8);
    }
}
