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
        /// <summary>Their number here: those of the house in their own order, which keeps each in their own bed, and then whoever comes in, as they come.</summary>
        public int Slot(int id, out bool dwells)
        {
            int k = Dwell.IndexOf(id); dwells = k >= 0; if (dwells) return k;
            k = Came.IndexOf(id); if (k < 0) { k = Came.Count; Came.Add(id); } return Dwell.Count + k;
        }
    }
    Dictionary<Point, Roof> _roofs = new(); readonly Dictionary<Design, Rooms> _drawn = new();      // a new one each dawn, never changed after: others read it while the next hour is made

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
                }
                roof.Dwell.AddRange(f.Members);
            }
        foreach (var w in r.Works) if (w.Done && Rooms.OfPlan(w.Plan) is { } rooms) _roofs[w.Place.At] = new Roof { Place = w.Place, Rooms = rooms };
        // A household that has moved on still lies where it lay down last night, until it rises and goes.
        foreach (var b in _beings.Values) if (b.Hidden && !_roofs.ContainsKey(b.At) && were.TryGetValue(b.At, out var left)) _roofs[b.At] = left;
        this._roofs = _roofs; _roofsKnown = true;
    }

    /// <summary>
    /// Where somebody under a roof is at this moment, and how they are seen there; null for whoever is under no roof the land's people built (a troll in its hut).
    /// Whoever has nothing in hand when their own bedtime has come lies down, and is up again at their own hour: nobody stands the night through in an inn.
    /// </summary>
    /// <param name="when">The hour of the day, and how far into it.</param>
    Nook? Place(int id, Being b, double when)
    {
        var r = Realm; if (id < 0 || id >= r.Souls.Count || r.Souls[id] is not { Clan: < 0 } p) return null;
        if (!_roofsKnown) Roofs();      // a land kept from before rooms knows none until now; without this nobody is seen indoors until its next morning
        if (!_roofs.TryGetValue(b.At, out var roof)) foreach (var (at, o) in _roofs) if (Map.Distance(at, b.At) < 1.6) { roof = o; break; }
        if (roof == null) return null;
        var pose = b.Pose; bool works = b.Works; int day = r.Day - 1, slot = roof.Slot(id, out bool dwells);
        if (pose == Pose.None && !works) { bool winter = day % World.DaysPerYear >= 90; if (when >= BedOf(p, day, winter) || when < Hours(p, day, winter).Wake) pose = Pose.Sleeps; }
        bool bench = works && (roof.AtBench < 0 || roof.AtBench == id); if (bench) roof.AtBench = id;
        var (stand, seen) = roof.Rooms.For(slot, pose, works, bench, dwells); var (on, facing) = Rooms.On(roof.Place, stand);
        return new Nook(0, on, stand.Y, facing, seen, works && seen == Pose.None);
    }
}
