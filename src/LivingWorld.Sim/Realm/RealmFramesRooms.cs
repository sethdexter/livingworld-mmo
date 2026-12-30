namespace LivingWorld.Sim;

/// <summary>A place somebody takes with their whole body: a seat, one side of a bed, or a stand at a bar.</summary>
public enum Rests : byte { Seat, Bed, Bar }
/// <summary>One such place on the map, how high over the ground a body is there and which way it faces, and whose it is: a household of the land (-1 for nobody's), or a player's yard.</summary>
public readonly record struct Perch(Rests Kind, Point At, float Up, float Facing, int Family = -1, int Yard = -1)
{
    /// <summary>How high the floor of a building lies over the ground, as the view stands it (Houses.Footing).</summary>
    public const float Floor = 0.16f;
    public bool Is(Point at, double up) => Map.Distance(at, At) < 0.3 && Math.Abs(up - Up) < 0.6;
}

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
        /// <summary>The household that keeps what is not a home: an inn's keepers, or -1.</summary>
        public int Keepers = -1;
        /// <summary>Who sits on each seat, by the last word of them; whether they still do is for whoever asks to see.</summary>
        public int[]? Sat;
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

    /// <summary>The seats, beds and stands at a bar of the building somebody is in, with no inner wall between: the very ones its own people use.</summary>
    public IEnumerable<Perch> Perches(Point by)
    {
        if (!_roofsKnown) Roofs();
        foreach (var o in _roofs.Values)
        {
            if (Map.Distance(o.Place.At, by) >= 30 || !o.Rooms.Covers(o.Place, by)) continue; var here = Rooms.Here(o.Place, by, 0);
            foreach (var (kind, all) in new[] { (Rests.Seat, o.Rooms.Seats), (Rests.Bed, o.Rooms.Beds), (Rests.Bar, o.Rooms.Bar) })
                foreach (var s in all) if (!o.Rooms.Walled(here, s)) { var (at, facing) = Rooms.On(o.Place, s); yield return new(kind, at, s.Y + Perch.Floor, facing, o.Family >= 0 ? o.Family : o.Keepers); }
        }
    }
    /// <summary>Places players have taken, which the land's people leave to them. Set anew by whoever runs the land, never changed after.</summary>
    public (Point At, float Up)[] Taken = Array.Empty<(Point, float)>();
    bool IsHeld(Roof roof, in Stand s) { if (Taken.Length == 0) return false; var at = Rooms.On(roof.Place, s).At; double up = s.Y + Perch.Floor; return Array.Exists(Taken, t => Map.Distance(t.At, at) < 0.3 && Math.Abs(t.Up - up) < 0.6); }
    /// <summary>Whether somebody has a place already, or is on their way to it this hour.</summary>
    public bool IsTaken(in Perch p, Frame now, double part)
    {
        foreach (var t in Taken) if (p.Is(t.At, t.Up)) return true;
        for (int i = 0; i < now.Count; i++)
        {
            ref readonly var w = ref now.Walkers[i]; if (w.Nooks is not { } nooks) continue; bool about = w.At(part, out _, out _, out _);
            for (int k = 0; k < nooks.Count; k++) if (p.Is(nooks[k].At, nooks[k].Up) && (nooks[k].From > part || !about && (k + 1 == nooks.Count || nooks[k + 1].From > part))) return true;
        }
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
                    if (pass == 0) { var d = f.Home!.Design; if (!_drawn.TryGetValue(d, out var rooms)) _drawn[d] = rooms = Rooms.Of(Architect.Draw(d, out int shell), shell);
                        // While it is altered they live among what stands, the walls that are to come down with the rest.
                        if (!f.Home.Complete && Rooms.Of(f.Home.Within(out int now), now) is { Floor.Length: > 0 } stands) { stands.Door ??= rooms.Door; rooms = stands; }
                        roof = new Roof { Place = f.Home.Pitch.Place, Rooms = rooms }; }
                    else roof = new Roof { Place = new(at, f.Tent.Facing, 0) };
                    _roofs[at] = roof;
                    // The patch of floor farthest from the hearth: the corner nobody stands in until the house is full.
                    roof.Family = f.Id; roof.Store = Rooms.On(roof.Place, roof.Rooms.Floor.Length > 0 ? roof.Rooms.Floor[^1] : default).At;
                }
                roof.Dwell.AddRange(f.Members);
            }
        foreach (var w in r.Works) if (w.Done && Rooms.OfPlan(w.Plan) is { } rooms) _roofs[w.Place.At] = new Roof { Place = w.Place, Rooms = rooms, Keepers = w.Owner };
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
    public Deed StealFrom(Settler who, int family, int count, Point at, double hourPart = 1, Frame? shown = null, Stir tread = Stir.Plain, bool low = false, Ware? only = null)
    {
        int victim = family >= 0 && family < Realm.Families.Count && !Realm.Families[family].Gone ? Realm.Families[family].Members.FirstOrDefault(m => Realm.Souls[m].Alive, -1) : -1;
        if (victim < 0 || !Realm.Settlers.Contains(who) || StoreOf(family) is not { } store || Map.Distance(at, store) > StoreReach + 1) return new(false, "What they have is in the chest under their roof.", 0, 0, 0, 0);
        return Realm.TakeGoods(who, victim, count, Onlookers(at, hourPart, shown, tread, who.TorchLit, low), only);
    }

    /// <summary>The building whose doorway somebody at home there goes in and out by, and the middle of that doorway. Null for a tent, or a roof with no door.</summary>
    (Roof Roof, Point Sill)? Doorway(Point at)
    {
        if (!_roofsKnown) Roofs(); if (!_roofs.TryGetValue(at, out var o)) o = UnderRoof(at); return o?.Rooms.Door is { } d ? (o, Rooms.On(o.Place, d).At) : null;
    }
    /// <summary>The same for what is still going up: whoever works inside goes in where the door will be.</summary>
    (Roof Roof, Point Sill)? Site(Point at)
    {
        foreach (var w in Realm.Works) if (w is { Done: false, Standing: > 0 } && Map.Distance(w.Place.At, at) < 12 && Rooms.OfPlan(w.Plan) is { Door: { } d } rooms && rooms.Covers(w.Place, at)) return (new Roof { Place = w.Place, Rooms = rooms }, Rooms.On(w.Place, d).At);
        return null;
    }
    /// <summary>The step before a doorway.</summary>
    static Point OutsideOf((Roof Roof, Point Sill) x) { double turn = x.Roof.Rooms.Door!.Value.Face * Math.PI / 180; var d = x.Roof.Rooms.Door.Value; return Rooms.On(x.Roof.Place, new Stand(d.X + (float)Math.Sin(turn) * 1.2f, 0, d.Z + (float)Math.Cos(turn) * 1.2f, 0)).At; }
    /// <summary>The way from one spot to another as it is walked: out by the door of the one and in by the door of the other, and not through the walls.</summary>
    public List<Point>? Walks(Point from, bool inside, Point to, out bool shut)
    {
        var a = inside ? Doorway(from) : null; var b = Doorway(to); shut = false; if (a == null) a = Site(from); if (b == null) b = Site(to); if (a == null && b == null) return Realm.Skirt(Realm.Way(from, to), out shut); if (a?.Roof.Place == b?.Roof.Place) return null;      // no going out for what is under the same roof
        static Point Step((Roof Roof, Point Sill) x) => OutsideOf(x);
        var way = Realm.Skirt(Realm.Way(a is { } p ? Step(p) : from, b is { } q ? Step(q) : to), out shut); if (a != null) way.Insert(0, a.Value.Sill); if (b != null) way.Add(b.Value.Sill); return way;
    }
    /// <summary>The part of an hour a metre indoors takes: none where nobody has said how long an hour is seen.</summary>
    double PerMetre => HourSeconds > 0 ? 1 / (1.3 * HourSeconds) : 0;
    /// <summary>The steps over a building's own floor, each as the place they make for next, beginning at a part of the hour. Returns when they are there.</summary>
    double Crosses(Roof roof, List<Nook> into, double from, Point a, float up, Nook to)
    {
        float floor = roof.Rooms == Rooms.Tent ? 0 : Perch.Floor; var was = Rooms.Here(roof.Place, a, 0) with { Y = up - floor }; var way = roof.Rooms.Route(was, Rooms.Here(roof.Place, to.At, 0) with { Y = to.Up - floor });
        for (int i = 0; i < way.Count; i++) { var (at, facing) = Rooms.On(roof.Place, way[i]); into.Add(i == way.Count - 1 ? to with { From = (float)from } : new Nook((float)from, at, way[i].Y + floor, facing, Pose.None, false)); from += Math.Sqrt((way[i].X - was.X) * (way[i].X - was.X) + (way[i].Z - was.Z) * (way[i].Z - was.Z)) * PerMetre; was = way[i]; }
        return from;
    }

    /// <summary>How many trolls lie in one hut: on the ground, their feet to the middle and their heads to the hides. The way in is kept clear.</summary>
    public const int ToAHut = 4;
    /// <summary>Where a troll goes when it is not out: its hut, or the fire in the middle of the camp for those there is no hut for.</summary>
    static Point LairOf(Clan c, int number) => number / ToAHut < c.Huts.Count ? c.Huts[number / ToAHut].At : c.Camp;

    /// <summary>Where a troll that has gone in is, and what it is at: asleep by night, and sitting there by day.</summary>
    static Nook Lair(Clan c, int id, Being b, double when)
    {
        bool night = when < 6 || when >= 21.5; var pose = night ? Pose.Sleeps : Pose.Sits; int number = Math.Max(0, c.Members.IndexOf(id)), hut = c.Huts.FindIndex(h => Map.Distance(h.At, b.At) < 1.6); double turn, feet = night ? 0.7 : 2.9;
        if (hut >= 0) turn = c.Huts[hut].Facing + Math.PI / ToAHut * (1 + 2 * (number % ToAHut));
        else if (Map.Distance(c.Camp, b.At) < 2)
        {
            // Round the fire, in rings, with room to lie down between one and the next.
            int left = Math.Max(0, number - c.Huts.Count * ToAHut), ring = 0; while (left >= 9 + 6 * ring) left -= 9 + 6 * ring++; turn = 2 * Math.PI * left / (9 + 6 * ring) + ring * 0.3; feet = 3 + 3.6 * ring;
        }
        else return new Nook(0, b.At, 0, b.Facing, pose, false);
        return new Nook(0, new(b.At.X + feet * Math.Cos(turn), b.At.Y + feet * Math.Sin(turn)), 0, (float)(turn + Math.PI), pose, false);
    }

    /// <summary>
    /// Where somebody under a roof is at this moment, and how they are seen there; null for nobody who lives.
    /// Whoever has nothing in hand when their own bedtime has come lies down, and is up again at their own hour: nobody stands the night through in an inn.
    /// </summary>
    /// <param name="when">The hour of the day, and how far into it.</param>
    Nook? Place(int id, Being b, double when)
    {
        var r = Realm; if (id < 0 || id >= r.Souls.Count || r.Souls[id] is not { } p) return null; if (p.Clan >= 0) return Lair(r.Clans[p.Clan], id, b, when);
        // Whoever is held is in the cell they were put in, and seen there: asleep by night, and sitting it out by day.
        if (p.Jail >= 0) return new Nook(0, b.At, Rooms.OfPlan("jail") is { Floor: [var low, ..] } ? low.Y : 0, b.Facing, when < 6 || when >= 21.5 ? Pose.Sleeps : Pose.Sits, false);
        if (!_roofsKnown) Roofs();      // a land kept from before rooms knows none until now; without this nobody is seen indoors until its next morning
        if (!_roofs.TryGetValue(b.At, out var roof)) { foreach (var (at, o) in _roofs) if (Map.Distance(at, b.At) < 1.6) { roof = o; break; } roof ??= UnderRoof(b.At); }
        // Out of sight with no roof over them, as after a fight by the road: they are on the open ground where they are, and seen there.
        if (roof == null) return new Nook(0, b.At, 0, b.Facing, b.Pose != Pose.None ? b.Pose : when < 6 || when >= 21.5 ? Pose.Sleeps : Pose.Sits, false);
        // At the chest of the place, in its town hall.
        if (b.Pose == Pose.Talks && r.Places.Exists(s => s.ChestIn >= 0 && Map.Distance(s.AtChest, b.At) < 0.05)) return new Nook(0, b.At, Perch.Floor, b.Facing, Pose.Talks, false);
        var pose = b.Pose; bool works = b.Works; int day = r.Day - 1, slot = roof.Slot(id, out bool dwells);
        if (pose == Pose.None && !works) { bool winter = day % World.DaysPerYear >= 90; if (when >= BedOf(p, day, winter) || when < Hours(p, day, winter).Wake) pose = Pose.Sleeps; }
        bool bench = works && (roof.AtBench < 0 || roof.AtBench == id); if (bench) roof.AtBench = id;
        var (stand, seen) = roof.Rooms.For(slot, pose, works, bench, dwells); 
        // Nobody sits on the floor or stands about while there is a seat: their own if it is free, or else any that is.
        var seats = roof.Rooms.Seats; if (roof.Sat == null) Array.Fill(roof.Sat = new int[seats.Length], -1); for (int i = 0; i < seats.Length; i++) if (roof.Sat[i] == id) roof.Sat[i] = -1;
        bool sits = seen is Pose.Seated or Pose.Dines or Pose.Chats or Pose.Drinks;
        if (sits || !works && !Array.Exists(roof.Rooms.Bar, x => x == stand) && pose is Pose.Sits or Pose.Eats or Pose.Talks or Pose.Drinks or Pose.Chats)
        {
            int own = Array.IndexOf(seats, stand), at = -1; bool Free(int i) => !(roof.Sat[i] is >= 0 and var o && _beings.TryGetValue(o, out var other) && other.Hidden && other.At == b.At) && !IsHeld(roof, seats[i]);
            if (own >= 0 && Free(own)) at = own; else for (int i = 0; i < seats.Length && at < 0; i++) if (Free(i)) at = i;
            if (at >= 0) { roof.Sat[at] = id; stand = seats[at]; seen = pose switch { Pose.Eats => Pose.Dines, Pose.Talks or Pose.Chats => Pose.Chats, Pose.Drinks => Pose.Drinks, _ => Pose.Seated }; }
            else if (sits && roof.Rooms.Floor.Length > 0) { stand = roof.Rooms.Floor[slot % roof.Rooms.Floor.Length]; seen = pose == Pose.Eats ? Pose.Eats : dwells ? Pose.Sits : Pose.Talks; }
        }
        var (on, facing) = Rooms.On(roof.Place, stand);
        // A player has that seat, bed or stand: there is the floor.
        if (roof.Rooms.Floor.Length > 0 && IsHeld(roof, stand)) { stand = roof.Rooms.Floor[slot % roof.Rooms.Floor.Length]; (on, facing) = Rooms.On(roof.Place, stand); if (seen != Pose.Sleeps) seen = Pose.Talks; }
        return new Nook(0, on, stand.Y + (roof.Rooms == Rooms.Tent ? 0 : Perch.Floor), facing, seen, works && seen == Pose.None);
    }
}
