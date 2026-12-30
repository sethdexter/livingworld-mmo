namespace LivingWorld.Sim;

/// <summary>
/// Nobody is nowhere. Whoever is out of sight under a roof is at a real thing in that building: in bed, on the bench at the table, at the
/// hearth with the pot, at the bench of their trade, on their own patch of floor. Which one follows from what they are doing that hour,
/// and that is their own affair (<see cref="RealmFrames.Plan"/>). Nothing here changes the land's business.
/// </summary>
public sealed partial class RealmFrames
{
    /// <summary>A building somebody can be inside today: where it stands, its rooms, who lives there, who has come in, and who is at the bench.</summary>
    sealed class Roof
    {
        public Plot Place; public Rooms Rooms = Rooms.Tent; public readonly List<int> Dwell = new(), Came = new(); public int AtBench = -1;
        /// <summary>The household whose roof it is, and where the chest stands that it keeps what it has in. -1 for a roof that is nobody's home.</summary>
        public int Family = -1; public Point Store;
        /// <summary>Their number here: those of the house in their own order, which keeps each in their own bed, and then whoever comes in, as they come.</summary>
        public int Slot(int id, out bool dwells)
        {
            int k = Dwell.IndexOf(id); dwells = k >= 0; if (dwells) return k;
            k = Came.IndexOf(id); if (k < 0) { k = Came.Count; Came.Add(id); } return Dwell.Count + k;
        }
    }
    Dictionary<Point, Roof> _roofs = new(); readonly Dictionary<Design, Rooms> _drawn = new();      // a new one each dawn, never changed after: others read it while the next hour is made

    /// <summary>Whether a wall stands between two spots: one of them is under a roof and the other is not under the same one.</summary>
    // shortcut: only villagers' houses are known here; what players build by hand lets every word through until yards are reckoned too.
    public bool WallBetween(Point a, Point b) => !SameRoof(a, b) && (SameRoof(a, a) || SameRoof(b, b));
    /// <summary>Whether whoever stands there is out in heavy rain, with no roof over them.</summary>
    public bool RainedOn(Point p, int day, double hour) => Realm.Pours(p, day, hour) && !SameRoof(p, p);
    /// <summary>Whether two spots are under one roof: somebody in the street is not in the room with whoever sits behind the wall.</summary>
    public bool SameRoof(Point a, Point b)
    {
        foreach (var roof in _roofs.Values) if (Map.Distance(roof.Place.At, a) < 30 && roof.Rooms.Covers(roof.Place, a) && roof.Rooms.Covers(roof.Place, b)) return true;
        return false;
    }

    bool _roofsKnown;
    /// <summary>Every roof there is this morning: each household's house or tent with all who sleep there, the owners first, and what people have built together.</summary>
    void Roofs()
    {
        var r = Realm; var were = this._roofs; var _roofs = new Dictionary<Point, Roof>();
        for (int pass = 0; pass < 2; pass++)
            foreach (var f in r.Families)
            {
                if (f.Gone || Realm.Roofed(f) != (pass == 0)) continue; var at = r.HomeOf(f);
                if (!_roofs.TryGetValue(at, out var roof))
                {
                    if (pass == 0) { var d = f.Home!.Design; if (!_drawn.TryGetValue(d, out var rooms)) _drawn[d] = rooms = Rooms.Of(Architect.Draw(d, out int shell), shell); roof = new Roof { Place = f.Home.Pitch.Place, Rooms = rooms }; }
                    else roof = new Roof { Place = new(at, f.Tent.Facing, 0) };
                    _roofs[at] = roof;
                    // The patch of floor farthest from the hearth: the corner nobody stands in until the house is full.
                    roof.Family = f.Id; roof.Store = Rooms.On(roof.Place, roof.Rooms.Floor.Length > 0 ? roof.Rooms.Floor[^1] : default).At;
                }
                roof.Dwell.AddRange(f.Members);
            }
        foreach (var w in r.Works) if (w.Done && Rooms.OfPlan(w.Plan) is { } rooms) _roofs[w.Place.At] = new Roof { Place = w.Place, Rooms = rooms };
        // shortcut: a tent somebody pitched today is canvas overhead from tomorrow's dawn; push roofs mid-day if rain under a fresh tent matters.
        foreach (var t in r.OwnTents) _roofs.TryAdd(t.At, new Roof { Place = new(t.At, t.Facing, 0) });
        // A household that has moved on still lies where it lay down last night, until it rises and goes.
        foreach (var b in _beings.Values) if (b.Hidden && !_roofs.ContainsKey(b.At) && were.TryGetValue(b.At, out var left)) _roofs[b.At] = left;
        this._roofs = _roofs; _roofsKnown = true;
    }

