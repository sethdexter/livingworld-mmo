namespace LivingWorld.Sim;

// The town hall is whichever building the leader of a place names: one that is everybody's, or one their own household keeps. The chest of the
// place stands in it. A place that is taxed and has no such building puts up a market hall for it, and until then the chest stands by the square.

public sealed partial class Settlement
{
    int _hall, _chestIn;
    /// <summary>The building its leader has named the town hall, by the number of the structure, and the one the chest stands in. -1 for none.</summary>
    public int Hall { get => _hall - 1; internal set => _hall = value + 1; }
    public int ChestIn { get => _chestIn - 1; internal set => _chestIn = value + 1; }
}

public sealed partial class Realm
{
    /// <summary>What the leader of a place could name its town hall: what is finished, can be gone into and has room for the chest. Not where people are held or coin is struck.</summary>
    public List<Structure> Halls(Settlement s) => s.Works.Where(w => w.Done && w.Plan is not "jail" and not MintPlan && !Structure.IsByre(w.Plan) && (w.Keeper is { } keeps ? keeps.Soul >= 0 && keeps.Soul == s.Leader : w.Owner < 0 || s.Leader >= 0 && w.Owner == Souls[s.Leader].Family) && Rooms.OfPlan(w.Plan) is { Coffer: not null, Floor.Length: > 20 }).ToList();
    public Structure? TownHall(Settlement s) => s.Hall < 0 ? null : Halls(s).Find(w => w.Id == s.Hall);

    /// <summary>What a place puts up for everybody to come together in.</summary>
    static bool IsPublic(Structure w) => w is { Owner: < 0, Keeper: null, Done: true, Plan: "market_hall" or "chapel" };

    /// <summary>Each morning the chest is carried to where it belongs. A villager who leads names the market hall or chapel nearest their own door and stays with it, or for want of one a building of their household's; a played one says so themselves.</summary>
    void SeesToTheHall(Settlement s)
    {
        if (s.ChestDay == 0) return; var hall = TownHall(s);
        if (s.Leader >= 0 && !IsPlayed(s.Leader) && (hall == null || !IsPublic(hall)) && Halls(s) is { Count: > 0 } all)
        { var door = HomeOf(Families[Souls[s.Leader].Family]); hall = all.OrderBy(w => IsPublic(w) ? 0 : 1).ThenBy(w => Map.Distance(w.Place.At, door)).First(); }
        s.Hall = hall?.Id ?? -1;
        if (s.ChestIn == s.Hall) return;
        if (hall != null) { (s.ChestAt, double turned) = Rooms.On(hall.Place, Rooms.OfPlan(hall.Plan)!.Coffer!.Value); s.ChestFacing = turned; s.ChestIn = hall.Id; Tell("rule", $"{(s.Leader >= 0 ? Souls[s.Leader].Name : s.Name)} makes the {Structure.Called(hall.Plan)} of {s.Name} its town hall, and the chest is carried in."); }
        else if (Puts(s, 0, 95) is { } spot) { (s.ChestAt, s.ChestFacing) = spot; s.ChestIn = -1; Tell("rule", $"{s.Name} has no town hall any more. Its chest is set down by the square."); }
    }
    /// <summary>Whoever leads a place, or keeps it for whoever does, names its town hall.</summary>
    public string NameHall(Settler who, int structure)
    {
        if (LedBy(who) is not { } s || Halls(s).Find(w => w.Id == structure) is not { } hall) return "That is not yours to say."; s.Hall = hall.Id;
        return $"The {Structure.Called(hall.Plan)} is the town hall of {s.Name} from now on.{(s.ChestDay > 0 && s.ChestIn != hall.Id ? " The chest will stand in it by tomorrow morning." : "")}";
    }
}