    /// <summary>How near its chest somebody has to stand to see into it, in metres.</summary>
    public const double StoreReach = 1.0;
    /// <summary>Every household's chest: where it stands, and whether under canvas, on the bare ground.</summary>
    public List<(Point At, bool Tent)> Stores() { if (!_roofsKnown) Roofs(); var all = new List<(Point, bool)>(); foreach (var o in _roofs.Values) if (o.Family >= 0 && !Realm.Families[o.Family].Gone) all.Add((o.Store, o.Rooms == Rooms.Tent)); return all; }
    /// <summary>Mugs of ale to a cask in an inn's store. Claude's number: an inn pours about 18 on a full day.</summary>
    public const double CaskHolds = 12;
    // shortcut: the places are written here, not in the kit; move them into the plan's furnish list when a third plan keeps ale.
    static readonly Dictionary<string, (float X, float Z)[]> CaskSpots = new() { ["inn"] = new[] { (-2.45f, 3.55f), (-2.45f, 2.95f), (-3.05f, 3.55f) }, ["waystation"] = new[] { (0.0f, -1.6f), (-0.6f, -1.6f), (-1.2f, -1.6f) } };
    /// <summary>The casks standing in every inn's store: as many as the ale its keepers really have fills, the last one part full.</summary>
    public List<Point> Casks()
    {
        var all = new List<Point>();
        foreach (var w in Realm.Works)
        {
            if (!w.Done || !CaskSpots.TryGetValue(w.Plan, out var spots) || w.Owner < 0 || w.Owner >= Realm.Families.Count || Realm.Families[w.Owner].Gone) continue;
            int n = (int)Math.Min(spots.Length, Math.Ceiling(Realm.Families[w.Owner].Stock[(int)Ware.Ale] / CaskHolds));
            for (int i = 0; i < n; i++) all.Add(Rooms.On(w.Place, new Stand(spots[i].X, 0, spots[i].Z, 0)).At);
        }
        return all;
    }
    /// <summary>The household whose chest is within reach of a spot, or -1.</summary>
    public int StoreAt(Point at, double within = StoreReach) { if (!_roofsKnown) Roofs(); foreach (var o in _roofs.Values) if (o.Family >= 0 && !Realm.Families[o.Family].Gone && Map.Distance(o.Store, at) <= within) return o.Family; return -1; }
    /// <summary>Where a household's chest stands. Null for one that lodges under another's roof.</summary>
    // shortcut: lodgers have no chest of their own and are stolen from as before, where they are; give them one when lodgers get a room.
    public Point? StoreOf(int family) { if (!_roofsKnown) Roofs(); foreach (var o in _roofs.Values) if (o.Family == family) return o.Store; return null; }
    /// <summary>What whoever looks into a household's chest sees: the most of what it keeps, by how much there is of it.</summary>
    public string Keeps(int family)
    {
        var f = Realm.Families[family]; var has = Enumerable.Range(0, (int)Ware.Building).Where(w => f.Stock[w] >= 1).OrderByDescending(w => f.Stock[w]).Take(8).Select(w => $"{(int)f.Stock[w]} {Realm.Named((Ware)w)}").ToList();
        return has.Count == 0 ? "It is empty." : string.Join(", ", has) + ".";
    }
    /// <summary>Takes the best of what a household keeps, out of its chest. Whoever is near enough to see or hear it is a witness, at home or not.</summary>
    public Deed StealFrom(Settler who, int family, int count, Point at, double hourPart = 1, Frame? shown = null, Stir tread = Stir.Plain, bool low = false)
    {
        int victim = family >= 0 && family < Realm.Families.Count && !Realm.Families[family].Gone ? Realm.Families[family].Members.FirstOrDefault(m => Realm.Souls[m].Alive, -1) : -1;
        if (victim < 0 || !Realm.Settlers.Contains(who) || StoreOf(family) is not { } store || Map.Distance(at, store) > StoreReach + 1) return new(false, "What they have is in the chest under their roof.", 0, 0, 0, 0);
        return Realm.TakeGoods(who, victim, count, Onlookers(at, hourPart, shown, tread, who.TorchLit, low));
    }

    /// <summary>
    /// Where somebody under a roof is at this moment, and how they are seen there; null for whoever is under no roof the land's people built (a troll in its hut).
    /// Whoever has nothing in hand when their own bedtime has come lies down, and is up again at their own hour: nobody stands the night through in an inn.
    /// </summary>
    /// <param name="when">The hour of the day, and how far into it.</param>
    Nook? Place(int id, Being b, double when)
    {
        var r = Realm; if (id < 0 || id >= r.Souls.Count || r.Souls[id] is not { Clan: < 0 } p) return null;
        // Whoever is held is in the cell they were put in, and seen there: asleep by night, and sitting it out by day.
        if (p.Jail >= 0) return new Nook(0, b.At, Rooms.OfPlan("jail") is { Floor: [var low, ..] } ? low.Y : 0, b.Facing, when < 6 || when >= 21.5 ? Pose.Sleeps : Pose.Sits, false);
        if (!_roofsKnown) Roofs();      // a land kept from before rooms knows none until now; without this nobody is seen indoors until its next morning
        if (!_roofs.TryGetValue(b.At, out var roof)) foreach (var (at, o) in _roofs) if (Map.Distance(at, b.At) < 1.6) { roof = o; break; }
        // Out of sight with no roof over them, as after a fight by the road: they are on the open ground where they are, and seen there.
        if (roof == null) return new Nook(0, b.At, 0, b.Facing, b.Pose != Pose.None ? b.Pose : when < 6 || when >= 21.5 ? Pose.Sleeps : Pose.Sits, false);
        var pose = b.Pose; bool works = b.Works; int day = r.Day - 1, slot = roof.Slot(id, out bool dwells);
        if (pose == Pose.None && !works) { bool winter = day % World.DaysPerYear >= 90; if (when >= BedOf(p, day, winter) || when < Hours(p, day, winter).Wake) pose = Pose.Sleeps; }
        bool bench = works && (roof.AtBench < 0 || roof.AtBench == id); if (bench) roof.AtBench = id;
        var (stand, seen) = roof.Rooms.For(slot, pose, works, bench, dwells); var (on, facing) = Rooms.On(roof.Place, stand);
        return new Nook(0, on, stand.Y, facing, seen, works && seen == Pose.None);
    }
}
